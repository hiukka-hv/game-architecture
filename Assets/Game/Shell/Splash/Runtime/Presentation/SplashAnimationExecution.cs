using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Splash
{
    /// <summary>Retains all admitted splash animation branches until settlement.</summary>
    internal static class SplashAnimationExecution
    {
        internal static async UniTask RunAsync(
            Func<CancellationToken, UniTask> background, Func<CancellationToken, UniTask> icon,
            Func<CancellationToken, UniTask> name, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (CancellationTokenSource executionSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                var backgroundTask = ObserveAsync(background, executionSource);
                var iconTask = ObserveAsync(icon, executionSource);
                var nameTask = ObserveAsync(name, executionSource);

                var backgroundOutcome = await backgroundTask;
                var iconOutcome = await iconTask;
                var nameOutcome = await nameTask;
                ExceptionDispatchInfo primary = SelectFailure(backgroundOutcome.Failure, iconOutcome.Failure, nameOutcome.Failure);
                bool ownerCancelled = cancellationToken.IsCancellationRequested;

                try
                {
                    LogSecondary(backgroundOutcome, ownerCancelled ? null : primary);
                    LogSecondary(iconOutcome, ownerCancelled ? null : primary);
                    LogSecondary(nameOutcome, ownerCancelled ? null : primary);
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

        private static ExceptionDispatchInfo SelectFailure(
            ExceptionDispatchInfo background, ExceptionDispatchInfo icon, ExceptionDispatchInfo name)
        {
            if (IsSubstantive(background))
            {
                return background;
            }

            if (IsSubstantive(icon))
            {
                return icon;
            }

            if (IsSubstantive(name))
            {
                return name;
            }

            return background ?? icon ?? name;
        }

        private static bool IsSubstantive(ExceptionDispatchInfo failure)
        {
            return failure != null && !(failure.SourceException is OperationCanceledException);
        }

        private static void LogSecondary(
            (ExceptionDispatchInfo Failure, Exception CancellationFailure) outcome, ExceptionDispatchInfo primary)
        {
            if (IsSubstantive(outcome.Failure) && !ReferenceEquals(outcome.Failure, primary))
            {
                Debug.LogException(outcome.Failure.SourceException);
            }

            if (outcome.CancellationFailure != null)
            {
                Debug.LogException(outcome.CancellationFailure);
            }
        }
    }
}
