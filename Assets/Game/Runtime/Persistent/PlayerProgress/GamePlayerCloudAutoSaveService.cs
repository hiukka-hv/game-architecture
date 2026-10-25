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
        private Task _closeTask;
        private bool _closed;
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

        internal async Task TickAsync(CancellationToken token = default)
        {
            if (!_isEnabled || _closed)
            {
                return;
            }

            token.ThrowIfCancellationRequested();
            if (_cloud.CanAutoRetryCheck)
            {
                await _cloud.CheckAsync(token);
            }

            if (_cloud.Capture().CanSave)
            {
                await _cloud.SaveAsync(token);
            }

            _recoveryFailures = _cloud.CanAutoRetryCheck
                ? Math.Min(_recoveryFailures + 1, 3) : 0;
        }

        internal Task CloseAsync()
        {
            lock (_lifecycleGate)
            {
                if (_closeTask != null)
                {
                    return _closeTask;
                }

                _closed = true;
                _lifetime.Cancel();
                _closeTask = CloseCoreAsync();
                return _closeTask;
            }
        }

        private async Task CloseCoreAsync()
        {
            try
            {
                if (_loop != null)
                {
                    await _loop;
                }
            }
            finally
            {
                _lifetime.Dispose();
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
