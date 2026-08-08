using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Systems.Analytics
{
    internal sealed partial class AnalyticsService :
        IAnalyticsService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IAnalyticsProvider _provider;
        private readonly IPrivacyConsentService _privacy;
        private readonly AnalyticsOptions _options;
        private readonly Queue<AnalyticsEvent> _pending;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();
        private readonly SemaphoreSlim _providerGate =
            new SemaphoreSlim(1, 1);

        private AnalyticsServiceSnapshot _current;
        private CancellationTokenSource _collectionLifetime;
        private Task _initializationTask;
        private Task _flushTask;
        private long _nextSequence;
        private long _droppedEventCount;
        private long _privacyRevision;
        private bool _providerInitialized;
        private bool _collectionEnabled;
        private bool _disposed;

        public event Action<AnalyticsServiceSnapshot> Changed;

        public AnalyticsServiceSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public AnalyticsService(
            IAnalyticsProvider provider,
            IPrivacyConsentService privacy,
            AnalyticsOptions options)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));
            _privacy = privacy
                ?? throw new ArgumentNullException(nameof(privacy));
            _options = options
                ?? throw new ArgumentNullException(nameof(options));
            _pending = new Queue<AnalyticsEvent>(options.QueueCapacity);
            _current = CreateSnapshotLocked(
                AnalyticsServiceState.Uninitialized,
                string.Empty);
            _privacy.Changed += HandlePrivacyChanged;
        }

        public AnalyticsTrackResult Track(
            string eventName,
            IReadOnlyDictionary<string, AnalyticsValue> properties = null)
        {
            long sequence = Interlocked.Increment(ref _nextSequence);
            var analyticsEvent = new AnalyticsEvent(
                sequence,
                eventName,
                properties,
                DateTimeOffset.UtcNow,
                _options);

            AnalyticsTrackResult result;
            AnalyticsServiceSnapshot snapshot;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                AnalyticsTrackStatus status;

                if (!_providerInitialized)
                {
                    status = AnalyticsTrackStatus.DroppedNotReady;
                    AddDroppedLocked(1);
                }
                else if (!_collectionEnabled)
                {
                    status =
                        AnalyticsTrackStatus.DroppedCollectionDisabled;
                    AddDroppedLocked(1);
                }
                else if (_pending.Count >= _options.QueueCapacity)
                {
                    status = AnalyticsTrackStatus.DroppedQueueFull;
                    AddDroppedLocked(1);
                }
                else
                {
                    _provider.ValidateEvent(analyticsEvent);
                    _pending.Enqueue(analyticsEvent);
                    status = AnalyticsTrackStatus.Accepted;
                }

                snapshot = RefreshSnapshotLocked();
                result = new AnalyticsTrackResult(status, _pending.Count);
            }

            NotifyChanged(snapshot);
            return result;
        }

        public void Dispose()
        {
            AnalyticsServiceSnapshot snapshot;
            CancellationTokenSource collectionLifetime;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                collectionLifetime = DisableCollectionLocked(
                    countPendingAsDropped: true);
                snapshot = CreateSnapshotLocked(
                    AnalyticsServiceState.Disposed,
                    string.Empty);
            }

            _privacy.Changed -= HandlePrivacyChanged;
            CancelAndDispose(collectionLifetime);
            _lifetime.Cancel();
            _lifetime.Dispose();
            InvokeSafely(Changed, snapshot);
        }

        private void HandlePrivacyChanged(
            PrivacyConsentServiceSnapshot privacySnapshot)
        {
            if (privacySnapshot == null)
            {
                return;
            }

            AnalyticsServiceSnapshot snapshot = null;
            CancellationTokenSource collectionLifetime = null;
            bool synchronize = false;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _privacyRevision++;
                EvaluatePrivacySnapshot(
                    privacySnapshot,
                    out bool desired,
                    out bool privacyReady,
                    out string error);

                if (!desired)
                {
                    collectionLifetime = DisableCollectionLocked(
                        countPendingAsDropped: true);
                }

                if (_providerInitialized)
                {
                    AnalyticsServiceState state = error == null
                        ? desired && !_collectionEnabled
                            ? AnalyticsServiceState.Degraded
                            : privacyReady
                            ? AnalyticsServiceState.Ready
                            : AnalyticsServiceState.Degraded
                        : AnalyticsServiceState.Failed;
                    snapshot = CreateSnapshotLocked(
                        state,
                        error ?? string.Empty);
                    synchronize = true;
                }
            }

            CancelAndDispose(collectionLifetime);
            NotifyChanged(snapshot);

            if (synchronize)
            {
                _ = ObserveFailureAsync(SynchronizeConsentAsync());
            }
        }

        private void EvaluatePrivacySnapshot(
            PrivacyConsentServiceSnapshot privacySnapshot,
            out bool desired,
            out bool privacyReady,
            out string error)
        {
            privacyReady =
                privacySnapshot.State == PrivacyConsentServiceState.Ready;
            desired = false;
            error = null;

            if (!privacySnapshot.TryGet(
                    _options.PrivacyPurposeId,
                    out PrivacyConsentRecord record))
            {
                if (privacySnapshot.State ==
                    PrivacyConsentServiceState.Ready)
                {
                    error =
                        $"Analytics privacy purpose " +
                        $"'{_options.PrivacyPurposeId}' is missing from " +
                        "the Privacy Consent catalog.";
                }

                return;
            }

            desired = privacyReady && record.CanCollect;
        }

        private CancellationTokenSource EnableCollectionLocked()
        {
            if (_collectionEnabled && _collectionLifetime != null)
            {
                return null;
            }

            CancellationTokenSource previous = _collectionLifetime;
            _collectionLifetime =
                CancellationTokenSource.CreateLinkedTokenSource(
                    _lifetime.Token);
            _collectionEnabled = true;
            return previous;
        }

        private CancellationTokenSource DisableCollectionLocked(
            bool countPendingAsDropped)
        {
            CancellationTokenSource previous = _collectionLifetime;
            _collectionLifetime = null;
            _collectionEnabled = false;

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

        private AnalyticsServiceSnapshot RefreshSnapshotLocked()
        {
            _current = new AnalyticsServiceSnapshot(
                _current.State,
                _collectionEnabled,
                _pending.Count,
                _droppedEventCount,
                _current.LastError);
            return _current;
        }

        private AnalyticsServiceSnapshot CreateSnapshotLocked(
            AnalyticsServiceState state,
            string error)
        {
            _current = new AnalyticsServiceSnapshot(
                state,
                _collectionEnabled,
                _pending.Count,
                _droppedEventCount,
                error);
            return _current;
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(AnalyticsService));
            }
        }

        private void NotifyChanged(AnalyticsServiceSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            if (snapshot.State != AnalyticsServiceState.Disposed)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }
                }
            }

            InvokeSafely(Changed, snapshot);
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

        private static void InvokeSafely<T>(Action<T> handlers, T value)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Observers must not corrupt analytics ownership.
                }
            }
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task ObserveFailureAsync(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch
            {
                // Consent synchronization publishes failure through snapshot.
            }
        }

        private static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task.ConfigureAwait(false);
                return;
            }

            TaskCompletionSource<bool> cancellation =
                CreateCompletionSource();

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (task != await Task.WhenAny(task, cancellation.Task)
                        .ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }
    }
}
