using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.SafeEventInvoker;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Systems.Analytics
{
    // Collection epochs, health entries, snapshots and change notification.
    internal sealed partial class AnalyticsService
    {
        private CancellationToken PrepareCollectionEpochLocked()
        {
            if (_collectionLifetime == null)
            {
                _collectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                MarkAllUserPropertiesDirtyLocked();
            }

            return _collectionLifetime.Token;
        }

        private void EnableCollectionLocked()
        {
            PrepareCollectionEpochLocked();
            _collectionEnabled = true;
        }

        private CancellationTokenSource DisableCollectionLocked(
            bool countPendingAsDropped)
        {
            CancellationTokenSource previous = _collectionLifetime;
            _collectionLifetime = null;
            _collectionEnabled = false;
            ClearHealthErrorLocked(HealthArea.Delivery);
            ClearHealthErrorLocked(HealthArea.UserProperties);

            if (_pending.Count > 0)
            {
                if (countPendingAsDropped)
                {
                    AddDroppedLocked(_pending.Count);
                }

                _pending.Clear();
            }

            return previous;
        }

        private void AddDroppedLocked(long count)
        {
            if (count <= 0 || _droppedEventCount == long.MaxValue)
            {
                return;
            }

            _droppedEventCount = count > long.MaxValue - _droppedEventCount
                ? long.MaxValue
                : _droppedEventCount + count;
        }

        private void RecordHealthErrorLocked(HealthArea area, Exception exception)
        {
            ClearHealthErrorLocked(area);
            _healthErrors.Add(new KeyValuePair<HealthArea, string>(area, exception.Message));
        }

        private bool ClearHealthErrorLocked(HealthArea area)
        {
            return _healthErrors.RemoveAll(entry => entry.Key == area) > 0;
        }

        private AnalyticsServiceState ResolveStateLocked()
        {
            if (_disposed)
            {
                return AnalyticsServiceState.Disposed;
            }

            if (_initializing)
            {
                return AnalyticsServiceState.Initializing;
            }

            if (!_providerInitialized)
            {
                return _healthErrors.Exists(entry => entry.Key == HealthArea.Initialization)
                    ? AnalyticsServiceState.Failed
                    : AnalyticsServiceState.Uninitialized;
            }

            return _healthErrors.Exists(entry => entry.Key != HealthArea.EventRequest)
                ? AnalyticsServiceState.Degraded
                : AnalyticsServiceState.Ready;
        }

        private AnalyticsServiceSnapshot RefreshSnapshotLocked()
        {
            string error = _disposed || _healthErrors.Count == 0 ? string.Empty : _healthErrors[_healthErrors.Count - 1].Value;
            _current = new AnalyticsServiceSnapshot(
                ResolveStateLocked(),
                _providerInitialized,
                _collectionEnabled,
                IsFlushRunningLocked(),
                _pending.Count,
                _dirtyUserPropertyNames.Count,
                _sentEventCount,
                _droppedEventCount,
                error);
            return _current;
        }

        private bool IsCollectionEpochCurrentLocked(CancellationToken collectionToken, bool allowWhileEnabling = false)
        {
            return !_disposed && _desiredCollectionEnabled && (_collectionEnabled || allowWhileEnabling) &&
                   _collectionLifetime != null && _collectionLifetime.Token == collectionToken &&
                   !collectionToken.IsCancellationRequested;
        }

        private void ThrowIfCollectionEpochEndedLocked(CancellationToken lifetimeToken, CancellationToken collectionToken)
        {
            if (_disposed || lifetimeToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(lifetimeToken);
            }

            if (!IsCollectionEpochCurrentLocked(collectionToken))
            {
                throw new OperationCanceledException(collectionToken);
            }
        }

        private bool IsCollectionEpochRevoked(
            CancellationToken lifetimeToken,
            CancellationToken collectionToken,
            bool allowWhileEnabling = false)
        {
            lock (_sync)
            {
                return !_disposed && !lifetimeToken.IsCancellationRequested &&
                       !IsCollectionEpochCurrentLocked(collectionToken, allowWhileEnabling);
            }
        }

        private void NotifyChanged(AnalyticsServiceSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            lock (_sync)
            {
                // Notifications represent current state, not an exhaustive transition history.
                if (!ReferenceEquals(snapshot, _current) || ReferenceEquals(snapshot, _lastDispatchedSnapshot))
                {
                    return;
                }

                _pendingNotification = snapshot;
                if (_dispatchingNotification)
                {
                    return;
                }

                _dispatchingNotification = true;
            }

            while (true)
            {
                Action<AnalyticsServiceSnapshot> handlers;
                AnalyticsServiceSnapshot next;

                lock (_sync)
                {
                    next = _pendingNotification;
                    _pendingNotification = null;
                    if (next == null)
                    {
                        _dispatchingNotification = false;
                        return;
                    }

                    if (!ReferenceEquals(next, _current) || ReferenceEquals(next, _lastDispatchedSnapshot))
                    {
                        continue;
                    }

                    _lastDispatchedSnapshot = next;
                    handlers = Changed;
                }

                InvokeSafely(handlers, next);
            }
        }

        private static void CancelAndDispose(
            CancellationTokenSource cancellation)
        {
            if (cancellation == null)
            {
                return;
            }

            try
            {
                cancellation.Cancel();
            }
            finally
            {
                cancellation.Dispose();
            }
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
