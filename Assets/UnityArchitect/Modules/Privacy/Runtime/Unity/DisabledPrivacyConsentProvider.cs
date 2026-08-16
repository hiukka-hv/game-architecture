using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    internal sealed class DisabledPrivacyConsentProvider :
        IPrivacyConsentProvider
    {
        private readonly object _sync = new object();
        private PrivacyConsentProviderSnapshot _current =
            PrivacyConsentProviderSnapshot.Uninitialized();
        private bool _disposed;

        public PrivacyConsentProviderSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public event Action<PrivacyConsentProviderSnapshot> Changed;

        public Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            if (purposes == null)
            {
                throw new ArgumentNullException(nameof(purposes));
            }

            var records = new PrivacyConsentRecord[purposes.Count];
            DateTimeOffset timestamp = DateTimeOffset.UtcNow;

            for (int index = 0; index < purposes.Count; index++)
            {
                PrivacyConsentDefinition purpose = purposes[index]
                    ?? throw new ArgumentException(
                        $"Privacy purpose at index {index} is null.",
                        nameof(purposes));
                records[index] = new PrivacyConsentRecord(
                    purpose.Id,
                    PrivacyConsentStatus.NotRequired,
                    timestamp);
            }

            Publish(
                new PrivacyConsentProviderSnapshot(
                    true,
                    false,
                    records));
            return Task.CompletedTask;
        }

        public Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            return Task.CompletedTask;
        }

        public Task RequestConsentAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            return Task.CompletedTask;
        }

        public Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                Changed = null;
            }
        }

        private void Publish(PrivacyConsentProviderSnapshot snapshot)
        {
            Action<PrivacyConsentProviderSnapshot> handlers;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _current = snapshot;
                handlers = Changed;
            }

            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<PrivacyConsentProviderSnapshot>)
                        invocationList[index]).Invoke(snapshot);
                }
                catch
                {
                    // Observers cannot corrupt provider ownership.
                }
            }
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
            }
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(DisabledPrivacyConsentProvider));
            }
        }
    }
}
