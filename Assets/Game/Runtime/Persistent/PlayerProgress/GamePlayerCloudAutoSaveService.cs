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
        private Task _loop;

        internal GamePlayerCloudAutoSaveService(GamePlayerCloudProgressService cloud, PlayerCloudAutoSaveConfig config)
        {
            _cloud = cloud;
            config?.Validate();
            _isEnabled = config?.IsEnabled == true;
            _interval = TimeSpan.FromSeconds(_isEnabled ? config.IntervalSeconds : 60);
        }

        internal void Start()
        {
            if (_loop == null && _isEnabled)
            {
                _loop = RunAsync();
            }
        }

        internal Task TickAsync(CancellationToken token = default)
            => _isEnabled && _cloud.Capture().CanSave ? _cloud.SaveAsync(token) : Task.CompletedTask;

        internal async Task CloseAsync()
        {
            _lifetime.Cancel();
            if (_loop != null)
            {
                await _loop;
            }
        }

        private async Task RunAsync()
        {
            try
            {
                while (!_lifetime.IsCancellationRequested)
                {
                    await Task.Delay(_interval, _lifetime.Token);
                    await TickAsync(_lifetime.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
