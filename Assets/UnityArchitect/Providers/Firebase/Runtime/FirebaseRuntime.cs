using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using global::Firebase;

namespace UnityArchitect.Platforms.Unity.Firebase
{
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

        public static Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task operation;

            lock (Sync)
            {
                if (_initialized)
                {
                    return Task.CompletedTask;
                }

                operation = _initializationTask;

                if (operation == null)
                {
                    operation = InitializeOwnedAsync();
                    _initializationTask = operation;
                }
            }

            return WaitForCallerAsync(operation, cancellationToken);
        }

        private static async Task InitializeOwnedAsync()
        {
            bool succeeded = false;

            try
            {
                await UniTask.SwitchToMainThread();
                DependencyStatus status =
                    await FirebaseApp.CheckAndFixDependenciesAsync()
                        .AsUniTask();
                await UniTask.SwitchToMainThread();

                if (status != DependencyStatus.Available)
                {
                    throw new InvalidOperationException(
                        $"Firebase dependencies are unavailable: {status}.");
                }

                _ = FirebaseApp.DefaultInstance;

                lock (Sync)
                {
                    _initialized = true;
                }

                succeeded = true;
            }
            finally
            {
                if (!succeeded)
                {
                    lock (Sync)
                    {
                        _initializationTask = null;
                    }
                }
            }
        }

        private static async Task WaitForCallerAsync(
            Task operation,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || operation.IsCompleted)
            {
                await operation.ConfigureAwait(false);
                return;
            }

            var cancellation = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (operation != await Task.WhenAny(
                        operation,
                        cancellation.Task)
                    .ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await operation.ConfigureAwait(false);
        }
    }
}
