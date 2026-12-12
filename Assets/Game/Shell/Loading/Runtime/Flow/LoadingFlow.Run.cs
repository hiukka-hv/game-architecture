using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.Loading
{
    internal sealed partial class LoadingFlow
    {
        public async UniTask RunAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            CancellationTokenSource operationSource = BeginOperation(cancellationToken);
            bool ownsGate = false;
            try
            {
                CancellationToken operationToken = operationSource.Token;
                await _operationGate.WaitAsync(operationToken);
                ownsGate = true;
                operationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();
                UniTaskCompletionSource attachment = RequireShownPresentation();
                TimeSpan minimumDuration = _config.GetValidatedMinimumDisplayDuration();
                operationToken.ThrowIfCancellationRequested();

                await RunBranchesAsync(operation, attachment, minimumDuration, cancellationToken, operationToken);
            }
            finally
            {
                if (ownsGate)
                {
                    _operationGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private UniTaskCompletionSource RequireShownPresentation()
        {
            lock (_stateLock)
            {
                if (!_shown || !_presentationReady || _presentation == null)
                {
                    throw new InvalidOperationException(
                        "Loading presentation must be shown before running a loading operation.");
                }

                return _presentationSource;
            }
        }

        /// <summary>
        /// Runs the operation and the minimum display duration side by side; both are observed to settlement
        /// before ownership is released, and the first failure is rethrown.
        /// </summary>
        private async UniTask RunBranchesAsync(
            Func<CancellationToken, UniTask> operation,
            UniTaskCompletionSource attachment,
            TimeSpan minimumDuration,
            CancellationToken cancellationToken,
            CancellationToken operationToken)
        {
            // Peer cancellation must not be mistaken for owner cancellation.
            using (CancellationTokenSource executionSource = CancellationTokenSource.CreateLinkedTokenSource(operationToken))
            {
                var operationTask = ObserveBranchAsync(operation, executionSource);
                var durationTask = ObserveBranchAsync(
                    token => WaitForMinimumDisplayDurationCoreAsync(attachment, minimumDuration, token), executionSource);

                var operationOutcome = await operationTask;
                var durationOutcome = await durationTask;
                ExceptionDispatchInfo failure = SelectFailure(operationOutcome.Failure, durationOutcome.Failure);
                bool ownerCancelled = operationToken.IsCancellationRequested;

                try
                {
                    LogSecondaryFailure(operationOutcome.Failure, ownerCancelled ? null : failure);
                    LogSecondaryFailure(durationOutcome.Failure, ownerCancelled ? null : failure);
                    LogCancellationFailure(operationOutcome.CancellationFailure);
                    LogCancellationFailure(durationOutcome.CancellationFailure);
                }
                finally
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    operationToken.ThrowIfCancellationRequested();
                    failure?.Throw();
                }

                lock (_stateLock)
                {
                    operationToken.ThrowIfCancellationRequested();
                    EnsureCurrentAttachmentLocked(attachment, "Loading presentation changed during the loading operation.");
                }
            }
        }

        private static void LogCancellationFailure(Exception failure)
        {
            if (failure != null)
            {
                UnityEngine.Debug.LogException(failure);
            }
        }

        private static async UniTask<(ExceptionDispatchInfo Failure, Exception CancellationFailure)> ObserveBranchAsync(
            Func<CancellationToken, UniTask> operation, CancellationTokenSource executionSource)
        {
            try
            {
                executionSource.Token.ThrowIfCancellationRequested();
                await operation(executionSource.Token);
                return (null, null);
            }
            catch (Exception exception)
            {
                ExceptionDispatchInfo failure = ExceptionDispatchInfo.Capture(exception);
                Exception cancellationFailure = null;

                try
                {
                    if (!executionSource.IsCancellationRequested)
                    {
                        executionSource.Cancel();
                    }
                }
                catch (Exception callbackException)
                {
                    cancellationFailure = callbackException;
                }

                return (failure, cancellationFailure);
            }
        }

        private static ExceptionDispatchInfo SelectFailure(ExceptionDispatchInfo operationFailure, ExceptionDispatchInfo durationFailure)
        {
            if (operationFailure != null && !(operationFailure.SourceException is OperationCanceledException))
            {
                return operationFailure;
            }

            if (durationFailure != null && !(durationFailure.SourceException is OperationCanceledException))
            {
                return durationFailure;
            }

            return operationFailure ?? durationFailure;
        }

        private static void LogSecondaryFailure(ExceptionDispatchInfo failure, ExceptionDispatchInfo primaryFailure)
        {
            if (failure != null && !ReferenceEquals(failure, primaryFailure) && !(failure.SourceException is OperationCanceledException))
            {
                UnityEngine.Debug.LogException(failure.SourceException);
            }
        }

        private UniTask WaitForMinimumDisplayDurationCoreAsync(
            UniTaskCompletionSource attachment, TimeSpan duration, CancellationToken cancellationToken)
        {
            if (duration == TimeSpan.Zero)
            {
                return UniTask.CompletedTask;
            }

            long shownAtTimestamp;
            lock (_stateLock)
            {
                if (!_shown || !IsCurrentAttachmentLocked(attachment) || _shownAtTimestamp == 0)
                {
                    throw new InvalidOperationException(
                        "Loading presentation must be shown before waiting for its minimum display duration.");
                }

                shownAtTimestamp = _shownAtTimestamp;
            }

            double elapsedSeconds = (Stopwatch.GetTimestamp() - shownAtTimestamp) / (double)Stopwatch.Frequency;
            if (elapsedSeconds >= duration.TotalSeconds)
            {
                return UniTask.CompletedTask;
            }

            TimeSpan remainingDuration = duration - TimeSpan.FromSeconds(elapsedSeconds);
            if (remainingDuration <= TimeSpan.Zero)
            {
                return UniTask.CompletedTask;
            }

            return UniTask.Delay(remainingDuration, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, cancellationToken);
        }
    }
}
