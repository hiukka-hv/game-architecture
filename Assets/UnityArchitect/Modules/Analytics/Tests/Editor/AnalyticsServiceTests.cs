using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed partial class AnalyticsServiceTests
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
        public async Task StartupQueueLargerThanBatch_SendsMultipleBatches()
        {
            await AssertStartupBatchDeliveryAsync(8, 2, 4, 2, 2);
        }

        [Test]
        public async Task StartupQueueWithRemainder_SendsPartialFinalBatch()
        {
            await AssertStartupBatchDeliveryAsync(8, 2, 5, 2, 2, 1);
        }

        [Test]
        public async Task SingleEventBatches_PreserveFifoWithoutDuplicates()
        {
            await AssertStartupBatchDeliveryAsync(8, 1, 4, 1, 1, 1, 1);
        }

        [Test]
        public async Task FullStartupQueue_FlushesAllAcceptedEvents()
        {
            await AssertStartupBatchDeliveryAsync(6, 2, 6, 2, 2, 2);
        }

        [Test]
        public async Task LaterBatchFailure_RetainsUnsentEventsForRetry()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true, FailOnSendAttempt = 2 };
            using var service = CreateService(provider, queueCapacity: 8, batchSize: 2);
            for (int index = 0; index < 5; index++)
            {
                Assert.That(service.Track($"event_{index}").Accepted, Is.True);
            }

            await service.InitializeAsync();
            Task flush = service.FlushAsync();
            try
            {
                await provider.WaitForSendStartedAsync();
            }
            finally
            {
                provider.ReleaseSends();
            }

            await AssertThrowsAsync<InvalidOperationException>(() => flush);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(3));
            Assert.That(service.Current.SentEventCount, Is.EqualTo(2));
            Assert.That(service.Current.DroppedEventCount, Is.Zero);
            CollectionAssert.AreEqual(new[] { "event_0", "event_1" }, provider.SentEvents.ConvertAll(item => item.Name));

            await service.FlushAsync();

            CollectionAssert.AreEqual(new[] { 2, 2, 1 }, provider.SuccessfulBatchSizes);
            CollectionAssert.AreEqual(
                new[] { "event_0", "event_1", "event_2", "event_3", "event_4" },
                provider.SentEvents.ConvertAll(item => item.Name));
            Assert.That(provider.SendAttemptCount, Is.EqualTo(4));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.SentEventCount, Is.EqualTo(5));
            Assert.That(service.Current.DroppedEventCount, Is.Zero);
        }

        private static async Task AssertStartupBatchDeliveryAsync(
            int capacity,
            int batchSize,
            int eventCount,
            params int[] expectedBatchSizes)
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, queueCapacity: capacity, batchSize: batchSize);
            var expectedNames = new List<string>(eventCount);
            for (int index = 0; index < eventCount; index++)
            {
                string name = $"event_{index}";
                expectedNames.Add(name);
                Assert.That(service.Track(name).Accepted, Is.True);
            }

            await service.InitializeAsync();
            await service.FlushAsync();

            CollectionAssert.AreEqual(expectedBatchSizes, provider.SuccessfulBatchSizes);
            CollectionAssert.AreEqual(expectedNames, provider.SentEvents.ConvertAll(item => item.Name));
            Assert.That(provider.SendAttemptCount, Is.EqualTo(expectedBatchSizes.Length));
            Assert.That(provider.MaximumConcurrentSends, Is.EqualTo(1));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.SentEventCount, Is.EqualTo(eventCount));
            Assert.That(service.Current.DroppedEventCount, Is.Zero);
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

            await AssertThrowsAsync<InvalidOperationException>(() => service.InitializeAsync());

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
            using var service = CreateService(provider, queueCapacity: 2, batchSize: 2);

            Assert.That(service.Track("first").Accepted, Is.True);
            Assert.That(service.Track("second").Accepted, Is.True);
            AnalyticsTrackResult third = service.Track("third");

            Assert.That(third.Status, Is.EqualTo(AnalyticsTrackStatus.DroppedQueueFull));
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
            Assert.That(service.Track("disabled").Status, Is.EqualTo( AnalyticsTrackStatus.DroppedCollectionDisabled));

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
            Assert.That(sent.Properties["content_version"].ToString(), Is.EqualTo("two"));
            Assert.That(sent.Properties["build_variant"].ToString(), Is.EqualTo("production"));
        }

        [Test]
        public async Task LifecycleRequestFlushesSmallBatch()
        {
            var provider = new RecordingAnalyticsProvider();
            var trigger = new ManualAnalyticsFlushTrigger();
            using var service = CreateService(provider, batchSize: 8, flushTrigger: trigger);
            await service.InitializeAsync();
            service.Track("background_pending");

            trigger.Raise();
            await provider.WaitForSentCountAsync(1);

            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task LifecycleRequestDeliversBeforeReturning()
        {
            var provider = new RecordingAnalyticsProvider();
            var trigger = new ManualAnalyticsFlushTrigger();
            using var service = CreateService(provider, batchSize: 8, flushTrigger: trigger);
            await service.InitializeAsync();
            service.Track("going_background");

            trigger.Raise();

            Assert.That(provider.SentEvents, Has.Count.EqualTo(1),
                "A suspended app runs no later frame, so the request must reach the provider inline.");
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

            await AssertThrowsAsync<InvalidOperationException>(() => service.FlushAsync());

            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));

            await service.FlushAsync();

            Assert.That(service.Current.PendingEventCount, Is.Zero);
            Assert.That(service.Current.SentEventCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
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

            var degraded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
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
                Task completed = await Task.WhenAny(degraded.Task, Task.Delay(TimeSpan.FromSeconds(5)));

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

    }
}
