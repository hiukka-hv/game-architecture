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

            Assert.ThrowsAsync<InvalidOperationException>(
                async () => await service.InitializeAsync());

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

            Assert.ThrowsAsync<InvalidOperationException>(
                async () => await service.FlushAsync());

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

        private static AnalyticsService CreateService(
            RecordingAnalyticsProvider provider,
            int queueCapacity = 16,
            int batchSize = 4,
            IAnalyticsFlushTrigger flushTrigger = null)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(
                    collectionEnabled: true,
                    queueCapacity: queueCapacity,
                    batchSize: batchSize),
                flushTrigger);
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
        private readonly TaskCompletionSource<bool> _sendStarted =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseSends =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        private int _activeSends;
        private bool _disposed;

        public int InitializeFailuresRemaining { get; set; }
        public int SendFailuresRemaining { get; set; }
        public bool BlockSends { get; set; }
        public int MaximumConcurrentSends { get; private set; }

        public List<bool> CollectionStates { get; } = new List<bool>();
        public List<AnalyticsEvent> SentEvents { get; } =
            new List<AnalyticsEvent>();

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent == null)
            {
                throw new ArgumentNullException(nameof(analyticsEvent));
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
