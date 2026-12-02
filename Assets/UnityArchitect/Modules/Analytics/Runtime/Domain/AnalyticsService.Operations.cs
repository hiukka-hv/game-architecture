using System;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Systems.Analytics
{
    internal sealed partial class AnalyticsService
    {
        public Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task operation;
            TaskCompletionSource<bool> completion = null;
            CancellationToken lifetimeToken = default;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                operation = _initializationTask;

                if (operation == null)
                {
                    if (_providerInitialized && !CollectionNeedsConvergenceLocked() &&
                        (!_collectionEnabled || _dirtyUserPropertyNames.Count == 0))
                    {
                        return Task.CompletedTask;
                    }

                    lifetimeToken = _lifetime.Token;
                    completion = CreateCompletionSource();
                    operation = completion.Task;
                    _initializationTask = operation;
                    _providerInitializationStarted = true;
                }
            }

            if (completion != null)
            {
                ObserveBackgroundOperation(operation);
                _ = RunInitializationAsync(completion, lifetimeToken);
            }

            return WaitForCallerAsync(operation, cancellationToken);
        }

        private async Task RunInitializationAsync(TaskCompletionSource<bool> completion, CancellationToken lifetimeToken)
        {
            Exception failure = null;
            OperationCanceledException cancellation = null;

            try
            {
                await InitializeOwnedAsync(lifetimeToken).ConfigureAwait(false);
                lifetimeToken.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException exception)
            {
                cancellation = exception;
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                lock (_sync)
                {
                    if (_disposed || lifetimeToken.IsCancellationRequested)
                    {
                        completion.TrySetCanceled(lifetimeToken);
                    }
                    else if (cancellation != null)
                    {
                        completion.TrySetCanceled(cancellation.CancellationToken);
                    }
                    else if (failure != null)
                    {
                        completion.TrySetException(failure);
                    }
                    else
                    {
                        completion.TrySetResult(true);
                    }

                    _initializationTask = null;
                }
            }
        }

        public Task FlushAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return WaitForCallerAsync(ScheduleFlush(background: false), cancellationToken);
        }

        public Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AnalyticsServiceSnapshot snapshot = null;
            CancellationTokenSource previousLifetime = null;
            Task operation = null;
            TaskCompletionSource<bool> completion = null;
            CancellationToken lifetimeToken = default;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _desiredCollectionEnabled = enabled;

                if (!enabled && (_collectionEnabled || _collectionLifetime != null))
                {
                    previousLifetime = DisableCollectionLocked(countPendingAsDropped: true);
                    snapshot = RefreshSnapshotLocked();
                }

                if (!_providerInitialized)
                {
                    if (enabled && !_providerInitializationStarted && !_collectionEnabled)
                    {
                        EnableCollectionLocked();
                        snapshot = RefreshSnapshotLocked();
                    }

                    operation = _initializationTask;
                }
                else
                {
                    operation = _collectionChangeTask;
                    if (operation == null && CollectionNeedsConvergenceLocked())
                    {
                        lifetimeToken = _lifetime.Token;
                        completion = CreateCompletionSource();
                        operation = completion.Task;
                        _collectionChangeTask = operation;
                    }
                    else if (operation == null)
                    {
                        operation = _initializationTask;
                    }
                }
            }

            try
            {
                try
                {
                    CancelAndDispose(previousLifetime);
                }
                finally
                {
                    NotifyChanged(snapshot);
                }
            }
            finally
            {
                if (completion != null)
                {
                    ObserveBackgroundOperation(operation);
                    _ = RunCollectionChangeAsync(completion, lifetimeToken);
                }
            }

            return operation == null ? Task.CompletedTask : WaitForCallerAsync(operation, cancellationToken);
        }

        private bool CollectionNeedsConvergenceLocked()
        {
            return _providerCollectionEnabled != _desiredCollectionEnabled || _collectionEnabled != _desiredCollectionEnabled;
        }

        private async Task InitializeOwnedAsync(CancellationToken lifetimeToken)
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot;
            bool requestFlush = false;

            lock (_sync)
            {
                lifetimeToken.ThrowIfCancellationRequested();
                ThrowIfDisposedLocked();
                _initializing = true;
                snapshot = RefreshSnapshotLocked();
            }

            NotifyChanged(snapshot);
            await _providerGate.WaitAsync(lifetimeToken).ConfigureAwait(false);

            try
            {
                bool initializeProvider;
                bool initialCollectionEnabled;
                lock (_sync)
                {
                    lifetimeToken.ThrowIfCancellationRequested();
                    ThrowIfDisposedLocked();
                    initializeProvider = !_providerInitialized;
                    initialCollectionEnabled = _desiredCollectionEnabled;
                }

                if (initializeProvider)
                {
                    await _provider.InitializeAsync(initialCollectionEnabled, lifetimeToken).ConfigureAwait(false);

                    lock (_sync)
                    {
                        lifetimeToken.ThrowIfCancellationRequested();
                        ThrowIfDisposedLocked();
                        _providerInitialized = true;
                        _providerCollectionEnabled = initialCollectionEnabled;
                        ClearHealthErrorLocked(HealthArea.Initialization);
                    }
                }

                await ConvergeCollectionUnderGateAsync(lifetimeToken, synchronizeProperties: true).ConfigureAwait(false);

                lock (_sync)
                {
                    lifetimeToken.ThrowIfCancellationRequested();
                    ThrowIfDisposedLocked();
                    _initializing = false;
                    snapshot = RefreshSnapshotLocked();
                    requestFlush = _collectionEnabled && _pending.Count > 0;
                }

                NotifyChanged(snapshot);
            }
            catch (Exception exception)
            {
                lock (_sync)
                {
                    _initializing = false;
                    if (!_disposed && !lifetimeToken.IsCancellationRequested && !_providerInitialized)
                    {
                        RecordHealthErrorLocked(HealthArea.Initialization, exception);
                    }

                    snapshot = _disposed ? null : RefreshSnapshotLocked();
                }

                NotifyChanged(snapshot);
                throw;
            }
            finally
            {
                _providerGate.Release();
            }

            if (requestFlush)
            {
                RequestBackgroundFlush();
            }
        }

        private async Task RunCollectionChangeAsync(TaskCompletionSource<bool> completion, CancellationToken lifetimeToken)
        {
            Exception failure = null;

            try
            {
                await Task.Yield();

                while (true)
                {
                    lifetimeToken.ThrowIfCancellationRequested();
                    await _providerGate.WaitAsync(lifetimeToken).ConfigureAwait(false);

                    try
                    {
                        bool changed = await ConvergeCollectionUnderGateAsync(lifetimeToken).ConfigureAwait(false);
                        AnalyticsServiceSnapshot snapshot = null;

                        lock (_sync)
                        {
                            lifetimeToken.ThrowIfCancellationRequested();
                            ThrowIfDisposedLocked();
                            if (changed)
                            {
                                snapshot = RefreshSnapshotLocked();
                            }
                        }

                        NotifyChanged(snapshot);
                    }
                    finally
                    {
                        _providerGate.Release();
                    }

                    lock (_sync)
                    {
                        lifetimeToken.ThrowIfCancellationRequested();
                        ThrowIfDisposedLocked();

                        if (!CollectionNeedsConvergenceLocked())
                        {
                            _collectionChangeTask = null;
                            completion.TrySetResult(true);
                            return;
                        }
                    }
                }
            }
            catch (OperationCanceledException exception) when (lifetimeToken.IsCancellationRequested)
            {
                failure = exception;
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            lock (_sync)
            {
                _collectionChangeTask = null;

                if (_disposed || lifetimeToken.IsCancellationRequested)
                {
                    completion.TrySetCanceled(lifetimeToken);
                }
                else if (failure is OperationCanceledException cancellation)
                {
                    completion.TrySetCanceled(cancellation.CancellationToken);
                }
                else
                {
                    completion.TrySetException(failure);
                }
            }
        }

        private async Task<bool> ConvergeCollectionUnderGateAsync(CancellationToken lifetimeToken, bool synchronizeProperties = false)
        {
            bool changed = false;

            while (true)
            {
                bool target;
                bool providerNeedsChange;

                lock (_sync)
                {
                    lifetimeToken.ThrowIfCancellationRequested();
                    ThrowIfDisposedLocked();
                    target = _desiredCollectionEnabled;
                    providerNeedsChange = _providerCollectionEnabled != target;

                    if (!CollectionNeedsConvergenceLocked() && !synchronizeProperties)
                    {
                        return changed;
                    }
                }

                if (providerNeedsChange)
                {
                    await SetProviderCollectionUnderGateAsync(target, lifetimeToken).ConfigureAwait(false);
                    changed = true;
                }

                CancellationToken collectionToken;
                bool applyProperties;
                lock (_sync)
                {
                    lifetimeToken.ThrowIfCancellationRequested();
                    ThrowIfDisposedLocked();

                    if (_desiredCollectionEnabled != target)
                    {
                        continue;
                    }

                    if (!target)
                    {
                        synchronizeProperties = false;
                        continue;
                    }

                    collectionToken = PrepareCollectionEpochLocked();
                    applyProperties = synchronizeProperties || providerNeedsChange || !_collectionEnabled;
                }

                if (applyProperties)
                {
                    try
                    {
                        await ApplyDirtyUserPropertiesUnderGateAsync(collectionToken, allowWhileEnabling: true).ConfigureAwait(false);
                    }
                    catch (Exception) when (IsCollectionEpochRevoked(lifetimeToken, collectionToken, allowWhileEnabling: true))
                    {
                        continue;
                    }
                }

                AnalyticsServiceSnapshot snapshot = null;
                lock (_sync)
                {
                    lifetimeToken.ThrowIfCancellationRequested();
                    ThrowIfDisposedLocked();

                    if (!IsCollectionEpochCurrentLocked(collectionToken, allowWhileEnabling: true))
                    {
                        continue;
                    }

                    if (!_collectionEnabled)
                    {
                        if (_dirtyUserPropertyNames.Count > 0)
                        {
                            continue;
                        }

                        EnableCollectionLocked();
                        changed = true;
                        snapshot = RefreshSnapshotLocked();
                    }

                    synchronizeProperties = false;
                }

                NotifyChanged(snapshot);
            }
        }

        private async Task SetProviderCollectionUnderGateAsync(bool target, CancellationToken lifetimeToken)
        {
            try
            {
                await _provider.SetCollectionEnabledAsync(target, lifetimeToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                CancellationTokenSource previousLifetime = null;
                AnalyticsServiceSnapshot snapshot = null;

                lock (_sync)
                {
                    if (!_disposed)
                    {
                        _providerCollectionEnabled = null;
                        if (_collectionEnabled || _collectionLifetime != null)
                        {
                            previousLifetime = DisableCollectionLocked(countPendingAsDropped: true);
                        }

                        if (!lifetimeToken.IsCancellationRequested)
                        {
                            RecordHealthErrorLocked(HealthArea.Collection, exception);
                        }

                        snapshot = RefreshSnapshotLocked();
                    }
                }

                try
                {
                    CancelAndDispose(previousLifetime);
                }
                finally
                {
                    NotifyChanged(snapshot);
                }
                throw;
            }

            lock (_sync)
            {
                lifetimeToken.ThrowIfCancellationRequested();
                ThrowIfDisposedLocked();
                _providerCollectionEnabled = target;
                ClearHealthErrorLocked(HealthArea.Collection);

                if (target)
                {
                    MarkAllUserPropertiesDirtyLocked();
                }
            }
        }

        private async Task RunFlushAsync(
            TaskCompletionSource<bool> completion,
            CancellationToken lifetimeToken,
            CancellationToken collectionToken)
        {
            bool completedNormally = false;
            Exception failure = null;

            try
            {
                completedNormally = await FlushOwnedAsync(lifetimeToken, collectionToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            AnalyticsServiceSnapshot snapshot = null;
            bool requestAnotherFlush = false;

            lock (_sync)
            {
                bool revoked = !IsCollectionEpochCurrentLocked(collectionToken);

                if (ReferenceEquals(_flushTask, completion.Task))
                {
                    _flushTask = null;
                    _flushCollectionToken = default;
                    requestAnotherFlush = !_disposed && _providerInitialized && _collectionEnabled &&
                                          _pending.Count >= _options.BatchSize &&
                                          (revoked || (completedNormally && failure == null));
                    snapshot = _disposed ? null : RefreshSnapshotLocked();
                }

                if (_disposed || lifetimeToken.IsCancellationRequested)
                {
                    completion.TrySetCanceled(lifetimeToken);
                }
                else if (failure != null)
                {
                    completion.TrySetException(failure);
                }
                else
                {
                    completion.TrySetResult(true);
                }
            }

            NotifyChanged(snapshot);
            if (requestAnotherFlush)
            {
                RequestBackgroundFlush();
            }
        }

        private async Task<bool> FlushOwnedAsync(CancellationToken lifetimeToken, CancellationToken collectionToken)
        {
            await Task.Yield();

            try
            {
                lock (_sync)
                {
                    ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                }

                await _providerGate.WaitAsync(collectionToken).ConfigureAwait(false);

                try
                {
                    lock (_sync)
                    {
                        ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                    }

                    await ApplyDirtyUserPropertiesUnderGateAsync(collectionToken).ConfigureAwait(false);
                    return await DeliverUnderGateAsync(lifetimeToken, collectionToken).ConfigureAwait(false);
                }
                finally
                {
                    _providerGate.Release();
                }
            }
            catch (OperationCanceledException) when (IsCollectionEpochRevoked(lifetimeToken, collectionToken))
            {
                // Revocation ends this best-effort flush without affecting the next collection epoch.
                return false;
            }
        }

        private async Task<bool> DeliverUnderGateAsync(CancellationToken lifetimeToken, CancellationToken collectionToken)
        {
            try
            {
                while (true)
                {
                    AnalyticsEvent[] batch;

                    lock (_sync)
                    {
                        ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                        batch = PeekBatchLocked();
                    }

                    if (batch.Length == 0)
                    {
                        break;
                    }

                    collectionToken.ThrowIfCancellationRequested();
                    await _provider.SendBatchAsync(batch, collectionToken).ConfigureAwait(false);

                    AnalyticsServiceSnapshot snapshot;
                    lock (_sync)
                    {
                        ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);

                        AddSentLocked(DequeueSentLocked(batch));
                        snapshot = RefreshSnapshotLocked();
                    }

                    NotifyChanged(snapshot);
                }

                lock (_sync)
                {
                    ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                }

                collectionToken.ThrowIfCancellationRequested();
                await _provider.FlushAsync(collectionToken).ConfigureAwait(false);

                AnalyticsServiceSnapshot completed;
                lock (_sync)
                {
                    ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                    ClearHealthErrorLocked(HealthArea.Delivery);
                    completed = RefreshSnapshotLocked();
                }

                NotifyChanged(completed);
                return true;
            }
            catch (Exception exception)
            {
                AnalyticsServiceSnapshot snapshot = null;
                lock (_sync)
                {
                    if (IsCollectionEpochCurrentLocked(collectionToken))
                    {
                        RecordHealthErrorLocked(HealthArea.Delivery, exception);
                        snapshot = RefreshSnapshotLocked();
                    }
                }

                NotifyChanged(snapshot);
                throw;
            }
        }

        /// <summary>Copies up to one batch from the head of the queue without removing it.</summary>
        private AnalyticsEvent[] PeekBatchLocked()
        {
            int count = Math.Min(_options.BatchSize, _pending.Count);
            var batch = new AnalyticsEvent[count];
            int index = 0;

            foreach (AnalyticsEvent analyticsEvent in _pending)
            {
                if (index == count)
                {
                    break;
                }

                batch[index++] = analyticsEvent;
            }

            return batch;
        }

        /// <summary>Removes the delivered events from the queue head and returns how many were removed.</summary>
        private int DequeueSentLocked(AnalyticsEvent[] batch)
        {
            int sentCount = 0;

            for (int index = 0; index < batch.Length && _pending.Count > 0; index++)
            {
                if (!ReferenceEquals(_pending.Peek(), batch[index]))
                {
                    break;
                }

                _pending.Dequeue();
                sentCount++;
            }

            return sentCount;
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
