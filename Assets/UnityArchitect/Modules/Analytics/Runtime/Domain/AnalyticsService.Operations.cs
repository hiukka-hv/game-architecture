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
                     (_current.State == AnalyticsServiceState.Degraded &&
                      _dirtyUserPropertyNames.Count == 0)))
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
            AnalyticsServiceSnapshot snapshot = null;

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
                    snapshot = RefreshSnapshotLocked();
                }
            }

            NotifyChanged(snapshot);
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task SetCollectionEnabledAsync(
            bool enabled,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AnalyticsServiceSnapshot snapshot = null;
            CancellationTokenSource previousLifetime = null;
            Task operation = null;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _desiredCollectionEnabled = enabled;

                if (!_providerInitialized)
                {
                    if (_collectionEnabled != enabled)
                    {
                        previousLifetime = enabled
                            ? EnableCollectionLocked()
                            : DisableCollectionLocked(
                                countPendingAsDropped: true);
                        snapshot = RefreshSnapshotLocked();
                    }
                }
                else
                {
                    if (!enabled && _collectionEnabled)
                    {
                        previousLifetime = DisableCollectionLocked(
                            countPendingAsDropped: true);
                        snapshot = RefreshSnapshotLocked();
                    }

                    operation = _collectionChangeTask;

                    if (operation == null &&
                        (_providerCollectionEnabled !=
                         _desiredCollectionEnabled ||
                         _collectionEnabled !=
                         _desiredCollectionEnabled))
                    {
                        operation = ApplyCollectionStateOwnedAsync();
                        _collectionChangeTask = operation;
                    }
                }
            }

            CancelAndDispose(previousLifetime);
            NotifyChanged(snapshot);
            return operation == null
                ? Task.CompletedTask
                : WaitForCallerAsync(operation, cancellationToken);
        }

        private async Task InitializeOwnedAsync()
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot;
            bool requestFlush = false;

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
                        bool initialCollectionEnabled;

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            initialCollectionEnabled =
                                _collectionEnabled;
                        }

                        await _provider.InitializeAsync(
                                initialCollectionEnabled,
                                _lifetime.Token)
                            .ConfigureAwait(false);

                        bool requestedCollectionEnabled;

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            _providerInitialized = true;
                            _providerCollectionEnabled =
                                initialCollectionEnabled;
                            requestedCollectionEnabled =
                                _desiredCollectionEnabled;
                        }

                        if (requestedCollectionEnabled !=
                            initialCollectionEnabled)
                        {
                            await _provider.SetCollectionEnabledAsync(
                                    requestedCollectionEnabled,
                                    _lifetime.Token)
                                .ConfigureAwait(false);

                            lock (_sync)
                            {
                                ThrowIfDisposedLocked();
                                _providerCollectionEnabled =
                                    requestedCollectionEnabled;
                            }
                        }

                        if (requestedCollectionEnabled)
                        {
                            await ApplyDirtyUserPropertiesUnderGateAsync(
                                    _lifetime.Token,
                                    allowWhileEnabling: true)
                                .ConfigureAwait(false);
                        }

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            snapshot = CreateSnapshotLocked(
                                AnalyticsServiceState.Ready,
                                string.Empty);
                            requestFlush = _collectionEnabled &&
                                           _pending.Count > 0;
                        }

                        NotifyChanged(snapshot);
                    }
                    else
                    {
                        bool collectionEnabled;

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            collectionEnabled = _collectionEnabled;
                        }

                        if (collectionEnabled)
                        {
                            await ApplyDirtyUserPropertiesUnderGateAsync(
                                    _lifetime.Token)
                                .ConfigureAwait(false);
                        }

                        lock (_sync)
                        {
                            ThrowIfDisposedLocked();
                            snapshot = CreateSnapshotLocked(
                                AnalyticsServiceState.Ready,
                                string.Empty);
                            requestFlush = _collectionEnabled &&
                                           _pending.Count > 0;
                        }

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
                lock (_sync)
                {
                    if (_disposed)
                    {
                        snapshot = null;
                    }
                    else
                    {
                        snapshot = CreateSnapshotLocked(
                            _providerInitialized
                                ? AnalyticsServiceState.Degraded
                                : AnalyticsServiceState.Failed,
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
                    _initializationTask = null;
                }
            }

            if (requestFlush)
            {
                RequestBackgroundFlush();
            }
        }

        private async Task ApplyCollectionStateOwnedAsync()
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot = null;
            bool completedNormally = false;

            try
            {
                while (true)
                {
                    bool target;

                    lock (_sync)
                    {
                        ThrowIfDisposedLocked();
                        target = _desiredCollectionEnabled;

                        if (_providerCollectionEnabled == target &&
                            _collectionEnabled == target)
                        {
                            break;
                        }
                    }

                    await _providerGate.WaitAsync(_lifetime.Token)
                        .ConfigureAwait(false);

                    try
                    {
                        await _provider.SetCollectionEnabledAsync(
                                target,
                                _lifetime.Token)
                            .ConfigureAwait(false);

                        if (target)
                        {
                            lock (_sync)
                            {
                                ThrowIfDisposedLocked();
                                MarkAllUserPropertiesDirtyLocked();
                            }

                            await ApplyDirtyUserPropertiesUnderGateAsync(
                                    _lifetime.Token,
                                    allowWhileEnabling: true)
                                .ConfigureAwait(false);
                        }
                    }
                    finally
                    {
                        _providerGate.Release();
                    }

                    CancellationTokenSource previousLifetime = null;

                    lock (_sync)
                    {
                        ThrowIfDisposedLocked();
                        _providerCollectionEnabled = target;

                        if (target && _desiredCollectionEnabled)
                        {
                            previousLifetime = EnableCollectionLocked();
                        }

                        snapshot = CreateSnapshotLocked(
                            AnalyticsServiceState.Ready,
                            string.Empty);
                    }

                    CancelAndDispose(previousLifetime);
                    NotifyChanged(snapshot);
                }

                completedNormally = true;
            }
            catch (OperationCanceledException)
                when (_lifetime.IsCancellationRequested)
            {
                throw;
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
                Task followUp = null;

                lock (_sync)
                {
                    _collectionChangeTask = null;

                    if (completedNormally &&
                        !_disposed &&
                        _providerInitialized &&
                        (_providerCollectionEnabled !=
                         _desiredCollectionEnabled ||
                         _collectionEnabled !=
                         _desiredCollectionEnabled))
                    {
                        followUp = ApplyCollectionStateOwnedAsync();
                        _collectionChangeTask = followUp;
                    }
                }

                if (followUp != null)
                {
                    await followUp.ConfigureAwait(false);
                }
            }
        }

        private async Task FlushOwnedAsync()
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot = null;
            bool completedNormally = false;

            try
            {
                await _providerGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    await ApplyDirtyUserPropertiesUnderGateAsync(
                            _lifetime.Token)
                        .ConfigureAwait(false);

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
                            int sentCount = 0;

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
                                sentCount++;
                            }

                            AddSentLocked(sentCount);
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
                    completedNormally = true;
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
                bool requestAnotherFlush;

                lock (_sync)
                {
                    _flushTask = null;
                    requestAnotherFlush = completedNormally &&
                                          !_disposed &&
                                          _providerInitialized &&
                                          _collectionEnabled &&
                                          _pending.Count >=
                                              _options.BatchSize;
                    snapshot = _disposed
                        ? null
                        : RefreshSnapshotLocked();
                }

                NotifyChanged(snapshot);

                if (requestAnotherFlush)
                {
                    RequestBackgroundFlush();
                }
            }
        }

        private void AddSentLocked(int count)
        {
            if (count <= 0 || _sentEventCount == long.MaxValue)
            {
                return;
            }

            _sentEventCount = count > long.MaxValue - _sentEventCount
                ? long.MaxValue
                : _sentEventCount + count;
        }
    }
}
