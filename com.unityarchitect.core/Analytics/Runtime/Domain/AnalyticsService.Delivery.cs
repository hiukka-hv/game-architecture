using System;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Systems.Analytics
{
    // Background flush and batch delivery under the provider gate.
    internal sealed partial class AnalyticsService
    {
        private async Task RunFlushAsync(
            TaskCompletionSource<bool> completion,
            CancellationToken lifetimeToken,
            CancellationToken collectionToken,
            bool inline)
        {
            bool completedNormally = false;
            Exception failure = null;

            try
            {
                completedNormally = await FlushOwnedAsync(lifetimeToken, collectionToken, inline).ConfigureAwait(false);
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

        private async Task<bool> FlushOwnedAsync(
            CancellationToken lifetimeToken,
            CancellationToken collectionToken,
            bool inline)
        {
            if (!inline)
            {
                // A batch-size flush leaves the tracking caller before any provider call runs.
                await Task.Yield();
            }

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
