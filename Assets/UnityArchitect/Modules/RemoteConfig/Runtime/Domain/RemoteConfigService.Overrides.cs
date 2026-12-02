using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    internal sealed partial class RemoteConfigService
    {
        public bool IsOverridden(string key)
        {
            lock (_stateGate)
            {
                return key != null && _overrides.ContainsKey(key);
            }
        }

        public Task SetOverrideAsync(string key, RemoteConfigValue value,
            CancellationToken cancellationToken = default)
        {
            if (key == null || !_defaults.TryGetValue(key, out RemoteConfigValue expected) ||
                expected.Type != value.Type)
            {
                throw new ArgumentException("Override must match a declared key and value type.", nameof(key));
            }
            value.Validate(key);
            return ChangeOverrideAsync(key, value, cancellationToken);
        }

        public Task ClearOverrideAsync(string key, CancellationToken cancellationToken = default)
        {
            if (key == null || !_defaults.ContainsKey(key))
            {
                throw new ArgumentException("Unknown Remote Config key.", nameof(key));
            }
            return ChangeOverrideAsync(key, null, cancellationToken);
        }

        private async Task ChangeOverrideAsync(string key, RemoteConfigValue? value,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, _shutdownSource.Token))
            {
                await _refreshGate.WaitAsync(source.Token);
                try
                {
                    lock (_stateGate)
                    {
                        ThrowIfOperationDisposedLocked();
                        source.Token.ThrowIfCancellationRequested();
                        if (value.HasValue)
                        {
                            _overrides[key] = value.Value;
                        }
                        else
                        {
                            _overrides.Remove(key);
                        }
                    }
                    await CommitSnapshotAsync(BaseSnapshot, _baseSnapshotError, CancellationToken.None, true);
                }
                finally
                {
                    _refreshGate.Release();
                }
            }
        }
    }
}
