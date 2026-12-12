using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;

namespace Game.ApplicationRouting
{
    internal sealed partial class ApplicationRouteNavigator
    {
        private UniTask ExecuteExclusiveAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken = default)
        {
            return ExecuteTrackedAsync(async token =>
            {
                RequireNoPendingRestart();
                await operation(token);
            }, cancellationToken);
        }

        private async UniTask ExecuteTrackedAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken)
        {
            CancellationTokenSource source = BeginOperation(cancellationToken);
            bool ownsGate = false;
            try
            {
                CancellationToken token = source.Token;
                await _operationGate.WaitAsync(token);
                ownsGate = true;
                token.ThrowIfCancellationRequested();
                await operation(token);
            }
            finally
            {
                try
                {
                    if (ownsGate)
                    {
                        _operationGate.Release();
                    }
                }
                finally
                {
                    try
                    {
                        source.Dispose();
                    }
                    finally
                    {
                        EndOperation();
                    }
                }
            }
        }

        private CancellationTokenSource BeginOperation(CancellationToken cancellationToken)
        {
            lock (_lifecycleLock)
            {
                ThrowIfDisposed();
                if (_shutdownTask != null || _shutdownPreparationTask != null)
                {
                    throw new InvalidOperationException("Application routing shutdown has started; new operations are not admitted.");
                }

                cancellationToken.ThrowIfCancellationRequested();
                CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                _pendingOperationCount++;
                return source;
            }
        }

        private void EndOperation()
        {
            TaskCompletionSource<bool> drained = null;
            lock (_lifecycleLock)
            {
                _pendingOperationCount--;
                if (_pendingOperationCount == 0)
                {
                    drained = _operationsDrained;
                }
            }

            drained?.TrySetResult(true);
        }

        private Task WaitForOperationsAsync()
        {
            lock (_lifecycleLock)
            {
                if (_pendingOperationCount == 0)
                {
                    return Task.CompletedTask;
                }

                if (_operationsDrained == null)
                {
                    _operationsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                return _operationsDrained.Task;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ApplicationRouteNavigator));
            }
        }

        public Task ShutdownAsync(CancellationToken cancellationToken = default)
        {
            Task shutdownTask;
            TaskCompletionSource<bool> completion = null;

            lock (_lifecycleLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null || (_shutdownTask.IsCompleted && HasPendingCleanup))
                {
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = completion.Task;
                }

                shutdownTask = _shutdownTask;
            }

            if (completion != null)
            {
                _ = CompleteShutdownAsync(completion);
            }

            return AwaitWithCancellationAsync(shutdownTask, cancellationToken);
        }

        private async Task CompleteShutdownAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                await ShutdownCoreAsync();
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        public Task PrepareForShutdownAsync()
        {
            TaskCompletionSource<bool> completion = null;
            Task preparationTask;
            lock (_lifecycleLock)
            {
                ThrowIfDisposed();
                if (_shutdownPreparationTask == null)
                {
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownPreparationTask = completion.Task;
                }

                preparationTask = _shutdownPreparationTask;
            }

            if (completion != null)
            {
                _ = CompleteShutdownPreparationAsync(completion);
            }

            return preparationTask;
        }

        private async Task CompleteShutdownPreparationAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                if (!_shutdownCancellationIssued)
                {
                    _shutdownCancellationIssued = true;
                    try
                    {
                        _shutdownSource.Cancel();
                    }
                    catch (Exception exception)
                    {
                        _cleanupFailures.Add(exception);
                    }
                }

                await WaitForOperationsAsync();
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task ShutdownCoreAsync()
        {
            await PrepareForShutdownAsync();
            await _operationGate.WaitAsync(CancellationToken.None);

            try
            {
                ApplicationRoute[] routes = new ApplicationRoute[_states.Count];
                _states.Keys.CopyTo(routes, 0);

                for (int index = routes.Length - 1; index >= 0; index--)
                {
                    await ReleaseRouteStateSafelyAsync(routes[index], false, true);
                }

                CurrentRoute = null;
                _isNavigating = false;
                _restartRoutes = null;
                _restartLoadingScene = null;
                _replaceSession = null;
                ReleaseRestartInput();
                List<Exception> failures = new List<Exception>(_cleanupFailures);
                foreach (RouteState state in _states.Values)
                {
                    if (state.PendingCleanupFailure != null)
                    {
                        failures.Add(state.PendingCleanupFailure);
                    }
                }

                if (failures.Count > 0)
                {
                    throw new AggregateException(
                        "Application route cleanup failed.",
                        failures);
                }
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private static async Task AwaitWithCancellationAsync(Task task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                ObserveFaultAsync(task);
                cancellationToken.ThrowIfCancellationRequested();
            }

            TaskCompletionSource<bool> cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(state => ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(task, cancellation.Task);

                if (!ReferenceEquals(completed, task) && !task.IsCompleted)
                {
                    ObserveFaultAsync(task);

                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task;
        }

        private static void ObserveFaultAsync(Task task)
        {
            task.ContinueWith(
                static completed => _ = completed.Exception,
                TaskContinuationOptions.OnlyOnFaulted |
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public void Dispose()
        {
            lock (_lifecycleLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_pendingOperationCount != 0)
                {
                    throw new InvalidOperationException(
                        "Application routing operations are still settling. Await ShutdownAsync before disposal.");
                }

                if ((_shutdownPreparationTask != null && !_shutdownPreparationTask.IsCompleted) ||
                    (_shutdownTask != null && !_shutdownTask.IsCompleted))
                {
                    throw new InvalidOperationException(
                        "Application routing shutdown is still running. " +
                        "Await ShutdownAsync before disposal.");
                }

                if (_states.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Application routing still owns route content. Await " +
                        "ShutdownAsync before disposal.");
                }

                _disposed = true;
            }

            try
            {
                _shutdownSource.Cancel();
            }
            finally
            {
                _shutdownSource.Dispose();
                _operationGate.Dispose();
            }
        }
    }
}
