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
    }
}
