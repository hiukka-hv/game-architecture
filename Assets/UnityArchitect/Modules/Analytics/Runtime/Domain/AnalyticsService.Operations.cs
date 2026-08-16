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
                        await _provider.InitializeAsync(
                                _options.CollectionEnabled,
                                _lifetime.Token)
                            .ConfigureAwait(false);

                        CancellationTokenSource previousLifetime;

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            _providerInitialized = true;
                            previousLifetime = _options.CollectionEnabled
                                ? EnableCollectionLocked()
                                : DisableCollectionLocked(
                                    countPendingAsDropped: true);
                            snapshot = CreateSnapshotLocked(
                                AnalyticsServiceState.Ready,
                                string.Empty);
                        }

                        CancelAndDispose(previousLifetime);
                        NotifyChanged(snapshot);
                    }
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

                // Collection shutdown cancels the current collection epoch.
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
