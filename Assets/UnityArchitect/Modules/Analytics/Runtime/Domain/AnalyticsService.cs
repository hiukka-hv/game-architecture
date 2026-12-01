using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    internal sealed partial class AnalyticsService :
        IAnalyticsService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IAnalyticsProvider _provider;
        private readonly AnalyticsOptions _options;
        private readonly Queue<AnalyticsEvent> _pending;
        private readonly IAnalyticsFlushTrigger _flushTrigger;
        private readonly IAnalyticsUserPropertySource _userPropertySource;
        private readonly IAnalyticsEventSource _eventSource;
        private readonly IAnalyticsEventObserver _eventObserver;
        private readonly Dictionary<string, AnalyticsUserProperty>
            _userProperties =
                new Dictionary<string, AnalyticsUserProperty>(
                    StringComparer.Ordinal);
        private readonly HashSet<string> _dirtyUserPropertyNames =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();
        private readonly SemaphoreSlim _providerGate =
            new SemaphoreSlim(1, 1);

        private readonly List<Action> _unsubscribeActions = new List<Action>();

        private enum HealthArea
        {
            Initialization,
            Collection,
            Delivery,
            UserProperties,
            UserPropertySource,
            EventRequest
        }

        private readonly List<KeyValuePair<HealthArea, string>> _healthErrors = new List<KeyValuePair<HealthArea, string>>();
        private bool _initializing;
        private AnalyticsServiceSnapshot _current;
        private AnalyticsServiceSnapshot _pendingNotification;
        private AnalyticsServiceSnapshot _lastDispatchedSnapshot;
        private bool _dispatchingNotification;
        private CancellationTokenSource _collectionLifetime;
        private Task _initializationTask;
        private Task _flushTask;
        private CancellationToken _flushCollectionToken;
        private Task _collectionChangeTask;
        private Task _userPropertySyncTask;
        private CancellationToken _userPropertyCollectionToken;
        private bool _userPropertySyncRequested;
        private IReadOnlyDictionary<string, AnalyticsValue>
            _defaultProperties;
        private long _nextSequence;
        private long _sentEventCount;
        private long _droppedEventCount;
        private bool _providerInitialized;
        private bool _providerInitializationStarted;
        private bool? _providerCollectionEnabled;
        private bool _desiredCollectionEnabled;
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
            AnalyticsOptions options,
            IAnalyticsFlushTrigger flushTrigger = null,
            IAnalyticsUserPropertySource userPropertySource = null,
            IAnalyticsEventSource eventSource = null,
            IAnalyticsEventObserver eventObserver = null)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));
            _options = options
                ?? throw new ArgumentNullException(nameof(options));
            _pending = new Queue<AnalyticsEvent>(options.QueueCapacity);
            _defaultProperties = AnalyticsEvent.CopyDefaultProperties(
                null,
                options);
            _flushTrigger = flushTrigger;
            _userPropertySource = userPropertySource;
            _eventSource = eventSource;
            _eventObserver = eventObserver;
            _desiredCollectionEnabled = options.CollectionEnabled;
            _collectionEnabled = options.CollectionEnabled;

            try
            {
                LoadInitialUserProperties();

                if (_collectionEnabled)
                {
                    _collectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                }

                _current = RefreshSnapshotLocked();
                SubscribeSources();
            }
            catch (Exception constructionFailure)
            {
                lock (_sync)
                {
                    _disposed = true;
                }

                List<Exception> failures = new List<Exception>();
                UnsubscribeSources(failures);
                TryCleanup(() => CancelAndDispose(_collectionLifetime), failures);
                TryCleanup(() => CancelAndDispose(_lifetime), failures);
                TryCleanup(_providerGate.Dispose, failures);

                if (failures.Count > 0)
                {
                    failures.Insert(0, constructionFailure);
                    throw new AggregateException(
                        "Analytics construction and subscription rollback failed.", failures);
                }

                throw;
            }
        }

        public AnalyticsTrackResult Track(string eventName, IReadOnlyDictionary<string, AnalyticsValue> properties = null)
        {
            return TrackCore(eventName, properties, fromSource: false);
        }

        private AnalyticsTrackResult TrackCore(string eventName, IReadOnlyDictionary<string, AnalyticsValue> properties, bool fromSource)
        {
            IReadOnlyDictionary<string, AnalyticsValue> defaults;
            CancellationTokenSource collectionEpoch;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                defaults = _defaultProperties;
                collectionEpoch = _collectionEnabled ? _collectionLifetime : null;
            }

            long sequence = Interlocked.Increment(ref _nextSequence);
            var analyticsEvent = new AnalyticsEvent(
                sequence,
                eventName,
                properties,
                defaults,
                DateTimeOffset.UtcNow,
                _options);

            _provider.ValidateEvent(analyticsEvent);

            AnalyticsTrackResult result;
            AnalyticsServiceSnapshot snapshot;
            bool requestFlush;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                AnalyticsTrackStatus status;

                if (!_collectionEnabled || collectionEpoch == null || !ReferenceEquals(collectionEpoch, _collectionLifetime))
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
                    _pending.Enqueue(analyticsEvent);
                    status = AnalyticsTrackStatus.Accepted;
                }

                if (fromSource)
                {
                    ClearHealthErrorLocked(HealthArea.EventRequest);
                }

                requestFlush = status == AnalyticsTrackStatus.Accepted &&
                               _providerInitialized &&
                               _pending.Count >= _options.BatchSize;
                snapshot = RefreshSnapshotLocked();
                result = new AnalyticsTrackResult(status, _pending.Count);
            }

            NotifyChanged(snapshot);
            ObserveEvent(analyticsEvent, result);

            if (requestFlush)
            {
                RequestBackgroundFlush();
            }

            return result;
        }

        private void ObserveEvent(
            AnalyticsEvent analyticsEvent,
            AnalyticsTrackResult result)
        {
            if (_eventObserver == null)
            {
                return;
            }

            try
            {
                _eventObserver.Observe(analyticsEvent, result);
            }
            catch
            {
                // Diagnostics must never alter analytics delivery behavior.
            }
        }

        public void SetDefaultProperties(
            IReadOnlyDictionary<string, AnalyticsValue> properties)
        {
            IReadOnlyDictionary<string, AnalyticsValue> copy =
                AnalyticsEvent.CopyDefaultProperties(properties, _options);

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _defaultProperties = copy;
            }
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
                snapshot = RefreshSnapshotLocked();
            }

            List<Exception> failures = new List<Exception>();
            UnsubscribeSources(failures);
            TryCleanup(() => CancelAndDispose(collectionLifetime), failures);
            TryCleanup(() => CancelAndDispose(_lifetime), failures);
            NotifyChanged(snapshot);

            if (failures.Count > 0)
            {
                throw new AggregateException("Analytics source cleanup failed.", failures);
            }
        }

        private void SubscribeSources()
        {
            // Record each attempt before invoking source code: an add accessor can attach then throw.
            if (_flushTrigger != null)
            {
                _unsubscribeActions.Add(() => _flushTrigger.FlushRequested -= HandleFlushRequested);
                _flushTrigger.FlushRequested += HandleFlushRequested;
            }

            if (_userPropertySource != null)
            {
                _unsubscribeActions.Add(() => _userPropertySource.Changed -= HandleUserPropertyChanged);
                _userPropertySource.Changed += HandleUserPropertyChanged;
                _unsubscribeActions.Add(() => _userPropertySource.Failed -= RecordSourceFailure);
                _userPropertySource.Failed += RecordSourceFailure;
            }

            if (_eventSource != null)
            {
                _unsubscribeActions.Add(() => _eventSource.Requested -= HandleEventRequested);
                _eventSource.Requested += HandleEventRequested;
            }
        }

        private void UnsubscribeSources(List<Exception> failures)
        {
            for (int index = _unsubscribeActions.Count - 1; index >= 0; index--)
            {
                TryCleanup(_unsubscribeActions[index], failures);
            }

            _unsubscribeActions.Clear();
        }

        private static void TryCleanup(Action cleanup, List<Exception> failures)
        {
            try
            {
                cleanup();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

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

        private bool IsFlushRunningLocked()
        {
            return _flushTask != null && !_flushTask.IsCompleted && IsCollectionEpochCurrentLocked(_flushCollectionToken);
        }

        private void HandleFlushRequested()
        {
            RequestBackgroundFlush();
        }

        private void RequestBackgroundFlush()
        {
            _ = ScheduleFlush(background: true);
        }

        private Task ScheduleFlush(bool background)
        {
            Task operation;
            TaskCompletionSource<bool> completion = null;
            CancellationToken lifetimeToken = default;
            CancellationToken collectionToken;
            AnalyticsServiceSnapshot snapshot = null;

            lock (_sync)
            {
                if (background && _disposed)
                {
                    return Task.CompletedTask;
                }

                ThrowIfDisposedLocked();
                if (!_providerInitialized || !_collectionEnabled || _collectionLifetime == null ||
                    (background && _pending.Count == 0))
                {
                    return Task.CompletedTask;
                }

                collectionToken = _collectionLifetime.Token;
                operation = _flushTask;
                if (operation == null || _flushCollectionToken != collectionToken)
                {
                    lifetimeToken = _lifetime.Token;
                    completion = CreateCompletionSource();
                    operation = completion.Task;
                    _flushTask = operation;
                    _flushCollectionToken = collectionToken;
                    snapshot = RefreshSnapshotLocked();
                }
            }

            if (completion != null)
            {
                ObserveBackgroundOperation(operation);
                NotifyChanged(snapshot);
                _ = RunFlushAsync(completion, lifetimeToken, collectionToken);
            }

            return operation;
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

        private bool IsCollectionEpochRevoked(CancellationToken lifetimeToken, CancellationToken collectionToken, bool allowWhileEnabling = false)
        {
            lock (_sync)
            {
                return !_disposed && !lifetimeToken.IsCancellationRequested &&
                       !IsCollectionEpochCurrentLocked(collectionToken, allowWhileEnabling);
            }
        }

        private static void ObserveBackgroundOperation(Task operation)
        {
            if (operation == null)
            {
                return;
            }

            _ = operation.ContinueWith(
                task => _ = task.Exception,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously |
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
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
