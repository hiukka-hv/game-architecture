using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    internal sealed partial class AnalyticsService
    {
        public Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task operation;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (_providerInitialized &&
                    (_current.State == AnalyticsServiceState.Ready ||
                     _current.State == AnalyticsServiceState.Degraded))
                {
                    return Task.CompletedTask;
                }

                operation = _initializationTask;

                if (operation == null)
                {
                    operation = InitializeOwnedAsync();
                    _initializationTask = operation;
                }
            }

            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task FlushAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task operation;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (!_providerInitialized || !_collectionEnabled)
                {
                    return Task.CompletedTask;
                }

                operation = _flushTask;

                if (operation == null)
                {
                    operation = FlushOwnedAsync();
                    _flushTask = operation;
                }
            }

            return WaitForCallerAsync(operation, cancellationToken);
        }

        private async Task InitializeOwnedAsync()
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot;

            lock (_sync)
            {
                snapshot = CreateSnapshotLocked(
                    AnalyticsServiceState.Initializing,
                    string.Empty);
            }

            NotifyChanged(snapshot);

            try
            {
                await _providerGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    if (!_providerInitialized)
                    {
                        ValidatePrivacyPurpose();
                        await _provider.InitializeAsync(
                                collectionEnabled: false,
                                _lifetime.Token)
                            .ConfigureAwait(false);

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            _providerInitialized = true;
                        }
                    }

                    await SynchronizeConsentWhileGateHeldAsync()
                        .ConfigureAwait(false);
                }
                finally
                {
                    _providerGate.Release();
                }
            }
            catch (OperationCanceledException)
                when (_lifetime.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                CancellationTokenSource collectionLifetime;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        collectionLifetime = null;
                        snapshot = null;
                    }
                    else
                    {
                        collectionLifetime = DisableCollectionLocked(
                            countPendingAsDropped: true);
                        snapshot = CreateSnapshotLocked(
                            _providerInitialized
                                ? AnalyticsServiceState.Degraded
                                : AnalyticsServiceState.Failed,
                            exception.Message);
                    }
                }

                CancelAndDispose(collectionLifetime);
                NotifyChanged(snapshot);
                throw;
            }
            finally
            {
                lock (_sync)
                {
                    _initializationTask = null;
                }
            }
        }

        private void ValidatePrivacyPurpose()
        {
            try
            {
                _ = _privacy.CanCollect(_options.PrivacyPurposeId);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    $"Analytics privacy purpose " +
                    $"'{_options.PrivacyPurposeId}' is not configured in " +
                    "the Privacy Consent catalog.",
                    exception);
            }
        }

        private async Task SynchronizeConsentAsync()
        {
            try
            {
                await _providerGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    lock (_sync)
                    {
                        if (_disposed || !_providerInitialized)
                        {
                            return;
                        }
                    }

                    await SynchronizeConsentWhileGateHeldAsync()
                        .ConfigureAwait(false);
                }
                finally
                {
                    _providerGate.Release();
                }
            }
            catch (OperationCanceledException)
                when (_lifetime.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                AnalyticsServiceSnapshot snapshot;
                CancellationTokenSource collectionLifetime;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    collectionLifetime = DisableCollectionLocked(
                        countPendingAsDropped: true);
                    snapshot = CreateSnapshotLocked(
                        _current.State == AnalyticsServiceState.Failed
                            ? AnalyticsServiceState.Failed
                            : AnalyticsServiceState.Degraded,
                        exception.Message);
                }

                CancelAndDispose(collectionLifetime);
                NotifyChanged(snapshot);
                throw;
            }
        }

        private async Task SynchronizeConsentWhileGateHeldAsync()
        {
            while (true)
            {
                long revision;
                bool desired;
                bool privacyReady;
                string error;

                lock (_sync)
                {
                    ThrowIfDisposedLocked();
                    revision = _privacyRevision;
                    EvaluatePrivacySnapshot(
                        _privacy.Current,
                        out desired,
                        out privacyReady,
                        out error);
                }

                if (error != null)
                {
                    await _provider.SetCollectionEnabledAsync(
                            enabled: false,
                            _lifetime.Token)
                        .ConfigureAwait(false);
                    throw new InvalidOperationException(error);
                }

                await _provider.SetCollectionEnabledAsync(
                        desired,
                        _lifetime.Token)
                    .ConfigureAwait(false);

                AnalyticsServiceSnapshot snapshot;
                CancellationTokenSource previousLifetime;

                lock (_sync)
                {
                    ThrowIfDisposedLocked();

                    if (revision != _privacyRevision)
                    {
                        continue;
                    }

                    previousLifetime = desired
                        ? EnableCollectionLocked()
                        : DisableCollectionLocked(
                            countPendingAsDropped: true);
                    snapshot = CreateSnapshotLocked(
                        privacyReady
                            ? AnalyticsServiceState.Ready
                            : AnalyticsServiceState.Degraded,
                        string.Empty);
                }

                CancelAndDispose(previousLifetime);
                NotifyChanged(snapshot);
                return;
            }
        }

        private async Task FlushOwnedAsync()
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot = null;

            try
            {
                await _providerGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    while (true)
                    {
                        AnalyticsEvent[] batch;
                        CancellationToken collectionToken;

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();

                            if (!_collectionEnabled ||
                                _collectionLifetime == null ||
                                _pending.Count == 0)
                            {
                                break;
                            }

                            int count = Math.Min(
                                _options.BatchSize,
                                _pending.Count);
                            batch = new AnalyticsEvent[count];
                            _pending.CopyTo(batch, 0);
                            collectionToken =
                                _collectionLifetime.Token;
                        }

                        await _provider.SendBatchAsync(
                                batch,
                                collectionToken)
                            .ConfigureAwait(false);

                        lock (_sync)
                        {
                            for (int index = 0;
                                 index < batch.Length &&
                                 _pending.Count > 0;
                                 index++)
                            {
                                if (!ReferenceEquals(
                                        _pending.Peek(),
                                        batch[index]))
                                {
                                    break;
                                }

                                _pending.Dequeue();
                            }

                            snapshot = RefreshSnapshotLocked();
                        }

                        NotifyChanged(snapshot);
                    }

                    CancellationToken providerFlushToken;

                    lock (_sync)
                    {
                        if (!_collectionEnabled ||
                            _collectionLifetime == null)
                        {
                            return;
                        }

                        providerFlushToken = _collectionLifetime.Token;
                    }

                    await _provider.FlushAsync(providerFlushToken)
                        .ConfigureAwait(false);

                    lock (_sync)
                    {
                        if (!_disposed && _collectionEnabled)
                        {
                            snapshot = CreateSnapshotLocked(
                                AnalyticsServiceState.Ready,
                                string.Empty);
                        }
                    }

                    NotifyChanged(snapshot);
                }
                finally
                {
                    _providerGate.Release();
                }
            }
            catch (OperationCanceledException)
            {
                if (_lifetime.IsCancellationRequested)
                {
                    throw;
                }

                // Consent revocation cancels the current collection epoch.
            }
            catch (Exception exception)
            {
                lock (_sync)
                {
                    if (!_disposed)
                    {
                        snapshot = CreateSnapshotLocked(
                            AnalyticsServiceState.Degraded,
                            exception.Message);
                    }
                }

                NotifyChanged(snapshot);
                throw;
            }
            finally
            {
                lock (_sync)
                {
                    _flushTask = null;
                }
            }
        }
    }
}
