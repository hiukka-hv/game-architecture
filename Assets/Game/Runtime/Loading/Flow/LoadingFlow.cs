using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.Loading
{
    internal sealed class LoadingFlow :
        ILoadingFlow,
        ILoadingFlowHost,
        IDisposable
    {
        private readonly LoadingConfig _config;
        private readonly object _stateLock;
        private readonly SemaphoreSlim _operationGate;
        private readonly CancellationTokenSource _shutdownSource;

        private ILoadingPresentation _presentation;

        private UniTaskCompletionSource<ILoadingPresentation>
            _presentationSource;

        private volatile bool _disposed;
        private bool _shown;
        private long _shownAtTimestamp;
        private bool _hasReportedProgress;
        private float _reportedProgress;
        private string _reportedMessage;

        public LoadingFlow(
            LoadingConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));

            _config.Validate();

            _stateLock = new object();

            _operationGate =
                new SemaphoreSlim(1, 1);

            _shutdownSource =
                new CancellationTokenSource();

            _presentationSource =
                CreatePresentationSource();
        }

        public void Attach(
            ILoadingPresentation presentation)
        {
            ThrowIfDisposed();

            if (presentation == null)
            {
                throw new ArgumentNullException(
                    nameof(presentation));
            }

            bool shouldApplyProgress;
            float reportedProgress;
            string reportedMessage;

            lock (_stateLock)
            {
                ThrowIfDisposed();

                if (_presentation != null &&
                    !ReferenceEquals(
                        _presentation,
                        presentation))
                {
                    throw new InvalidOperationException(
                        "A loading presentation is already attached.");
                }

                _presentation = presentation;

                _presentationSource.TrySetResult(
                    presentation);

                shouldApplyProgress = _hasReportedProgress;
                reportedProgress = _reportedProgress;
                reportedMessage = _reportedMessage;
            }

            if (shouldApplyProgress)
            {
                presentation.SetProgress(
                    reportedProgress,
                    reportedMessage);
            }
        }

        public void Detach(
            ILoadingPresentation presentation)
        {
            if (_disposed ||
                presentation == null)
            {
                return;
            }

            lock (_stateLock)
            {
                if (!ReferenceEquals(
                        _presentation,
                        presentation))
                {
                    return;
                }

                _presentation = null;
                _shown = false;
                _shownAtTimestamp = 0;

                _presentationSource =
                    CreatePresentationSource();
            }
        }

        public async UniTask WaitUntilReadyAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                await WaitForPresentationAsync(
                    operationSource.Token);
            }
        }

        public async UniTask ShowAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _operationGate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    ILoadingPresentation presentation =
                        await WaitForPresentationAsync(
                            operationToken);

                    lock (_stateLock)
                    {
                        if (_shown)
                        {
                            return;
                        }
                    }

                    await presentation.ShowAsync(
                        operationToken);

                    lock (_stateLock)
                    {
                        if (!ReferenceEquals(
                                _presentation,
                                presentation))
                        {
                            throw new InvalidOperationException(
                                "Loading presentation was detached while it was being shown.");
                        }

                        _shownAtTimestamp =
                            Stopwatch.GetTimestamp();

                        _shown = true;
                    }
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        public void ReportProgress(
            float progress,
            string message = null)
        {
            ThrowIfDisposed();

            if (float.IsNaN(progress) ||
                float.IsInfinity(progress))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(progress),
                    "Loading progress must be finite.");
            }

            ILoadingPresentation presentation;
            float normalized = Math.Max(0f, Math.Min(1f, progress));

            lock (_stateLock)
            {
                ThrowIfDisposed();
                _hasReportedProgress = true;
                _reportedProgress = normalized;
                _reportedMessage = message;
                presentation = _presentation;
            }

            presentation?.SetProgress(normalized, message);
        }

        public async UniTask RunAsync(
            Func<CancellationToken, UniTask> operation,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (operation == null)
            {
                throw new ArgumentNullException(
                    nameof(operation));
            }

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _operationGate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();

                    lock (_stateLock)
                    {
                        if (!_shown ||
                            _presentation == null)
                        {
                            throw new InvalidOperationException(
                                "Loading presentation must be shown before running a loading operation.");
                        }
                    }

                    UniTask operationTask =
                        operation(operationToken);

                    UniTask minimumDurationTask =
                        WaitForMinimumDisplayDurationCoreAsync(
                            operationToken);

                    await UniTask.WhenAll(
                        operationTask,
                        minimumDurationTask);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                ThrowIfDisposed();

                return CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    _shutdownSource.Token);
            }
        }

        private UniTask WaitForMinimumDisplayDurationCoreAsync(
            CancellationToken cancellationToken)
        {
            float duration =
                _config.MinimumDisplayDuration;

            if (duration <= 0f)
            {
                return UniTask.CompletedTask;
            }

            long shownAtTimestamp;

            lock (_stateLock)
            {
                if (!_shown ||
                    _presentation == null ||
                    _shownAtTimestamp == 0)
                {
                    throw new InvalidOperationException(
                        "Loading presentation must be shown before waiting " +
                        "for its minimum display duration.");
                }

                shownAtTimestamp = _shownAtTimestamp;
            }

            double elapsedSeconds =
                (Stopwatch.GetTimestamp() - shownAtTimestamp) /
                (double)Stopwatch.Frequency;

            double remainingSeconds =
                duration - elapsedSeconds;

            if (remainingSeconds <= 0d)
            {
                return UniTask.CompletedTask;
            }

            return UniTask.Delay(
                TimeSpan.FromSeconds(remainingSeconds),
                DelayType.UnscaledDeltaTime,
                PlayerLoopTiming.Update,
                cancellationToken);
        }

        private UniTask<ILoadingPresentation>
            WaitForPresentationAsync(
                CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                if (_presentation != null)
                {
                    return UniTask.FromResult(
                        _presentation);
                }

                return _presentationSource
                    .Task
                    .AttachExternalCancellation(
                        cancellationToken);
            }
        }

        private static UniTaskCompletionSource<ILoadingPresentation>
            CreatePresentationSource()
        {
            return new UniTaskCompletionSource<
                ILoadingPresentation>();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(LoadingFlow));
            }
        }

        public void Dispose()
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
        }
    }
}
