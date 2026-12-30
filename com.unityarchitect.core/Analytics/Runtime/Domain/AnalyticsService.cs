using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.SafeEventInvoker;
using static UnityArchitect.Core.Async.TaskCancellation;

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
        private readonly IAnalyticsUserPropertyObserver _userPropertyObserver;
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
        private FlushRun _flushRun;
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
            IAnalyticsEventObserver eventObserver = null,
            IAnalyticsUserPropertyObserver userPropertyObserver = null)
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
            _userPropertyObserver = userPropertyObserver;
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
                if (_disposed)
                {
                    return new AnalyticsTrackResult(AnalyticsTrackStatus.DroppedDisposed, 0);
                }

                if (!_options.Sends(eventName))
                {
                    return new AnalyticsTrackResult(AnalyticsTrackStatus.DroppedNotSent, _pending.Count);
                }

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

            bool backgrounded = _flushTrigger?.IsBackgrounded == true;
            AnalyticsTrackResult result;
            AnalyticsServiceSnapshot snapshot;
            bool requestFlush;

            lock (_sync)
            {
                if (_disposed)
                {
                    return new AnalyticsTrackResult(AnalyticsTrackStatus.DroppedDisposed, 0);
                }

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
                               (backgrounded || _pending.Count >= _options.BatchSize);
                snapshot = RefreshSnapshotLocked();
                result = new AnalyticsTrackResult(status, _pending.Count);
            }

            NotifyChanged(snapshot);
            ObserveEvent(analyticsEvent, result);

            if (requestFlush)
            {
                _ = ScheduleFlush(background: true, inline: backgrounded);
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

        private bool IsFlushRunningLocked()
        {
            return _flushRun != null && !_flushRun.Task.IsCompleted &&
                   IsCollectionEpochCurrentLocked(_flushRun.CollectionToken);
        }

        // A trigger fires on the main thread right before the app may be suspended, so delivery starts inline
        // instead of waiting for a frame that a backgrounded app never runs.
        private void HandleFlushRequested()
        {
            _ = ScheduleFlush(background: true, inline: true);
        }

        private void RequestBackgroundFlush()
        {
            _ = ScheduleFlush(background: true);
        }

        private Task ScheduleFlush(bool background, bool inline = false)
        {
            FlushRun run;
            bool published = false;
            bool startNow;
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

                CancellationToken collectionToken = _collectionLifetime.Token;
                run = _flushRun;
                if (run == null || run.CollectionToken != collectionToken)
                {
                    run = new FlushRun(_lifetime.Token, collectionToken);
                    _flushRun = run;
                    published = true;
                    snapshot = RefreshSnapshotLocked();
                }

                // An inline request also starts a flush that still waits for the next frame.
                startNow = inline && run.TryStart();
            }

            if (published)
            {
                ObserveBackgroundOperation(run.Task);
                NotifyChanged(snapshot);
            }

            if (startNow)
            {
                _ = RunFlushAsync(run);
            }
            else if (published)
            {
                _ = RunFlushOnNextFrameAsync(run);
            }

            return run.Task;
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

    }
}
