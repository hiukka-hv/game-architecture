using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Persistent
{
    internal sealed class GamePlayerCloudAutoSaveService
    {
        private readonly GamePlayerCloudProgressService _cloud;
        private readonly bool _isEnabled;
        private readonly TimeSpan _interval;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly object _lifecycleGate = new object();
        private Task _loop;
        private Task _tick;
        private Task _closeTask;
        private volatile bool _closed;
        private int _recoveryFailures;

        internal GamePlayerCloudAutoSaveService(GamePlayerCloudProgressService cloud, PlayerCloudAutoSaveConfig config)
        {
            _cloud = cloud ?? throw new ArgumentNullException(nameof(cloud));
            config?.Validate();
            _isEnabled = config?.IsEnabled == true;
            _interval = TimeSpan.FromSeconds(_isEnabled ? config.IntervalSeconds : 60);
        }

        internal void Start()
        {
            lock (_lifecycleGate)
            {
                if (_loop == null && _isEnabled && !_closed)
                {
                    _loop = RunAsync();
                }
            }
        }

        internal Task TickAsync(CancellationToken token = default)
        {
            TaskCompletionSource<bool> completion;
            CancellationTokenSource linked;
            lock (_lifecycleGate)
            {
                if (!_isEnabled || _closed)
                {
                    return Task.CompletedTask;
                }

                token.ThrowIfCancellationRequested();
                if (_tick != null && !_tick.IsCompleted)
                {
                    return _tick;
                }

                linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _tick = completion.Task;
            }

            _ = CompleteTickAsync(linked, completion);
            return completion.Task;
        }

        private async Task CompleteTickAsync(CancellationTokenSource linked, TaskCompletionSource<bool> completion)
        {
            try
            {
                using (linked)
                {
                    await TickCoreAsync(linked.Token);
                }
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task TickCoreAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (_cloud.CanAutoRetryCheck)
            {
                await _cloud.CheckAsync(token);
            }

            token.ThrowIfCancellationRequested();
            if (_cloud.Capture().CanSave)
            {
                await _cloud.SaveAsync(token);
            }

            _recoveryFailures = _cloud.CanAutoRetryCheck
                ? Math.Min(_recoveryFailures + 1, 3) : 0;
        }

        internal Task CloseAsync()
        {
            TaskCompletionSource<bool> completion;
            Task loop;
            Task tick;
            lock (_lifecycleGate)
            {
                if (_closeTask != null)
                {
                    return _closeTask;
                }

                _closed = true;
                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _closeTask = completion.Task;
                loop = _loop;
                tick = _tick;
            }

            _ = CloseCoreAsync(loop, tick, completion);
            return completion.Task;
        }

        private async Task CloseCoreAsync(Task loop, Task tick, TaskCompletionSource<bool> completion)
        {
            System.Collections.Generic.List<Exception> failures = new System.Collections.Generic.List<Exception>();
            try
            {
                _lifetime.Cancel();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                if (loop != null)
                {
                    await loop;
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                if (tick != null)
                {
                    await tick;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
            finally
            {
                _lifetime.Dispose();
            }

            if (failures.Count == 0)
            {
                completion.TrySetResult(true);
            }
            else
            {
                completion.TrySetException(new AggregateException("Cloud autosave shutdown failed.", failures));
            }
        }

        private async Task RunAsync()
        {
            try
            {
                while (!_lifetime.IsCancellationRequested)
                {
                    long delayFactor = 1L << _recoveryFailures;
                    await Task.Delay(TimeSpan.FromTicks(_interval.Ticks * delayFactor), _lifetime.Token);
                    await TickAsync(_lifetime.Token);
                }
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
            }
        }
    }
}
