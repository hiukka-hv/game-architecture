using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using global::Firebase;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Platforms.Unity.Firebase
{
    /// <summary>
    /// Initializes Firebase once; a failed attempt can be retried.
    /// </summary>
    public static class FirebaseRuntime
    {
        private static readonly object Sync = new object();

        private static Task _initializationTask;
        private static bool _initialized;

        public static bool IsInitialized
        {
            get
            {
                lock (Sync)
                {
                    return _initialized;
                }
            }
        }

        public static Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task operation;
            TaskCompletionSource<bool> owner = null;

            lock (Sync)
            {
                if (_initialized)
                {
                    return Task.CompletedTask;
                }

                operation = _initializationTask;

                if (operation == null)
                {
                    // Publish the task before running: a synchronous failure must still clear it for a retry.
                    owner = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    operation = owner.Task;
                    _initializationTask = operation;
                }
            }

            if (owner != null)
            {
                _ = RunInitializationAsync(owner);
            }

            return WaitForCallerAsync(operation, cancellationToken);
        }

        private static async Task RunInitializationAsync(TaskCompletionSource<bool> owner)
        {
            try
            {
                await InitializeOwnedAsync().ConfigureAwait(false);
                owner.TrySetResult(true);
            }
            catch (Exception exception)
            {
                lock (Sync)
                {
                    _initializationTask = null;
                }

                owner.TrySetException(exception);
                _ = owner.Task.Exception; // Observed here; callers still receive the exception when they await.
            }
        }

        private static async Task InitializeOwnedAsync()
        {
            await UniTask.SwitchToMainThread();
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync().AsUniTask();
            await UniTask.SwitchToMainThread();

            if (status != DependencyStatus.Available)
            {
                throw new InvalidOperationException($"Firebase dependencies are unavailable: {status}.");
            }

            _ = FirebaseApp.DefaultInstance;

            lock (Sync)
            {
                _initialized = true;
            }
        }
    }
}
