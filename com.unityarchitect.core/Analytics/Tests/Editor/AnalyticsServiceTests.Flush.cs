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
    }
}
