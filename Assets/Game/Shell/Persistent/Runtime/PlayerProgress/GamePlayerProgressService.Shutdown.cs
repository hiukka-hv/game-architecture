using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    public sealed partial class GamePlayerProgressService
    {
        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdownTask != null && !_shutdownTask.IsFaulted)
            {
                return _shutdownTask.AsUniTask();
            }

            _isStopping = true;
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdownTask = completion.Task;
            _ = CompleteShutdownAsync(completion);
            return completion.Task.AsUniTask();
        }

        private async Task CompleteShutdownAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                await _lifecycleGate.WaitAsync();
                try
                {
                    await ShutDownSessionsAsync();
                }
                finally
                {
                    _lifecycleGate.Release();
                }
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        /// <summary>Unregisters editors, drains operations and closes every open session, reporting all failures.</summary>
        private async Task ShutDownSessionsAsync()
        {
            var failures = new List<Exception>();

            while (_registeredCount > 0)
            {
                IDebugDataEditor editor = _registered[--_registeredCount];
                await AwaitCollectingFailureAsync(() => _editors.UnregisterAsync(editor), failures);
            }
            _registered = null;

            if (_operationCount != 0)
            {
                await _operationsDrained.Task;
            }

            if (_reload?.TargetSession != null && !ReferenceEquals(_reload.TargetSession, _session))
            {
                await AwaitCollectingFailureAsync(_reload.TargetSession.CloseAsync, failures);
            }

            if (_session != null)
            {
                await AwaitCollectingFailureAsync(_session.CloseAsync, failures);
            }

            if (failures.Count != 0)
            {
                throw new AggregateException("Player progress shutdown failed.", failures);
            }

            _isStopped = true;
            Changed = null;
        }

        private static async Task AwaitCollectingFailureAsync(Func<Task> operation, List<Exception> failures)
        {
            try
            {
                await operation();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }
    }
}
