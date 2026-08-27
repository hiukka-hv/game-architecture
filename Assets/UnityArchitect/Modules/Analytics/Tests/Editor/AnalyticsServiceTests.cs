using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class AnalyticsServiceTests
    {
        [Test]
        public async Task PreInitializationEventFlushesAfterInitialization()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 8);

            AnalyticsTrackResult track = service.Track("startup_begin");

            Assert.That(track.Status, Is.EqualTo(AnalyticsTrackStatus.Accepted));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));

            await service.InitializeAsync();
            await provider.WaitForSentCountAsync(1);

            Assert.That(service.Current.IsInitialized, Is.True);
            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.SentEventCount, Is.EqualTo(1));
        }

        [Test]
        public async Task InitializationFailureRetainsQueueForRetry()
        {
            var provider = new RecordingAnalyticsProvider
            {
                InitializeFailuresRemaining = 1
            };
            using var service = CreateService(provider, batchSize: 8);
            service.Track("startup_begin");

            await AssertThrowsAsync<InvalidOperationException>(
                () => service.InitializeAsync());

            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            Assert.That(service.Current.DroppedEventCount, Is.Zero);

            await service.InitializeAsync();
            await provider.WaitForSentCountAsync(1);

            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task BatchThresholdStartsSingleFlightFlush()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 2);
            await service.InitializeAsync();

            service.Track("first");
            service.Track("second");
            await provider.WaitForSentCountAsync(2);

            Assert.That(provider.MaximumConcurrentSends, Is.EqualTo(1));
            Assert.That(service.Current.SentEventCount, Is.EqualTo(2));
        }

        [Test]
        public void FullQueueDropsNewestEvent()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(
                provider,
                queueCapacity: 2,
                batchSize: 2);

            Assert.That(service.Track("first").Accepted, Is.True);
            Assert.That(service.Track("second").Accepted, Is.True);
            AnalyticsTrackResult third = service.Track("third");

            Assert.That(
                third.Status,
                Is.EqualTo(AnalyticsTrackStatus.DroppedQueueFull));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(2));
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
        }

        [Test]
        public async Task RuntimeDisableClearsQueueAndEnableReopensCollection()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 1);
            service.Track("queued_before_disable");

            await service.SetCollectionEnabledAsync(false);

            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
            Assert.That(
                service.Track("disabled").Status,
                Is.EqualTo(
                    AnalyticsTrackStatus.DroppedCollectionDisabled));

            await service.InitializeAsync();
            await service.SetCollectionEnabledAsync(true);
            service.Track("enabled_again");
            await provider.WaitForSentCountAsync(1);

            CollectionAssert.AreEqual(
                new[] { false, true },
                provider.CollectionStates);
        }

        [Test]
        public async Task EventPropertiesOverrideImmutableDefaults()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 8);
            service.SetDefaultProperties(
                new Dictionary<string, AnalyticsValue>
                {
                    ["content_version"] =
                        AnalyticsValue.FromString("one"),
                    ["build_variant"] =
                        AnalyticsValue.FromString("production")
                });
            service.Track(
                "content_opened",
                new Dictionary<string, AnalyticsValue>
                {
                    ["content_version"] =
                        AnalyticsValue.FromString("two")
                });
            service.SetDefaultProperties(
                new Dictionary<string, AnalyticsValue>
                {
                    ["content_version"] =
                        AnalyticsValue.FromString("three")
                });

            await service.InitializeAsync();
            await provider.WaitForSentCountAsync(1);

            AnalyticsEvent sent = provider.SentEvents[0];
            Assert.That(
                sent.Properties["content_version"].ToString(),
                Is.EqualTo("two"));
            Assert.That(
                sent.Properties["build_variant"].ToString(),
                Is.EqualTo("production"));
        }

        [Test]
        public async Task LifecycleRequestFlushesSmallBatch()
        {
            var provider = new RecordingAnalyticsProvider();
            var trigger = new ManualAnalyticsFlushTrigger();
            using var service = CreateService(
                provider,
                batchSize: 8,
                flushTrigger: trigger);
            await service.InitializeAsync();
            service.Track("background_pending");

            trigger.Raise();
            await provider.WaitForSentCountAsync(1);

            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task FailedFlushRetainsEventsAndSuccessfulRetryRecovers()
        {
            var provider = new RecordingAnalyticsProvider
            {
                SendFailuresRemaining = 1
            };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("retry_me");

            await AssertThrowsAsync<InvalidOperationException>(
                () => service.FlushAsync());

            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            Assert.That(
                service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));

            await service.FlushAsync();

            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.SentEventCount, Is.EqualTo(1));
            Assert.That(
                service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task FailedAutomaticFlushWaitsForANewRetryTrigger()
        {
            var provider = new RecordingAnalyticsProvider
            {
                SendFailuresRemaining = 1
            };
            using var service = CreateService(provider, batchSize: 1);
            await service.InitializeAsync();

            var degraded = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            void HandleChanged(AnalyticsServiceSnapshot snapshot)
            {
                if (snapshot.State == AnalyticsServiceState.Degraded)
                {
                    degraded.TrySetResult(true);
                }
            }

            service.Changed += HandleChanged;
            try
            {
                service.Track("automatic_retry_guard");
                Task completed = await Task.WhenAny(
                    degraded.Task,
                    Task.Delay(TimeSpan.FromSeconds(5)));

                Assert.That(
                    completed,
                    Is.SameAs(degraded.Task),
                    "Automatic flush did not report its provider failure.");
                await Task.Delay(50);

                Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
                Assert.That(provider.SentEvents, Is.Empty);
                Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            }
            finally
            {
                service.Changed -= HandleChanged;
            }

            await service.FlushAsync();
            Assert.That(provider.SendAttemptCount, Is.EqualTo(2));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task SnapshotReportsFlushInProgress()
        {
            var provider = new RecordingAnalyticsProvider
            {
                BlockSends = true
            };
            using var service = CreateService(provider, batchSize: 1);
            await service.InitializeAsync();

            service.Track("blocking_send");
            await provider.WaitForSendStartedAsync();

            Assert.That(service.Current.IsFlushing, Is.True);

            provider.ReleaseSends();
            await provider.WaitForSentCountAsync(1);
            await service.FlushAsync();

            Assert.That(service.Current.IsFlushing, Is.False);
        }

        [Test]
        public async Task PreInitializationUserPropertyKeepsLatestValue()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);

            service.SetUserProperty(
                "player_level",
                AnalyticsValue.FromInteger(3));
            service.SetUserProperty(
                "player_level",
                AnalyticsValue.FromInteger(8));

            Assert.That(
                service.Current.PendingUserPropertyCount,
                Is.EqualTo(1));

            await service.InitializeAsync();
            await provider.WaitForUserPropertyCountAsync(1);

            AnalyticsUserProperty applied =
                provider.AppliedUserProperties[0];
            Assert.That(applied.Name, Is.EqualTo("player_level"));
            Assert.That(applied.Value.TryGetInteger(out long value), Is.True);
            Assert.That(value, Is.EqualTo(8));
            Assert.That(
                service.Current.PendingUserPropertyCount,
                Is.Zero);
        }

        [Test]
        public async Task UserPropertySourceSynchronizesInitialAndChangedValues()
        {
            var provider = new RecordingAnalyticsProvider();
            var source = new ManualAnalyticsUserPropertySource(
                AnalyticsUserProperty.Set(
                    "is_vip",
                    AnalyticsValue.FromBoolean(false)));
            using var service = CreateService(
                provider,
                userPropertySource: source);

            await service.InitializeAsync();
            await provider.WaitForUserPropertyCountAsync(1);

            source.Raise(
                AnalyticsUserProperty.Set(
                    "is_vip",
                    AnalyticsValue.FromBoolean(true)));
            await provider.WaitForUserPropertyCountAsync(2);

            Assert.That(
                provider.AppliedUserProperties[1].Value.TryGetBoolean(
                    out bool isVip),
                Is.True);
            Assert.That(isVip, Is.True);
        }

        [Test]
        public async Task UserPropertyInitializationFailureRetainsDirtyValue()
        {
            var provider = new RecordingAnalyticsProvider
            {
                UserPropertyFailuresRemaining = 1
            };
            using var service = CreateService(provider);
            service.SetUserProperty(
                "player_level",
                AnalyticsValue.FromInteger(5));

            await AssertThrowsAsync<InvalidOperationException>(
                () => service.InitializeAsync());
            Assert.That(
                service.Current.PendingUserPropertyCount,
                Is.EqualTo(1));

            await service.InitializeAsync();
            await provider.WaitForUserPropertyCountAsync(1);

            Assert.That(
                service.Current.PendingUserPropertyCount,
                Is.Zero);
            Assert.That(
                service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task TypedEventSourceQueuesImmutableRequest()
        {
            var provider = new RecordingAnalyticsProvider();
            var source = new ManualAnalyticsEventSource();
            using var service = CreateService(provider, eventSource: source);

            source.Raise(new LevelCompletedEvent(4, 12.5, 900));

            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            await service.InitializeAsync();
            await provider.WaitForSentCountAsync(1);

            AnalyticsEvent sent = provider.SentEvents[0];
            Assert.That(sent.Name, Is.EqualTo("level_complete"));
            Assert.That(
                sent.Properties["level"].TryGetInteger(out long level),
                Is.True);
            Assert.That(level, Is.EqualTo(4));
        }

        [Test]
        public void InvalidTypedEventDoesNotEscapeSourceDispatch()
        {
            var provider = new RecordingAnalyticsProvider();
            var source = new ManualAnalyticsEventSource();
            using var service = new AnalyticsService(
                provider,
                new AnalyticsOptions(maximumStringLength: 4),
                eventSource: source);

            Assert.DoesNotThrow(
                () => source.Raise(new LevelCompletedEvent(1, 1d, 1)));
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Is.Not.Empty);
        }

        [Test]
        public void TrackPublishesAcceptedEventToObserver()
        {
            var provider = new RecordingAnalyticsProvider();
            var observer = new RecordingAnalyticsEventObserver();
            using var service = CreateService(
                provider,
                eventObserver: observer);

            AnalyticsTrackResult result = service.Track(
                "store_opened",
                new Dictionary<string, AnalyticsValue>
                {
                    ["level"] = AnalyticsValue.FromInteger(7)
                });

            Assert.That(observer.Event, Is.Not.Null);
            Assert.That(observer.Event.Name, Is.EqualTo("store_opened"));
            Assert.That(
                observer.Event.Properties["level"].TryGetInteger(
                    out long level),
                Is.True);
            Assert.That(level, Is.EqualTo(7));
            Assert.That(observer.Result.Status, Is.EqualTo(result.Status));
            Assert.That(
                observer.Result.PendingEventCount,
                Is.EqualTo(result.PendingEventCount));
        }

        [Test]
        public void ObserverFailureDoesNotAlterTracking()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(
                provider,
                eventObserver: new ThrowingAnalyticsEventObserver());
            AnalyticsTrackResult result = default;

            Assert.DoesNotThrow(
                () => result = service.Track("safe_delivery"));
            Assert.That(result.Status, Is.EqualTo(
                AnalyticsTrackStatus.Accepted));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
        }

        private static AnalyticsService CreateService(
            RecordingAnalyticsProvider provider,
            int queueCapacity = 16,
            int batchSize = 4,
            IAnalyticsFlushTrigger flushTrigger = null,
            IAnalyticsUserPropertySource userPropertySource = null,
            IAnalyticsEventSource eventSource = null,
            IAnalyticsEventObserver eventObserver = null)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(
                    collectionEnabled: true,
                    queueCapacity: queueCapacity,
                    batchSize: batchSize),
                flushTrigger,
                userPropertySource,
                eventSource,
                eventObserver);
        }

        private static async Task AssertThrowsAsync<TException>(
            Func<Task> action)
            where TException : Exception
        {
            Exception observed = null;

            try
            {
                await action();
            }
            catch (Exception exception)
            {
                observed = exception;
            }

            Assert.That(observed, Is.TypeOf<TException>());
        }

        private sealed class LevelCompletedEvent : AnalyticsEventRequest
        {
            public LevelCompletedEvent(
                int level,
                double durationSeconds,
                int score)
                : base(
                    "level_complete",
                    new AnalyticsParameter("level", level),
                    new AnalyticsParameter(
                        "duration_seconds",
                        durationSeconds),
                    new AnalyticsParameter("score", score))
            {
            }
        }
    }

    internal sealed class RecordingAnalyticsEventObserver :
        IAnalyticsEventObserver
    {
        public AnalyticsEvent Event { get; private set; }
        public AnalyticsTrackResult Result { get; private set; }

        public void Observe(
            AnalyticsEvent analyticsEvent,
            AnalyticsTrackResult result)
        {
            Event = analyticsEvent;
            Result = result;
        }
    }

    internal sealed class ThrowingAnalyticsEventObserver :
        IAnalyticsEventObserver
    {
        public void Observe(
            AnalyticsEvent analyticsEvent,
            AnalyticsTrackResult result)
        {
            throw new InvalidOperationException("Observer failed.");
        }
    }

    internal sealed class ManualAnalyticsEventSource : IAnalyticsEventSource
    {
        public event Action<AnalyticsEventRequest> Requested;

        public void Raise(AnalyticsEventRequest request)
        {
            Requested?.Invoke(request);
        }
    }

    internal sealed class ManualAnalyticsUserPropertySource :
        IAnalyticsUserPropertySource
    {
        public IReadOnlyList<AnalyticsUserProperty> Current { get; }

        public event Action<AnalyticsUserProperty> Changed;
        public event Action<Exception> Failed;

        public ManualAnalyticsUserPropertySource(
            params AnalyticsUserProperty[] current)
        {
            Current = current;
        }

        public void Raise(AnalyticsUserProperty property)
        {
            Changed?.Invoke(property);
        }

        public void RaiseFailure(Exception exception)
        {
            Failed?.Invoke(exception);
        }
    }

    internal sealed class ManualAnalyticsFlushTrigger :
        IAnalyticsFlushTrigger
    {
        public event Action FlushRequested;

        public void Raise()
        {
            FlushRequested?.Invoke();
        }
    }

    internal sealed class RecordingAnalyticsProvider : IAnalyticsProvider
    {
        private readonly object _sync = new object();
        private readonly SemaphoreSlim _sentSignal = new SemaphoreSlim(0);
        private readonly SemaphoreSlim _userPropertySignal =
            new SemaphoreSlim(0);
        private readonly TaskCompletionSource<bool> _sendStarted =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseSends =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        private int _activeSends;
        private int _sendAttemptCount;
        private bool _disposed;

        public int InitializeFailuresRemaining { get; set; }
        public int SendFailuresRemaining { get; set; }
        public int UserPropertyFailuresRemaining { get; set; }
        public bool BlockSends { get; set; }
        public int MaximumConcurrentSends { get; private set; }
        public int SendAttemptCount => Volatile.Read(ref _sendAttemptCount);

        public List<bool> CollectionStates { get; } = new List<bool>();
        public List<AnalyticsEvent> SentEvents { get; } =
            new List<AnalyticsEvent>();
        public List<AnalyticsUserProperty> AppliedUserProperties { get; } =
            new List<AnalyticsUserProperty>();

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent == null)
            {
                throw new ArgumentNullException(nameof(analyticsEvent));
            }
        }

        public void ValidateUserProperty(AnalyticsUserProperty property)
        {
            if (string.IsNullOrWhiteSpace(property.Name))
            {
                throw new ArgumentException(
                    "User Property name is required.",
                    nameof(property));
            }
        }

        public Task InitializeAsync(
            bool collectionEnabled,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (InitializeFailuresRemaining > 0)
            {
                InitializeFailuresRemaining--;
                throw new InvalidOperationException("Initialization failed.");
            }

            CollectionStates.Add(collectionEnabled);
            return Task.CompletedTask;
        }

        public Task SetCollectionEnabledAsync(
            bool enabled,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            CollectionStates.Add(enabled);
            return Task.CompletedTask;
        }

        public async Task SendBatchAsync(
            IReadOnlyList<AnalyticsEvent> events,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            Interlocked.Increment(ref _sendAttemptCount);
            int active = Interlocked.Increment(ref _activeSends);
            MaximumConcurrentSends = Math.Max(MaximumConcurrentSends, active);
            _sendStarted.TrySetResult(true);

            try
            {
                if (BlockSends)
                {
                    await _releaseSends.Task;
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (SendFailuresRemaining > 0)
                {
                    SendFailuresRemaining--;
                    throw new InvalidOperationException("Send failed.");
                }

                lock (_sync)
                {
                    for (int index = 0; index < events.Count; index++)
                    {
                        SentEvents.Add(events[index]);
                    }
                }

                for (int index = 0; index < events.Count; index++)
                {
                    _sentSignal.Release();
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeSends);
            }
        }

        public Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (UserPropertyFailuresRemaining > 0)
            {
                UserPropertyFailuresRemaining--;
                throw new InvalidOperationException(
                    "User Property synchronization failed.");
            }

            lock (_sync)
            {
                for (int index = 0; index < properties.Count; index++)
                {
                    AppliedUserProperties.Add(properties[index]);
                    _userPropertySignal.Release();
                }
            }

            return Task.CompletedTask;
        }

        public Task FlushAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public async Task WaitForSentCountAsync(int count)
        {
            while (true)
            {
                lock (_sync)
                {
                    if (SentEvents.Count >= count)
                    {
                        return;
                    }
                }

                bool signaled = await _sentSignal.WaitAsync(
                    TimeSpan.FromSeconds(5));

                if (!signaled)
                {
                    Assert.Fail($"Timed out waiting for {count} sent events.");
                }
            }
        }

        public async Task WaitForUserPropertyCountAsync(int count)
        {
            while (true)
            {
                lock (_sync)
                {
                    if (AppliedUserProperties.Count >= count)
                    {
                        return;
                    }
                }

                bool signaled = await _userPropertySignal.WaitAsync(
                    TimeSpan.FromSeconds(5));
                if (!signaled)
                {
                    Assert.Fail(
                        $"Timed out waiting for {count} User Properties.");
                }
            }
        }

        public async Task WaitForSendStartedAsync()
        {
            Task completed = await Task.WhenAny(
                _sendStarted.Task,
                Task.Delay(TimeSpan.FromSeconds(5)));

            if (!ReferenceEquals(completed, _sendStarted.Task))
            {
                Assert.Fail("Timed out waiting for analytics send to start.");
            }
        }

        public void ReleaseSends()
        {
            _releaseSends.TrySetResult(true);
        }

        public void Dispose()
        {
            _disposed = true;
            _sentSignal.Dispose();
            _userPropertySignal.Dispose();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(RecordingAnalyticsProvider));
            }
        }
    }
}
