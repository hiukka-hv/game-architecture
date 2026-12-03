using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed partial class AnalyticsServiceLifecycleTests
    {
        [Test]
        public async Task InitializeAsync_WhenCalledConcurrently_InitializesOnce()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Task first = service.InitializeAsync();
            Task second = service.InitializeAsync();

            await Task.WhenAll(first, second);

            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_WhenCallerCancels_OwnedWorkContinues()
        {
            var provider = new LifecycleAnalyticsProvider
            {
                BlockInitialization = true
            };
            using var service = CreateService(provider);
            using var callerCancellation = new CancellationTokenSource();

            Task first = service.InitializeAsync(callerCancellation.Token);
            await provider.WaitForInitializationStartedAsync();
            callerCancellation.Cancel();

            OperationCanceledException cancellation = null;
            try
            {
                await first;
            }
            catch (OperationCanceledException exception)
            {
                cancellation = exception;
            }

            Assert.That(cancellation, Is.Not.Null);

            provider.ReleaseInitialization();
            await service.InitializeAsync();

            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.IsInitialized, Is.True);
        }

        [Test]
        public async Task InitializeAsync_WithBlockedProvider_ConcurrentCallersWaitForOneOperation()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockInitialization = true };
            using var service = CreateService(provider);
            Task first = service.InitializeAsync();
            Task second = null;

            try
            {
                await provider.WaitForInitializationStartedAsync();
                second = service.InitializeAsync();
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(provider.InitializeCount, Is.EqualTo(1));
            }
            finally
            {
                provider.ReleaseInitialization();
                await first;
            }

            await second;
            Assert.That(provider.InitializeCount, Is.EqualTo(1));
        }

        [Test]
        public async Task InitializeAsync_FromInitializingCallback_JoinsPublishedOperation()
        {
            await AssertReentrantInitializationAsync(AnalyticsServiceState.Initializing);
        }

        [Test]
        public async Task InitializeAsync_FromReadyCallback_WaitsForOwnedCompletion()
        {
            await AssertReentrantInitializationAsync(AnalyticsServiceState.Ready);
        }

        private static async Task AssertReentrantInitializationAsync(AnalyticsServiceState observedState)
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            Task joined = null;
            bool completedInCallback = true;
            service.Changed += snapshot =>
            {
                if (snapshot.State == observedState && joined == null)
                {
                    joined = service.InitializeAsync();
                    completedInCallback = joined.IsCompleted;
                }
            };

            await service.InitializeAsync();

            Assert.That(joined, Is.Not.Null);
            Assert.That(completedInCallback, Is.False);
            await joined;
            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_DisposeFromReadyObserver_CancelsCompletion()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            service.Changed += snapshot =>
            {
                if (snapshot.State == AnalyticsServiceState.Ready)
                {
                    service.Dispose();
                }
            };

            Task initialization = service.InitializeAsync();

            Assert.That(await CaptureFailureAsync(initialization), Is.InstanceOf<OperationCanceledException>());
            Assert.That(initialization.IsCanceled, Is.True);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public async Task InitializeAsync_DisposedBeforeWorkerResumes_PreservesDisposedState()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var context = new DeferredInitializationContext();
            SynchronizationContext previousContext = SynchronizationContext.Current;
            Task initialization;

            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                initialization = service.InitializeAsync();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }

            service.Dispose();
            context.Resume();

            Exception failure = await CaptureFailureAsync(initialization);
            Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
            Assert.That(initialization.IsCanceled, Is.True);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.That(provider.InitializeCount, Is.Zero);
        }

        [Test]
        public async Task InitializeAsync_CancelledObserver_DoesNotCancelOtherObserver()
        {
            using var provider = new LifecycleAnalyticsProvider { BlockInitialization = true };
            using var service = CreateService(provider);
            using var callerCancellation = new CancellationTokenSource();
            Task cancelled = service.InitializeAsync(callerCancellation.Token);
            Task remaining = null;

            try
            {
                await provider.WaitForInitializationStartedAsync();
                remaining = service.InitializeAsync();
                callerCancellation.Cancel();

                Exception failure = await CaptureFailureAsync(cancelled);
                Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
                Assert.That(((OperationCanceledException)failure).CancellationToken, Is.EqualTo(callerCancellation.Token));
                Assert.That(remaining.IsCompleted, Is.False);
            }
            finally
            {
                provider.ReleaseInitialization();
                if (remaining != null)
                {
                    await remaining;
                }
            }

            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_SharedProviderFailure_PreservesExceptionIdentity()
        {
            var expected = new InvalidOperationException("Initialization failed.");
            using var provider = new LifecycleAnalyticsProvider { BlockInitialization = true, InitializationFailure = expected };
            using var service = CreateService(provider);
            Task first = service.InitializeAsync();
            Task second = null;

            try
            {
                await provider.WaitForInitializationStartedAsync();
                second = service.InitializeAsync();
            }
            finally
            {
                provider.ReleaseInitialization();
            }

            Assert.That(await CaptureFailureAsync(first), Is.SameAs(expected));
            Assert.That(await CaptureFailureAsync(second), Is.SameAs(expected));
            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Failed));
        }

        [Test]
        public async Task InitializeAsync_AfterSharedFailure_CanStartNewOperation()
        {
            var expected = new InvalidOperationException("Initialization failed.");
            using var provider = new LifecycleAnalyticsProvider { BlockInitialization = true, InitializationFailure = expected };
            using var service = CreateService(provider);
            Task first = service.InitializeAsync();
            Task second = null;

            try
            {
                await provider.WaitForInitializationStartedAsync();
                second = service.InitializeAsync();
            }
            finally
            {
                provider.ReleaseInitialization();
            }

            Assert.That(await CaptureFailureAsync(first), Is.SameAs(expected));
            Assert.That(await CaptureFailureAsync(second), Is.SameAs(expected));
            provider.BlockInitialization = false;
            provider.InitializationFailure = null;

            await service.InitializeAsync();

            Assert.That(provider.InitializeCount, Is.EqualTo(2));
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Ready));
        }

        private static async Task<Exception> CaptureFailureAsync(Task operation)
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

        private sealed class DeferredInitializationContext : SynchronizationContext
        {
            private SendOrPostCallback _callback;
            private object _state;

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

    }
}
