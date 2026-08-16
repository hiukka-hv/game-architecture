using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public sealed class DisabledAdvertisingConsentService :
        IAdvertisingConsentService
    {
        private static readonly AdvertisingConsentSnapshot DisabledSnapshot =
            new AdvertisingConsentSnapshot(
                true,
                false,
                AdvertisingConsentStatus.NotRequired);

        private bool _disposed;

        public AdvertisingConsentSnapshot Current
        {
            get
            {
                ThrowIfDisposed();
                return DisabledSnapshot;
            }
        }

        public event Action<AdvertisingConsentSnapshot> Changed
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(DisabledAdvertisingConsentService));
            }
        }
    }
}
