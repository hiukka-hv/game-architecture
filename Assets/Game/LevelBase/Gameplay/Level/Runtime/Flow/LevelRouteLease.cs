using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;

namespace Game.Gameplay
{
    internal sealed class LevelRouteLease : IApplicationRouteLease, IShutdownCleanupState
    {
        private readonly GameplayLevelFlow _flow;
        private readonly Func<Task> _exitMode;
        private readonly Action _released;
        private Task _release;
        private bool _finished;

        public LevelRouteLease(GameplayLevelFlow flow, Func<Task> exitMode, Action released)
        {
            _flow = flow;
            _exitMode = exitMode;
            _released = released;
        }

        public bool HasPendingCleanup => _flow.HasPendingCleanup;

        public UniTask ReleaseAsync(CancellationToken cancellationToken = default)
        {
            if (_release != null && (!_release.IsCompleted || _finished))
            {
                return _release.AsUniTask();
            }

            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = completion.Task;
            _ = CompleteAsync(completion);
            return completion.Task.AsUniTask();
        }

        private async Task CompleteAsync(TaskCompletionSource<bool> completion)
        {
            Exception failure = null;
            try
            {
                await _flow.ExitAsync();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            // The mode leaves the route once its last level is gone, even when that release failed for good.
            if (!_flow.HasPendingCleanup)
            {
                try
                {
                    await _exitMode();
                }
                catch (Exception exception)
                {
                    failure = failure == null ? exception : new AggregateException(failure, exception);
                }

                _finished = true;
                _released();
            }

            if (failure == null)
            {
                completion.TrySetResult(true);
            }
            else
            {
                completion.TrySetException(failure as AggregateException
                    ?? new AggregateException("Gameplay content cleanup failed.", failure));
            }
        }
    }
}
