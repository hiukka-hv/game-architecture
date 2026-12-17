using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed partial class AnalyticsServiceTests
    {
        [Test]
        public async Task EventsNotSent_AreDroppedBeforeValidationAndOthersStillSend()
        {
            using var provider = new RecordingAnalyticsProvider();
            using var service = new AnalyticsService(provider,
                new AnalyticsOptions(batchSize: 1, eventsNotSent: new[] { "ad_request", "tutorial_step" }));
            await service.InitializeAsync();

            AnalyticsTrackResult dropped = service.Track("ad_request");
            AnalyticsTrackResult sent = service.Track("level_start");
            await provider.WaitForSentCountAsync(1);
            await service.FlushAsync();

            Assert.That(dropped.Status, Is.EqualTo(AnalyticsTrackStatus.DroppedNotSent));
            Assert.That(sent.Status, Is.EqualTo(AnalyticsTrackStatus.Accepted));
            Assert.That(provider.SentEvents.ConvertAll(e => e.Name), Is.EqualTo(new[] { "level_start" }));
            Assert.That(service.Current.DroppedEventCount, Is.Zero, "A listed event is not a lost event.");
        }

        [Test]
        public void EventsNotSent_RejectAnEmptyName()
        {
            Assert.Throws<ArgumentException>(() => new AnalyticsOptions(eventsNotSent: new[] { " " }));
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
            Assert.That(sent.Properties["level"].TryGetInteger(out long level), Is.True);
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

            Assert.DoesNotThrow(() => source.Raise(new LevelCompletedEvent(1, 1d, 1)));
            Assert.That(service.Current.DroppedEventCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Is.Not.Empty);
        }

        [Test]
        public void TrackPublishesAcceptedEventToObserver()
        {
            var provider = new RecordingAnalyticsProvider();
            var observer = new RecordingAnalyticsEventObserver();
            using var service = CreateService(provider, eventObserver: observer);

            AnalyticsTrackResult result = service.Track(
                "store_opened",
                new Dictionary<string, AnalyticsValue>
                {
                    ["level"] = AnalyticsValue.FromInteger(7)
                });

            Assert.That(observer.Event, Is.Not.Null);
            Assert.That(observer.Event.Name, Is.EqualTo("store_opened"));
            Assert.That(observer.Event.Properties["level"].TryGetInteger( out long level), Is.True);
            Assert.That(level, Is.EqualTo(7));
            Assert.That(observer.Result.Status, Is.EqualTo(result.Status));
            Assert.That(observer.Result.PendingEventCount, Is.EqualTo(result.PendingEventCount));
        }

        [Test]
        public void ObserverFailureDoesNotAlterTracking()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider, eventObserver: new ThrowingAnalyticsEventObserver());
            AnalyticsTrackResult result = default;

            Assert.DoesNotThrow(() => result = service.Track("safe_delivery"));
            Assert.That(result.Status, Is.EqualTo(AnalyticsTrackStatus.Accepted));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
        }

        [Test]
        public void UserPropertyObserverSeesEachChangeOnce()
        {
            var provider = new RecordingAnalyticsProvider();
            var observer = new RecordingAnalyticsUserPropertyObserver();
            using var service = CreateService(provider, userPropertyObserver: observer);

            service.SetUserProperty("current_level_n", AnalyticsValue.FromInteger(13));
            service.SetUserProperty("current_level_n", AnalyticsValue.FromInteger(13));
            service.SetUserProperties(new[]
            {
                AnalyticsUserProperty.Set("current_level_n", AnalyticsValue.FromInteger(13)),
                AnalyticsUserProperty.Set("balance_coin", AnalyticsValue.FromInteger(320))
            });
            service.ClearUserProperty("balance_coin");

            Assert.That(observer.Properties, Is.EqualTo(new[]
            {
                AnalyticsUserProperty.Set("current_level_n", AnalyticsValue.FromInteger(13)),
                AnalyticsUserProperty.Set("balance_coin", AnalyticsValue.FromInteger(320)),
                AnalyticsUserProperty.Clear("balance_coin")
            }));
        }
    }
}
