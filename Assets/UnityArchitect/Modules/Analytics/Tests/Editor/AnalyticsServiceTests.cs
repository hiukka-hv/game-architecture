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

        private static async Task AssertStartupBatchDeliveryAsync(int capacity, int batchSize, int eventCount, params int[] expectedBatchSizes)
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
        public async Task FlushAsync_ConcurrentExplicitCallers_JoinOneSend()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("explicit");
            Task first = service.FlushAsync();
            Task second = null;

            try
            {
                await provider.WaitForSendStartedAsync();
                second = service.FlushAsync();
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
            }
            finally
            {
                provider.ReleaseSends();
                await first;
            }

            await second;
            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
            Assert.That(service.Current.IsFlushing, Is.False);
        }

        [Test]
        public async Task FlushAsync_DuringAutomaticFlush_JoinsWithoutDuplicateDelivery()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true };
            using var service = CreateService(provider, batchSize: 1);
            await service.InitializeAsync();
            service.Track("automatic");
            Task joined = service.FlushAsync();

            try
            {
                await provider.WaitForSendStartedAsync();
                Assert.That(joined.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseSends();
                await joined;
            }

            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
            Assert.That(provider.SentEvents.Count, Is.EqualTo(1));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task FlushAsync_FromFlushingCallback_JoinsPublishedOperation()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("reentrant");
            Task joined = null;
            bool completedInCallback = true;

            service.Changed += snapshot =>
            {
                if (snapshot.IsFlushing && joined == null)
                {
                    joined = service.FlushAsync();
                    completedInCallback = joined.IsCompleted;
                }
            };

            await service.FlushAsync();

            Assert.That(joined, Is.Not.Null);
            Assert.That(completedInCallback, Is.False);
            await joined;
            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
            Assert.That(service.Current.IsFlushing, Is.False);
        }

        [Test]
        public async Task FlushAsync_CancelledCaller_DoesNotCancelSharedSend()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true };
            using var service = CreateService(provider, batchSize: 8);
            using var callerCancellation = new CancellationTokenSource();
            await service.InitializeAsync();
            service.Track("shared");
            Task cancelled = service.FlushAsync(callerCancellation.Token);
            Task remaining = service.FlushAsync();

            try
            {
                await provider.WaitForSendStartedAsync();
                callerCancellation.Cancel();
                Exception failure = await CaptureFlushFailureAsync(cancelled);
                Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
                Assert.That(((OperationCanceledException)failure).CancellationToken, Is.EqualTo(callerCancellation.Token));
                Assert.That(remaining.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseSends();
                await remaining;
            }

            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task FlushAsync_DisposedFromStartCallback_DoesNotCallProvider()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("dispose_before_flush");

            service.Changed += snapshot =>
            {
                if (snapshot.IsFlushing && snapshot.State != AnalyticsServiceState.Disposed)
                {
                    service.Dispose();
                }
            };

            Exception failure = await CaptureFlushFailureAsync(service.FlushAsync());

            Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
            Assert.That(provider.SendAttemptCount, Is.Zero);
            Assert.That(provider.FlushCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.That(service.Current.IsFlushing, Is.False);
        }

        [Test]
        public async Task FlushAsync_SharedFailure_ReleasesOwnershipForExplicitRetry()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true, SendFailuresRemaining = 1 };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("shared_failure");
            Task first = service.FlushAsync();
            Task second = service.FlushAsync();

            try
            {
                await provider.WaitForSendStartedAsync();
            }
            finally
            {
                provider.ReleaseSends();
            }

            Exception failure = await CaptureFlushFailureAsync(first);
            Assert.That(failure, Is.TypeOf<InvalidOperationException>());
            Assert.That(await CaptureFlushFailureAsync(second), Is.SameAs(failure));
            Assert.That(service.Current.IsFlushing, Is.False);
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));

            await service.FlushAsync();

            Assert.That(provider.SendAttemptCount, Is.EqualTo(2));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task FlushAsync_ThresholdReachedDuringProviderFlush_RequestsFollowUp()
        {
            using var provider = new RecordingAnalyticsProvider { BlockProviderFlush = true };
            using var service = CreateService(provider, batchSize: 2);
            await service.InitializeAsync();
            service.Track("first");
            Task first = service.FlushAsync();

            try
            {
                await provider.WaitForProviderFlushStartedAsync();
                service.Track("second");
                service.Track("third");
                Assert.That(service.Current.PendingEventCount, Is.EqualTo(2));
            }
            finally
            {
                provider.ReleaseProviderFlush();
                await first;
            }

            await provider.WaitForSentCountAsync(3);
            await service.FlushAsync();

            CollectionAssert.AreEqual(new[] { "first", "second", "third" }, provider.SentEvents.ConvertAll(item => item.Name));
            CollectionAssert.AreEqual(new[] { 1, 2 }, provider.SuccessfulBatchSizes);
            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        private static async Task<Exception> CaptureFlushFailureAsync(Task operation)
        {
            try
            {
                await operation;
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        [Test]
        public async Task FlushEpoch_DisableWhileWaitingForProviderGate_DoesNotSend()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
            await provider.WaitForUserPropertyApplyStartedAsync();
            service.Track("pending");
            Task flush = service.FlushAsync();
            Task disable = service.SetCollectionEnabledAsync(false);

            try
            {
                Assert.That(service.Current.CollectionEnabled, Is.False);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await Task.WhenAll(flush, disable);
            Assert.That(provider.SendAttemptCount, Is.Zero);
            Assert.That(provider.FlushCount, Is.Zero);
        }

        [Test]
        public async Task FlushEpoch_DisableDuringBatch_CancelsCapturedToken()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("pending");
            Task flush = service.FlushAsync();
            Task disable = null;

            try
            {
                await provider.WaitForSendStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                Assert.That(provider.LastSendToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                provider.ReleaseSends();
            }

            await Task.WhenAll(flush, disable);
            Assert.That(provider.SentEvents, Is.Empty);
            Assert.That(service.Current.SentEventCount, Is.Zero);
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
        }

        [Test]
        public async Task FlushEpoch_DisableDuringProviderFlush_CancelsCapturedToken()
        {
            using var provider = new RecordingAnalyticsProvider { BlockProviderFlush = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            Task flush = service.FlushAsync();
            Task disable = null;

            try
            {
                await provider.WaitForProviderFlushStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                Assert.That(provider.LastFlushToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                provider.ReleaseProviderFlush();
            }

            await Task.WhenAll(flush, disable);
            Assert.That(provider.FlushCount, Is.EqualTo(1));
            Assert.That(service.Current.CollectionEnabled, Is.False);
        }

        [Test]
        public async Task FlushEpoch_DeferredOldWorker_CannotSendNewEpochEvents()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("old");
            var context = new DeferredOperationContext();
            Task oldFlush = null;
            context.Defer(() => oldFlush = service.FlushAsync());

            try
            {
                await service.SetCollectionEnabledAsync(false);
                await service.SetCollectionEnabledAsync(true);
                service.Track("new");
            }
            finally
            {
                context.Resume();
            }

            await oldFlush;
            Assert.That(provider.SendAttemptCount, Is.Zero);
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));

            await service.FlushAsync();

            CollectionAssert.AreEqual(new[] { "new" }, provider.SentEvents.ConvertAll(item => item.Name));
        }

        [Test]
        public async Task FlushEpoch_ProviderIgnoresRevocation_DoesNotAcknowledgeOldBatch()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true, IgnoreSendCancellation = true };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("old");
            Task oldFlush = service.FlushAsync();
            Task disable = null;
            Task enable = null;

            try
            {
                await provider.WaitForSendStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                enable = service.SetCollectionEnabledAsync(true);
            }
            finally
            {
                provider.ReleaseSends();
            }

            await Task.WhenAll(oldFlush, disable, enable);
            Assert.That(provider.SentEvents.Count, Is.EqualTo(1));
            Assert.That(service.Current.SentEventCount, Is.Zero);
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));

            service.Track("new");
            await service.FlushAsync();

            Assert.That(service.Current.SentEventCount, Is.EqualTo(1));
            Assert.That(provider.FlushCount, Is.EqualTo(1));
        }

        [Test]
        public async Task FlushEpoch_UnexpectedProviderCancellation_ReportsFailureAndRetainsBatch()
        {
            using var provider = new RecordingAnalyticsProvider { CancelSendUnexpectedly = true };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("pending");

            Exception failure = await CaptureFlushFailureAsync(service.FlushAsync());

            Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));

            provider.CancelSendUnexpectedly = false;
            await service.FlushAsync();

            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task FlushEpoch_DisposeDuringSend_CancelsOwnedOperation()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("pending");
            Task flush = service.FlushAsync();

            try
            {
                await provider.WaitForSendStartedAsync();
                service.Dispose();
                Assert.That(provider.LastSendToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                provider.ReleaseSends();
            }

            Assert.That(await CaptureFlushFailureAsync(flush), Is.InstanceOf<OperationCanceledException>());
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.That(provider.SentEvents, Is.Empty);
        }

        [Test]
        public async Task FlushEpoch_NewThresholdFlush_IsNotClearedByOldWorker()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true };
            using var service = CreateService(provider, batchSize: 1);
            await service.InitializeAsync();
            var context = new DeferredOperationContext();
            context.Defer(() => service.Track("old"));
            Task oldFlush = service.FlushAsync();
            Task newFlush = null;

            try
            {
                await service.SetCollectionEnabledAsync(false);
                await service.SetCollectionEnabledAsync(true);
                service.Track("new");
                newFlush = service.FlushAsync();
                await provider.WaitForSendStartedAsync();
                Assert.That(newFlush.IsCompleted, Is.False);
                context.Resume();
                await oldFlush;
                Assert.That(service.Current.IsFlushing, Is.True);
                Assert.That(newFlush.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseSends();
                if (newFlush != null)
                {
                    await newFlush;
                }
            }

            CollectionAssert.AreEqual(new[] { "new" }, provider.SentEvents.ConvertAll(item => item.Name));
            Assert.That(provider.SendAttemptCount, Is.EqualTo(1));
            Assert.That(service.Current.IsFlushing, Is.False);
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
        public async Task UserPropertySync_ConcurrentRequests_SerializeProviderCalls()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                service.SetUserProperty("score", AnalyticsValue.FromInteger(2));
                service.SetUserProperty("coins", AnalyticsValue.FromInteger(3));
                Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);
            await service.FlushAsync();
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
            Assert.That(provider.MaximumConcurrentUserPropertyApplies, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(3));
        }

        [Test]
        public async Task UserPropertySync_UpdateDuringApply_RetainsLatestValue()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(10));

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                service.SetUserProperty("level", AnalyticsValue.FromInteger(20));
                Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);
            await service.FlushAsync();
            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(2));
            Assert.That(provider.AppliedUserProperties[0].Value, Is.EqualTo(AnalyticsValue.FromInteger(10)));
            Assert.That(provider.AppliedUserProperties[1].Value, Is.EqualTo(AnalyticsValue.FromInteger(20)));
        }

        [Test]
        public async Task UserPropertySync_MultipleChanges_CoalescesUnsentValues()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(10));

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                service.SetUserProperty("level", AnalyticsValue.FromInteger(11));
                service.SetUserProperty("level", AnalyticsValue.FromInteger(12));
                service.SetUserProperty("level", AnalyticsValue.FromInteger(13));
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);
            await service.FlushAsync();
            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(2));
            Assert.That(provider.AppliedUserProperties[1].Value, Is.EqualTo(AnalyticsValue.FromInteger(13)));
        }

        [Test]
        public async Task UserPropertySync_BackgroundFailure_RetainsDirtyProperty()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));

            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);

            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties, Is.Empty);
        }

        [Test]
        public async Task PropertyMutation_SameDirtyValue_RequestsRetry()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            AnalyticsValue value = AnalyticsValue.FromInteger(5);
            service.SetUserProperty("level", value);
            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);

            service.SetUserProperty("level", value);
            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);

            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task PropertyMutation_BulkDirtyValue_RequestsRetry()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var batch = new[] { AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(5)) };
            service.SetUserProperties(batch);
            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);

            service.SetUserProperties(batch);
            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);

            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
        }

        [Test]
        public async Task PropertyMutation_RetryFromFailureCallback_IsNotLost()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            AnalyticsValue value = AnalyticsValue.FromInteger(5);
            bool retried = false;

            service.Changed += snapshot =>
            {
                if (snapshot.State == AnalyticsServiceState.Degraded && !retried)
                {
                    retried = true;
                    service.SetUserProperty("level", value);
                }
            };

            service.SetUserProperty("level", value);
            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);

            Assert.That(retried, Is.True);
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
        }

        [Test]
        public async Task PropertyMutation_SameCleanValue_DoesNotScheduleWorker()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            AnalyticsValue value = AnalyticsValue.FromInteger(5);
            service.SetUserProperty("level", value);
            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);
            await service.FlushAsync();

            var context = new DeferredOperationContext();
            context.Defer(() => service.SetUserProperty("level", value));
            Assert.That(context.HasPending, Is.False);
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
        }

        [Test]
        public async Task PropertyMutation_DisabledCollection_DoesNotScheduleWorker()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, collectionEnabled: false);
            await service.InitializeAsync();

            var context = new DeferredOperationContext();
            context.Defer(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(5)));
            Assert.That(context.HasPending, Is.False);
            Assert.That(provider.UserPropertyAttemptCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));

            await service.SetCollectionEnabledAsync(true);
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
        }

        [Test]
        public async Task PropertyMutation_FailedWorkerWithoutNewRequest_DoesNotRetry()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 2 };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var context = new DeferredOperationContext();
            context.Defer(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(5)));
            context.Resume();

            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
            await AssertThrowsAsync<InvalidOperationException>(() => service.FlushAsync());

            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
        }

        [Test]
        public async Task InitializeAsync_DirtyProperties_WaitsForSynchronization()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            Task initialization;

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                initialization = service.InitializeAsync();
                Assert.That(initialization.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await initialization;
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
        }

        [Test]
        public async Task UserPropertySync_ExplicitFlushAfterFailure_RetriesDirtyProperty()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);

            await service.FlushAsync();

            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(provider.AppliedUserProperties[0].Value, Is.EqualTo(AnalyticsValue.FromInteger(5)));
        }

        [Test]
        public async Task UserPropertySync_DisposedBeforeWorkerResumes_DoesNotCallProvider()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var context = new DeferredOperationContext();
            context.Defer(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(5)));

            service.Dispose();
            context.Resume();

            Assert.That(provider.UserPropertyAttemptCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public async Task UserPropertySync_AlreadyAppliedByFlush_DoesNotOverwriteSourceFailure()
        {
            using var provider = new RecordingAnalyticsProvider();
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(provider, userPropertySource: source);
            await service.InitializeAsync();
            var context = new DeferredOperationContext();
            context.Defer(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(5)));

            try
            {
                await service.FlushAsync();
                Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
                source.RaiseFailure(new InvalidOperationException("Source failed."));
            }
            finally
            {
                context.Resume();
            }

            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.EqualTo("Source failed."));
        }

        private static async Task WaitForSnapshotAsync(AnalyticsService service, Func<AnalyticsServiceSnapshot, bool> predicate)
        {
            var reached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            void HandleChanged(AnalyticsServiceSnapshot snapshot)
            {
                if (predicate(snapshot))
                {
                    reached.TrySetResult(true);
                }
            }

            service.Changed += HandleChanged;
            try
            {
                HandleChanged(service.Current);
                Task completed = await Task.WhenAny(reached.Task, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(completed, Is.SameAs(reached.Task), "Timed out waiting for analytics state.");
            }
            finally
            {
                service.Changed -= HandleChanged;
            }
        }

        private sealed class DeferredOperationContext : SynchronizationContext
        {
            private SendOrPostCallback _callback;
            private object _state;

            public bool HasPending => _callback != null;

            public void Defer(Action action)
            {
                SynchronizationContext previous = Current;
                try
                {
                    SetSynchronizationContext(this);
                    action();
                }
                finally
                {
                    SetSynchronizationContext(previous);
                }
            }

            public override void Post(SendOrPostCallback callback, object state)
            {
                if (_callback != null)
                {
                    throw new InvalidOperationException("Only one deferred continuation is expected.");
                }

                _callback = callback;
                _state = state;
            }

            public void Resume()
            {
                Assert.That(_callback, Is.Not.Null);
                SendOrPostCallback callback = _callback;
                object state = _state;
                _callback = null;
                _state = null;
                callback(state);
            }
        }

        [Test]
        public async Task UserPropertyEpoch_DisableDuringApply_CancelsToken()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            Task disable = null;

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                Assert.That(provider.LastUserPropertyToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await disable;
            Assert.That(provider.AppliedUserProperties, Is.Empty);
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
        }

        [Test]
        public async Task UserPropertyEpoch_DisableWhileGateOccupied_SkipsProviderApply()
        {
            using var provider = new RecordingAnalyticsProvider { BlockProviderFlush = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            Task flush = service.FlushAsync();
            Task disable = null;

            try
            {
                await provider.WaitForProviderFlushStartedAsync();
                service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
                disable = service.SetCollectionEnabledAsync(false);
            }
            finally
            {
                provider.ReleaseProviderFlush();
            }

            await Task.WhenAll(flush, disable);
            Assert.That(provider.UserPropertyAttemptCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
        }

        [Test]
        public async Task UserPropertyEpoch_ProviderIgnoresRevocation_RetainsDirtyValue()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true, IgnoreUserPropertyCancellation = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            Task disable = null;

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await disable;
            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
        }

        [Test]
        public async Task UserPropertyEpoch_Reenable_ReappliesPropertiesWithNewToken()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);
            await service.FlushAsync();
            CancellationToken oldToken = provider.LastUserPropertyToken;

            await service.SetCollectionEnabledAsync(false);
            await service.SetCollectionEnabledAsync(true);

            Assert.That(oldToken.IsCancellationRequested, Is.True);
            Assert.That(provider.LastUserPropertyToken, Is.Not.EqualTo(oldToken));
            Assert.That(provider.LastUserPropertyToken.IsCancellationRequested, Is.False);
            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(2));
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task UserPropertyEpoch_OldWorkerCannotClearNewOwnership()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var oldContext = new DeferredOperationContext();
            oldContext.Defer(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(1)));
            await service.SetCollectionEnabledAsync(false);
            await service.SetCollectionEnabledAsync(true);

            provider.BlockUserProperties = true;
            service.SetUserProperty("level", AnalyticsValue.FromInteger(2));
            var probe = new DeferredOperationContext();

            try
            {
                await provider.WaitForUserPropertyAttemptCountAsync(2);
                oldContext.Resume();
                probe.Defer(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(3)));
                Assert.That(probe.HasPending, Is.False);
            }
            finally
            {
                provider.ReleaseUserProperties();
                if (probe.HasPending)
                {
                    probe.Resume();
                }
            }

            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);
            await service.FlushAsync();
            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(3));
            Assert.That(provider.AppliedUserProperties[2].Value, Is.EqualTo(AnalyticsValue.FromInteger(3)));
        }

        [Test]
        public async Task UserPropertyEpoch_DisableDuringPreparingEpoch_CancelsApply()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider, collectionEnabled: false);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            Task enable = service.SetCollectionEnabledAsync(true);
            Task disable = null;

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                Assert.That(service.Current.CollectionEnabled, Is.False);
                disable = service.SetCollectionEnabledAsync(false);
                Assert.That(provider.LastUserPropertyToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await Task.WhenAll(enable, disable);
            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { false, true, false }));
            Assert.That(provider.AppliedUserProperties, Is.Empty);
        }

        [Test]
        public async Task UserPropertyEpoch_RapidEnableDisableEnable_UsesFreshPreparingToken()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true, IgnoreUserPropertyCancellation = true };
            using var service = CreateService(provider, collectionEnabled: false);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            Task first = service.SetCollectionEnabledAsync(true);
            Task disable = null;
            Task latest = null;
            CancellationToken oldToken = default;

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                oldToken = provider.LastUserPropertyToken;
                disable = service.SetCollectionEnabledAsync(false);
                latest = service.SetCollectionEnabledAsync(true);
                Assert.That(oldToken.IsCancellationRequested, Is.True);
                Assert.That(service.Current.CollectionEnabled, Is.False);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await Task.WhenAll(first, disable, latest);
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(2));
            Assert.That(provider.LastUserPropertyToken, Is.Not.EqualTo(oldToken));
            Assert.That(service.Current.CollectionEnabled, Is.True);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task UserPropertyEpoch_UnexpectedProviderCancellation_ReportsDegraded()
        {
            using var provider = new RecordingAnalyticsProvider { CancelUserPropertyUnexpectedly = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));

            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);

            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
            Assert.That(provider.UserPropertyAttemptCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Is.Not.Empty);
        }

        [Test]
        public async Task UserPropertyEpoch_EnableApplyFailure_RetryKeepsPreparingEpoch()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            using var service = CreateService(provider, collectionEnabled: false);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));

            Exception failure = await CaptureFlushFailureAsync(service.SetCollectionEnabledAsync(true));
            CancellationToken preparingToken = provider.LastUserPropertyToken;
            Assert.That(failure, Is.TypeOf<InvalidOperationException>());
            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));

            await service.SetCollectionEnabledAsync(true);
            Assert.That(provider.LastUserPropertyToken, Is.EqualTo(preparingToken));
            Assert.That(service.Current.CollectionEnabled, Is.True);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { false, true }));
        }

        [Test]
        public async Task UserPropertyEpoch_DisposeDuringApply_CancelsOwnedWork()
        {
            using var provider = new RecordingAnalyticsProvider { BlockUserProperties = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));

            try
            {
                await provider.WaitForUserPropertyApplyStartedAsync();
                service.Dispose();
                Assert.That(provider.LastUserPropertyToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                provider.ReleaseUserProperties();
            }

            await provider.WaitForUserPropertyApplyFinishedAsync();
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties, Is.Empty);
        }

        [Test]
        public async Task Health_DeliveryFailureSurvivesSuccessfulPropertySync()
        {
            using var provider = new RecordingAnalyticsProvider { SendFailuresRemaining = 1 };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("pending");
            await AssertThrowsAsync<InvalidOperationException>(() => service.FlushAsync());

            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
            await WaitForSnapshotAsync(service, snapshot => snapshot.PendingUserPropertyCount == 0);

            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.EqualTo("Send failed."));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Health_PropertyFailureSurvivesInvalidEventDiagnostic()
        {
            using var provider = new RecordingAnalyticsProvider { UserPropertyFailuresRemaining = 1 };
            var source = new ManualAnalyticsEventSource();
            using var service = CreateService(provider, eventSource: source);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
            await WaitForSnapshotAsync(service, snapshot => snapshot.State == AnalyticsServiceState.Degraded);

            source.Raise(null);

            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));

            source.Raise(new LevelCompletedEvent(1, 1d, 1));
            Assert.That(service.Current.LastError, Is.EqualTo("User Property synchronization failed."));
        }

        [Test]
        public async Task Health_DeliveryRetryDoesNotClearSourceFailure()
        {
            using var provider = new RecordingAnalyticsProvider { SendFailuresRemaining = 1 };
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(provider, batchSize: 8, userPropertySource: source);
            await service.InitializeAsync();
            source.RaiseFailure(new InvalidOperationException("Source failed."));
            service.Track("pending");
            await AssertThrowsAsync<InvalidOperationException>(() => service.FlushAsync());
            Assert.That(service.Current.LastError, Is.EqualTo("Send failed."));

            await service.FlushAsync();

            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.EqualTo("Source failed."));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
        }

        [Test]
        public async Task Health_MultipleFailures_RecoverIndependently()
        {
            using var provider = new RecordingAnalyticsProvider { SendFailuresRemaining = 1 };
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(provider, batchSize: 8, userPropertySource: source);
            await service.InitializeAsync();
            service.Track("pending");
            await AssertThrowsAsync<InvalidOperationException>(() => service.FlushAsync());
            provider.UserPropertyFailuresRemaining = 1;
            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
            await WaitForSnapshotAsync(service, snapshot => snapshot.LastError == "User Property synchronization failed.");

            source.RaiseFailure(new InvalidOperationException("Source failed."));
            await service.FlushAsync();
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.EqualTo("Source failed."));

            source.Raise(AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1)));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(service.Current.LastError, Is.Empty);
        }

        [Test]
        public async Task Health_SourceFailureDuringFlush_IsNotClearedByDeliverySuccess()
        {
            using var provider = new RecordingAnalyticsProvider { BlockProviderFlush = true };
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(provider, userPropertySource: source);
            await service.InitializeAsync();
            Task flush = service.FlushAsync();

            try
            {
                await provider.WaitForProviderFlushStartedAsync();
                source.RaiseFailure(new InvalidOperationException("Source failed."));
            }
            finally
            {
                provider.ReleaseProviderFlush();
            }

            await flush;
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.EqualTo("Source failed."));
        }

        [Test]
        public async Task Health_RevokedFlushFailure_DoesNotAffectNewEpoch()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true, IgnoreSendCancellation = true, SendFailuresRemaining = 1 };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("old");
            Task flush = service.FlushAsync();
            Task disable = null;
            Task enable = null;

            try
            {
                await provider.WaitForSendStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                enable = service.SetCollectionEnabledAsync(true);
            }
            finally
            {
                provider.ReleaseSends();
            }

            Assert.That(await CaptureFlushFailureAsync(flush), Is.TypeOf<InvalidOperationException>());
            await Task.WhenAll(disable, enable);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(service.Current.LastError, Is.Empty);
        }

        [Test]
        public async Task Health_DisposeDuringFailedSend_PreservesTerminalState()
        {
            using var provider = new RecordingAnalyticsProvider { BlockSends = true, IgnoreSendCancellation = true, SendFailuresRemaining = 1 };
            using var service = CreateService(provider, batchSize: 8);
            await service.InitializeAsync();
            service.Track("pending");
            Task flush = service.FlushAsync();

            try
            {
                await provider.WaitForSendStartedAsync();
                service.Dispose();
            }
            finally
            {
                provider.ReleaseSends();
            }

            Assert.That(await CaptureFlushFailureAsync(flush), Is.InstanceOf<OperationCanceledException>());
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.That(service.Current.LastError, Is.Empty);
        }

        [Test]
        public async Task Track_ValidationCrossesCollectionEpoch_RejectsOldEvent()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);
            provider.OnEventValidation = _ =>
            {
                service.SetCollectionEnabledAsync(false).GetAwaiter().GetResult();
                service.SetCollectionEnabledAsync(true).GetAwaiter().GetResult();
            };

            AnalyticsTrackResult result = service.Track("old_event");
            provider.OnEventValidation = null;

            Assert.That(result.Status, Is.EqualTo(AnalyticsTrackStatus.DroppedCollectionDisabled));
            Assert.That(service.Current.PendingEventCount, Is.Zero);
            service.Track("new_event");
            await service.InitializeAsync();
            await service.FlushAsync();
            Assert.That(provider.SentEvents.Count, Is.EqualTo(1));
            Assert.That(provider.SentEvents[0].Name, Is.EqualTo("new_event"));
        }

        [Test]
        public void TypedEventSource_ReentrantInvalidRequest_PreservesNewDiagnostic()
        {
            using var provider = new RecordingAnalyticsProvider();
            var source = new ManualAnalyticsEventSource();
            using var service = CreateService(provider, eventSource: source);
            bool raised = false;
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1 && !raised)
                {
                    raised = true;
                    source.Raise(null);
                }
            };

            source.Raise(new LevelCompletedEvent(1, 1d, 1));

            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Is.Not.Empty);
        }

        [Test]
        public async Task Track_ValidationCompletionOrder_DefinesDeliveryOrder()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);
            provider.OnEventValidation = analyticsEvent =>
            {
                if (analyticsEvent.Name == "first")
                {
                    service.Track("second");
                }
            };

            service.Track("first");
            provider.OnEventValidation = null;
            await service.InitializeAsync();
            await service.FlushAsync();

            Assert.That(provider.SentEvents.Count, Is.EqualTo(2));
            Assert.That(provider.SentEvents[0].Name, Is.EqualTo("second"));
            Assert.That(provider.SentEvents[1].Name, Is.EqualTo("first"));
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
            IAnalyticsEventObserver eventObserver = null,
            bool collectionEnabled = true)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(
                    collectionEnabled: collectionEnabled,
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
        private readonly TaskCompletionSource<bool> _providerFlushStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseProviderFlush = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _userPropertyApplyStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseUserProperties = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _userPropertyAttemptSignal = new SemaphoreSlim(0);
        private readonly TaskCompletionSource<bool> _userPropertyApplyFinished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _userPropertyAttemptCount;
        private int _activeUserPropertyApplies;
        private int _flushCount;
        private int _activeSends;
        private int _sendAttemptCount;
        private bool _disposed;

        public Action<AnalyticsEvent> OnEventValidation { get; set; }
        public int InitializeFailuresRemaining { get; set; }
        public int SendFailuresRemaining { get; set; }
        public int FailOnSendAttempt { get; set; }
        public int UserPropertyFailuresRemaining { get; set; }
        public bool BlockUserProperties { get; set; }
        public bool IgnoreUserPropertyCancellation { get; set; }
        public bool CancelUserPropertyUnexpectedly { get; set; }
        public CancellationToken LastUserPropertyToken { get; private set; }
        public int UserPropertyAttemptCount => Volatile.Read(ref _userPropertyAttemptCount);
        public int MaximumConcurrentUserPropertyApplies { get; private set; }
        public bool BlockSends { get; set; }
        public bool IgnoreSendCancellation { get; set; }
        public bool CancelSendUnexpectedly { get; set; }
        public CancellationToken LastSendToken { get; private set; }
        public CancellationToken LastFlushToken { get; private set; }
        public bool BlockProviderFlush { get; set; }
        public int FlushCount => Volatile.Read(ref _flushCount);
        public int MaximumConcurrentSends { get; private set; }
        public int SendAttemptCount => Volatile.Read(ref _sendAttemptCount);

        public List<bool> CollectionStates { get; } = new List<bool>();
        public List<int> SuccessfulBatchSizes { get; } = new List<int>();
        public List<AnalyticsEvent> SentEvents { get; } =
            new List<AnalyticsEvent>();
        public List<AnalyticsUserProperty> AppliedUserProperties { get; } =
            new List<AnalyticsUserProperty>();

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
            OnEventValidation?.Invoke(analyticsEvent);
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
            int attempt = Interlocked.Increment(ref _sendAttemptCount);
            int active = Interlocked.Increment(ref _activeSends);
            MaximumConcurrentSends = Math.Max(MaximumConcurrentSends, active);
            LastSendToken = cancellationToken;
            _sendStarted.TrySetResult(true);

            try
            {
                if (BlockSends)
                {
                    await _releaseSends.Task;
                }

                if (!IgnoreSendCancellation)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (CancelSendUnexpectedly)
                {
                    throw new OperationCanceledException("Provider cancelled independently.");
                }

                if (attempt == FailOnSendAttempt)
                {
                    throw new InvalidOperationException("Send failed.");
                }

                if (SendFailuresRemaining > 0)
                {
                    SendFailuresRemaining--;
                    throw new InvalidOperationException("Send failed.");
                }

                lock (_sync)
                {
                    SuccessfulBatchSizes.Add(events.Count);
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

        public async Task ApplyUserPropertiesAsync(IReadOnlyList<AnalyticsUserProperty> properties, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            LastUserPropertyToken = cancellationToken;
            int active = Interlocked.Increment(ref _activeUserPropertyApplies);
            MaximumConcurrentUserPropertyApplies = Math.Max(MaximumConcurrentUserPropertyApplies, active);
            Interlocked.Increment(ref _userPropertyAttemptCount);
            _userPropertyAttemptSignal.Release();
            _userPropertyApplyStarted.TrySetResult(true);

            try
            {
                if (BlockUserProperties)
                {
                    await _releaseUserProperties.Task;
                }

                if (!IgnoreUserPropertyCancellation)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (CancelUserPropertyUnexpectedly)
                {
                    throw new OperationCanceledException("Provider cancelled property synchronization independently.");
                }

                if (UserPropertyFailuresRemaining > 0)
                {
                    UserPropertyFailuresRemaining--;
                    throw new InvalidOperationException("User Property synchronization failed.");
                }

                lock (_sync)
                {
                    for (int index = 0; index < properties.Count; index++)
                    {
                        AppliedUserProperties.Add(properties[index]);
                        _userPropertySignal.Release();
                    }
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeUserPropertyApplies);
                _userPropertyApplyFinished.TrySetResult(true);
            }
        }

        public async Task WaitForUserPropertyAttemptCountAsync(int count)
        {
            while (UserPropertyAttemptCount < count)
            {
                bool signaled = await _userPropertyAttemptSignal.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.That(signaled, Is.True, "Timed out waiting for property apply attempt.");
            }
        }

        public async Task WaitForUserPropertyApplyFinishedAsync()
        {
            Task completed = await Task.WhenAny(_userPropertyApplyFinished.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(_userPropertyApplyFinished.Task), "Timed out waiting for property apply completion.");
        }

        public async Task WaitForUserPropertyApplyStartedAsync()
        {
            Task completed = await Task.WhenAny(_userPropertyApplyStarted.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(_userPropertyApplyStarted.Task), "Timed out waiting for user property synchronization.");
        }

        public void ReleaseUserProperties()
        {
            _releaseUserProperties.TrySetResult(true);
        }

        public async Task FlushAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _flushCount);
            LastFlushToken = cancellationToken;
            _providerFlushStarted.TrySetResult(true);

            if (BlockProviderFlush)
            {
                await _releaseProviderFlush.Task;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        public async Task WaitForProviderFlushStartedAsync()
        {
            Task completed = await Task.WhenAny(_providerFlushStarted.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(_providerFlushStarted.Task), "Timed out waiting for provider flush.");
        }

        public void ReleaseProviderFlush()
        {
            _releaseProviderFlush.TrySetResult(true);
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
            _userPropertyAttemptSignal.Dispose();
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
