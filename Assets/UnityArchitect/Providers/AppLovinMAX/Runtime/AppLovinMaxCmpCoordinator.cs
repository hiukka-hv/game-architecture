using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.AppLovinMAX
{
    public static class AppLovinMaxCmpCoordinator
    {
        private static readonly object Sync = new object();

        private static TaskCompletionSource<MaxCmpError> _activeCompletion;

        public static async Task<MaxCmpError> ShowForExistingUserAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            Task<MaxCmpError> operation;
            bool owner = false;

            lock (Sync)
            {
                if (_activeCompletion == null)
                {
                    _activeCompletion =
                        new TaskCompletionSource<MaxCmpError>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                    owner = true;
                }

                operation = _activeCompletion.Task;
            }

            if (owner)
            {
                try
                {
                    MaxSdk.CmpService.ShowCmpForExistingUser(
                        CompleteActiveOperation);
                }
                catch (Exception exception)
                {
                    FailActiveOperation(exception);
                }
            }

            return await AppLovinMaxRuntime.WaitForCallerAsync(
                    operation,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private static void CompleteActiveOperation(MaxCmpError error)
        {
            TaskCompletionSource<MaxCmpError> completion;

            lock (Sync)
            {
                completion = _activeCompletion;
                _activeCompletion = null;
            }

            completion?.TrySetResult(error);
        }

        private static void FailActiveOperation(Exception exception)
        {
            TaskCompletionSource<MaxCmpError> completion;

            lock (Sync)
            {
                completion = _activeCompletion;
                _activeCompletion = null;
            }

            completion?.TrySetException(
                exception ?? new InvalidOperationException(
                    "AppLovin MAX consent form failed."));
        }
    }
}
