using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Flow
{
    /// <summary>Owns both branches of a startup splash/transition handoff until settlement.</summary>
    internal static class StartupTransitionExecution
    {
        internal static async UniTask RunAsync(
            Func<CancellationToken, UniTask> splash, Func<CancellationToken, UniTask> transition, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (CancellationTokenSource executionSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                var splashTask = ObserveAsync(splash, executionSource);
                var transitionTask = ObserveAsync(transition, executionSource);

                var splashOutcome = await splashTask;
                var transitionOutcome = await transitionTask;
                ExceptionDispatchInfo primary = SelectFailure(splashOutcome.Failure, transitionOutcome.Failure);
                bool ownerCancelled = cancellationToken.IsCancellationRequested;

                try
                {
                    LogSecondary(splashOutcome.Failure, ownerCancelled ? null : primary);
                    LogSecondary(transitionOutcome.Failure, ownerCancelled ? null : primary);
                    if (splashOutcome.CancellationFailure != null)
                    {
                        Debug.LogException(splashOutcome.CancellationFailure);
                    }

                    if (transitionOutcome.CancellationFailure != null)
                    {
                        Debug.LogException(transitionOutcome.CancellationFailure);
                    }
                }
                finally
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    primary?.Throw();
                }
            }
        }

        private static async UniTask<(ExceptionDispatchInfo Failure, Exception CancellationFailure)> ObserveAsync(
            Func<CancellationToken, UniTask> branch, CancellationTokenSource executionSource)
        {
            try
            {
                CancellationToken token = executionSource.Token;
                token.ThrowIfCancellationRequested();
                await branch(token);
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

        private static ExceptionDispatchInfo SelectFailure(ExceptionDispatchInfo splash, ExceptionDispatchInfo transition)
        {
            if (splash != null && !(splash.SourceException is OperationCanceledException))
            {
                return splash;
            }

            if (transition != null && !(transition.SourceException is OperationCanceledException))
            {
                return transition;
            }

            return splash ?? transition;
        }

        private static void LogSecondary(ExceptionDispatchInfo failure, ExceptionDispatchInfo primary)
        {
            if (failure != null && !ReferenceEquals(failure, primary) && !(failure.SourceException is OperationCanceledException))
            {
                Debug.LogException(failure.SourceException);
            }
        }
    }
}
