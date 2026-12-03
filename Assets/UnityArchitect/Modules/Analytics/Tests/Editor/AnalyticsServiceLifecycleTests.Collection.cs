using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed partial class AnalyticsServiceLifecycleTests
    {
        [Test]
        public async Task SetCollectionEnabledAsync_WhenProviderFails_RetryConverges()
        {
            var provider = new LifecycleAnalyticsProvider
            {
                CollectionChangeFailuresRemaining = 1
            };
            using var service = CreateService(provider);
            await service.InitializeAsync();

            InvalidOperationException failure = null;
            try
            {
                await service.SetCollectionEnabledAsync(false);
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);

            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.Not.Empty);

            await service.SetCollectionEnabledAsync(false);

            Assert.That(provider.CollectionStates,
                Is.EqualTo(new[] { true, false, false }));
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(service.Current.CollectionEnabled, Is.False);
        }

        [Test]
        public async Task Collection_DisableDuringInitialization_ConvergesBeforeCompletion()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockInitialization = true };
            using var service = CreateService(provider);
            Task initialization = service.InitializeAsync();
            Task disable = null;

            try
            {
                await provider.WaitForInitializationStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                Assert.That(service.Current.CollectionEnabled, Is.False);
                Assert.That(disable.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseInitialization();
            }

            await Task.WhenAll(initialization, disable);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true, false }));
            Assert.That(provider.ActualCollectionEnabled, Is.False);
            Assert.That(service.Current.CollectionEnabled, Is.False);
        }

        [Test]
        public async Task Collection_EnableDuringInitialization_WaitsForConfirmation()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockInitialization = true };
            using var service = CreateService(provider, collectionEnabled: false);
            Task initialization = service.InitializeAsync();
            Task enable = null;

            try
            {
                await provider.WaitForInitializationStartedAsync();
                enable = service.SetCollectionEnabledAsync(true);
                Assert.That(service.Current.CollectionEnabled, Is.False);
                Assert.That(enable.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseInitialization();
            }

            await Task.WhenAll(initialization, enable);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { false, true }));
            Assert.That(service.Current.CollectionEnabled, Is.True);
        }

        [Test]
        public async Task Collection_DesiredChangesWhileGateOccupied_SkipsStaleTarget()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockFlush = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            Task flush = service.FlushAsync();
            Task disable = null;
            Task enable = null;

            try
            {
                await provider.WaitForFlushStartedAsync();
                disable = service.SetCollectionEnabledAsync(false);
                enable = service.SetCollectionEnabledAsync(true);
                Assert.That(service.Current.CollectionEnabled, Is.False);
            }
            finally
            {
                provider.ReleaseFlush();
            }

            await Task.WhenAll(flush, disable, enable);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true }));
            Assert.That(service.Current.CollectionEnabled, Is.True);
        }

        [Test]
        public async Task Collection_ConcurrentCallers_JoinOneProviderChange()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockCollectionChange = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            Task first = service.SetCollectionEnabledAsync(false);
            Task second = null;

            try
            {
                await provider.WaitForCollectionChangeStartedAsync();
                second = service.SetCollectionEnabledAsync(false);
                Assert.That(second.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseCollectionChange();
            }

            await Task.WhenAll(first, second);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public async Task Collection_RapidChanges_ConvergeToLatestRequest()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockCollectionChange = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();
            Task first = service.SetCollectionEnabledAsync(false);
            Task enable = null;
            Task disable = null;
            Task latest = null;

            try
            {
                await provider.WaitForCollectionChangeStartedAsync();
                enable = service.SetCollectionEnabledAsync(true);
                disable = service.SetCollectionEnabledAsync(false);
                latest = service.SetCollectionEnabledAsync(true);
                Assert.That(service.Current.CollectionEnabled, Is.False);
            }
            finally
            {
                provider.ReleaseCollectionChange();
            }

            await Task.WhenAll(first, enable, disable, latest);
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true, false, true }));
            Assert.That(provider.ActualCollectionEnabled, Is.True);
            Assert.That(service.Current.CollectionEnabled, Is.True);
        }

        [Test]
        public async Task Collection_EnableSucceedsButPropertiesFail_RetryDoesNotEnableTwice()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider, collectionEnabled: false);
            await service.InitializeAsync();
            service.SetUserProperty("level", AnalyticsValue.FromInteger(5));
            provider.UserPropertyFailuresRemaining = 1;

            Exception failure = await CaptureFailureAsync(service.SetCollectionEnabledAsync(true));

            Assert.That(failure, Is.TypeOf<InvalidOperationException>());
            Assert.That(provider.ActualCollectionEnabled, Is.True);
            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(service.Current.PendingUserPropertyCount, Is.EqualTo(1));

            await service.SetCollectionEnabledAsync(true);

            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { false, true }));
            Assert.That(service.Current.CollectionEnabled, Is.True);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task Collection_ChangeFailsAfterSideEffect_RetryReconcilesUnknownState()
        {
            using var provider = new LifecycleAnalyticsProvider { CollectionChangeFailuresRemaining = 1, FailAfterCollectionChange = true };
            using var service = CreateService(provider);
            await service.InitializeAsync();

            Exception failure = await CaptureFailureAsync(service.SetCollectionEnabledAsync(false));

            Assert.That(failure, Is.TypeOf<InvalidOperationException>());
            Assert.That(provider.ActualCollectionEnabled, Is.False);
            Assert.That(service.Current.CollectionEnabled, Is.False);

            await service.SetCollectionEnabledAsync(true);

            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true, false, true }));
            Assert.That(provider.ActualCollectionEnabled, Is.True);
            Assert.That(service.Current.CollectionEnabled, Is.True);
        }

        [Test]
        public async Task Collection_CancelledCaller_DoesNotCancelSharedChange()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockCollectionChange = true };
            using var service = CreateService(provider);
            using var cancellation = new CancellationTokenSource();
            await service.InitializeAsync();
            Task first = service.SetCollectionEnabledAsync(false, cancellation.Token);
            Task remaining = service.SetCollectionEnabledAsync(false);

            try
            {
                await provider.WaitForCollectionChangeStartedAsync();
                cancellation.Cancel();
                Exception failure = await CaptureFailureAsync(first);
                Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
                Assert.That(((OperationCanceledException)failure).CancellationToken, Is.EqualTo(cancellation.Token));
                Assert.That(remaining.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseCollectionChange();
                await remaining;
            }

            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true, false }));
            Assert.That(service.Current.CollectionEnabled, Is.False);
        }

        [Test]
        public async Task Collection_DisposedBeforeWorkerResumes_DoesNotChangeProvider()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var context = new DeferredInitializationContext();
            SynchronizationContext previous = SynchronizationContext.Current;
            Task change;

            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                change = service.SetCollectionEnabledAsync(false);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            service.Dispose();
            context.Resume();

            Assert.That(await CaptureFailureAsync(change), Is.InstanceOf<OperationCanceledException>());
            Assert.That(provider.CollectionStates, Is.EqualTo(new[] { true }));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public async Task Health_DisabledCollectionWithoutFailure_IsReady()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider, collectionEnabled: false);
            await service.InitializeAsync();
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(service.Current.LastError, Is.Empty);
        }

        [Test]
        public async Task Health_CollectionRetry_PreservesOutstandingSourceFailure()
        {
            using var provider = new LifecycleAnalyticsProvider { CollectionChangeFailuresRemaining = 1 };
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(provider, userPropertySource: source);
            await service.InitializeAsync();
            source.RaiseFailure(new InvalidOperationException("Source failed."));

            Assert.That(await CaptureFailureAsync(service.SetCollectionEnabledAsync(false)), Is.TypeOf<InvalidOperationException>());
            Assert.That(service.Current.LastError, Is.EqualTo("Collection state change failed."));

            await service.SetCollectionEnabledAsync(false);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.EqualTo("Source failed."));
        }

        [Test]
        public async Task Health_ValidSourceUpdate_RecoversOnlySourceError()
        {
            using var provider = new LifecycleAnalyticsProvider();
            var property = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            var source = new ManualAnalyticsUserPropertySource(property);
            using var service = CreateService(provider, userPropertySource: source);
            await service.InitializeAsync();
            source.RaiseFailure(new InvalidOperationException("Source failed."));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Degraded));

            source.Raise(property);

            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(service.Current.LastError, Is.Empty);
        }
    }
}
