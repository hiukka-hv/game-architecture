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
        public async Task PreInitializationUserPropertyKeepsLatestValue()
        {
            var provider = new RecordingAnalyticsProvider();
            using var service = CreateService(provider);

            service.SetUserProperty("player_level", AnalyticsValue.FromInteger(3));
            service.SetUserProperty("player_level", AnalyticsValue.FromInteger(8));

            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));

            await service.InitializeAsync();
            await provider.WaitForUserPropertyCountAsync(1);

            AnalyticsUserProperty applied =
                provider.AppliedUserProperties[0];
            Assert.That(applied.Name, Is.EqualTo("player_level"));
            Assert.That(applied.Value.TryGetInteger(out long value), Is.True);
            Assert.That(value, Is.EqualTo(8));
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task UserPropertySourceSynchronizesInitialAndChangedValues()
        {
            var provider = new RecordingAnalyticsProvider();
            var source = new ManualAnalyticsUserPropertySource(
                AnalyticsUserProperty.Set(
                    "is_vip",
                    AnalyticsValue.FromBoolean(false)));
            using var service = CreateService(provider, userPropertySource: source);

            await service.InitializeAsync();
            await provider.WaitForUserPropertyCountAsync(1);

            source.Raise(AnalyticsUserProperty.Set( "is_vip", AnalyticsValue.FromBoolean(true)));
            await provider.WaitForUserPropertyCountAsync(2);

            Assert.That(provider.AppliedUserProperties[1].Value.TryGetBoolean( out bool isVip), Is.True);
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
            service.SetUserProperty("player_level", AnalyticsValue.FromInteger(5));

            await AssertThrowsAsync<InvalidOperationException>(() => service.InitializeAsync());
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));

            await service.InitializeAsync();
            await provider.WaitForUserPropertyCountAsync(1);

            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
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
    }
}
