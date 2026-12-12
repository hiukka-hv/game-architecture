using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    internal sealed partial class GameSettingsPersistence
    {
        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> completion;
            Task worker;
            Task drain;
            lock (_stateGate)
            {
                if (_shutdownTask != null && (!_shutdownTask.IsFaulted || _disposeRequested))
                {
                    return _shutdownTask.AsUniTask();
                }
                if (_disposed)
                {
                    return UniTask.CompletedTask;
                }

                _stopping = true;
                _debugStopped = true;
                _debounceRequested = false;
                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _shutdownTask = completion.Task;
                worker = _debounceWorker;
                drain = _operationCount == 0 ? Task.CompletedTask : _operationsDrained.Task;
            }

            _ = CompleteShutdownAsync(worker, drain, completion);
            return completion.Task.AsUniTask();
        }

        private async Task CompleteShutdownAsync(Task worker, Task drain, TaskCompletionSource<bool> completion)
        {
            var failures = new List<Exception>();
            TryCleanup(StopObserving, failures);
            TryCleanup(_debounceStopSource.Cancel, failures);
            await UnregisterDebugEditorAsync(failures);
            await AwaitCollectingFailureAsync(worker, failures);
            await drain;

            try
            {
                // The final flush belongs to shutdown, not the caller waiting for it.
                await _operationGate.WaitAsync();

                try
                {
                    await FlushCoreAsync(CancellationToken.None);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            if (failures.Count == 0)
            {
                completion.TrySetResult(true);
            }
            else if (failures.Count == 1)
            {
                completion.TrySetException(failures[0]);
            }
            else
            {
                completion.TrySetException(new AggregateException("Settings shutdown failed.", failures));
            }
        }

        private async Task UnregisterDebugEditorAsync(List<Exception> failures)
        {
            IDebugDataEditor editor = _debugEditor;
            _debugEditor = null;

            if (editor == null)
            {
                return;
            }

            try
            {
                await _debugRegistry.UnregisterAsync(editor);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private static async Task AwaitCollectingFailureAsync(Task task, List<Exception> failures)
        {
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private void StopObserving()
        {
            if (!_initialized)
            {
                return;
            }

            _initialized = false;
            _settings.Changed -= OnSettingsChanged;
            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged -= OnPauseChanged;
            }
        }

        public void Dispose()
        {
            Task shutdown;
            Task worker;
            Task drain;
            TaskCompletionSource<bool> completion = null;
            lock (_stateGate)
            {
                if (_disposeRequested)
                {
                    return;
                }

                _disposeRequested = true;
                _stopping = true;
                _debugStopped = true;
                _debounceRequested = false;
                shutdown = _shutdownTask;
                worker = _debounceWorker;
                drain = _operationCount == 0 ? Task.CompletedTask : _operationsDrained.Task;

                if (shutdown == null)
                {
                    _disposed = true;
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = completion.Task;
                }
            }

            _ = DisposeCoreAsync(shutdown, worker, drain, completion);
        }

        private async Task DisposeCoreAsync(
            Task shutdown,
            Task worker,
            Task drain,
            TaskCompletionSource<bool> completion)
        {
            var failures = new List<Exception>();

            if (shutdown != null)
            {
                await AwaitCollectingFailureAsync(shutdown, failures);
            }
            else
            {
                await StopWithoutShutdownAsync(worker, drain, failures);
            }

            _disposed = true;
            TryCleanup(_debounceStopSource.Dispose, failures);
            TryCleanup(_shutdownSource.Dispose, failures);
            TryCleanup(_operationGate.Dispose, failures);
            Changed = null;

            if (failures.Count != 0)
            {
                var failure = new AggregateException("Settings disposal failed.", failures);
                _logging.Warning("Settings disposal failed.", failure);
                completion?.TrySetException(failure);
            }
            else
            {
                completion?.TrySetResult(true);
            }
        }

        /// <summary>Stops observers, the debounce worker and in-flight operations when no shutdown ran first.</summary>
        private async Task StopWithoutShutdownAsync(Task worker, Task drain, List<Exception> failures)
        {
            TryCleanup(StopObserving, failures);
            TryCleanup(_debounceStopSource.Cancel, failures);
            TryCleanup(_shutdownSource.Cancel, failures);
            await UnregisterDebugEditorAsync(failures);

            try
            {
                await worker;
                await drain;
            }
            catch (Exception exception)
            {
                failures.Add(exception);
                await drain;
            }
        }

        private static void TryCleanup(Action action, List<Exception> failures)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private void ThrowIfStopping()
        {
            ThrowIfDisposed();
            if (_stopping)
            {
                throw new InvalidOperationException("Settings persistence is shutting down.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(GameSettingsPersistence));
            }
        }

        private void SetState(GameSettingsPersistenceState state)
        {
            lock (_stateGate)
            {
                _state = state;
                _dirty = false;
            }
        }

        private Operation AcquireOperation(CancellationToken cancellationToken)
        {
            lock (_stateGate)
            {
                ThrowIfStopping();
                cancellationToken.ThrowIfCancellationRequested();
                CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                if (_operationCount++ == 0)
                {
                    _operationsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                return new Operation(this, linked);
            }
        }
    }
}
