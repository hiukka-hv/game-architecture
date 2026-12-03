using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Platforms.Unity.AppLovinMAX
{
    /// <summary>
    /// Shows the MAX consent form to an existing user; concurrent callers share one form.
    /// </summary>
    public static class AppLovinMaxCmpCoordinator
    {
        private static readonly object Sync = new object();

        private static TaskCompletionSource<MaxCmpError> _activeCompletion;

        // Test seam: defaults to the real MAX consent form.
        internal static Action<Action<MaxCmpError>> ShowCmp = callback => MaxSdk.CmpService.ShowCmpForExistingUser(callback);

        public static async Task<MaxCmpError> ShowForExistingUserAsync(CancellationToken cancellationToken = default)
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
                        new TaskCompletionSource<MaxCmpError>(TaskCreationOptions.RunContinuationsAsynchronously);
                    owner = true;
                }

                operation = _activeCompletion.Task;
            }

            if (owner)
            {
                try
                {
                    ShowCmp(CompleteActiveOperation);
                }
                catch (Exception exception)
                {
                    FailActiveOperation(exception);
                }
            }

            return await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        internal static void CompleteActiveOperation(MaxCmpError error)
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
