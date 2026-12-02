using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class AnalyticsServiceLifecycleTests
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

        [Test]
        public void UserProperty_DefaultStruct_RejectsBeforeProviderValidation()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Assert.Throws<ArgumentException>(() => service.SetUserProperties(new[] { default(AnalyticsUserProperty) }));

            Assert.That(provider.UserPropertyValidationCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public void UserProperty_NameExceedsLimit_RejectsSetAndClearBeforeProvider()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions(maximumStringLength: 4));

            Assert.Throws<ArgumentException>(() => service.SetUserProperty("level", AnalyticsValue.FromInteger(1)));
            Assert.Throws<ArgumentException>(() => service.ClearUserProperty("level"));

            Assert.That(provider.UserPropertyValidationCount, Is.Zero);
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task UserProperty_NormalizedNameAtLimit_IsAccepted()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions(maximumStringLength: 4));
            service.SetUserProperty(" name ", AnalyticsValue.FromInteger(1));

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].Name, Is.EqualTo("name"));
        }

        [Test]
        public async Task UserProperty_ClearAtLimit_PreservesClearContract()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = new AnalyticsService(provider, new AnalyticsOptions(maximumStringLength: 4));
            service.ClearUserProperty("name");

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].HasValue, Is.False);
            Assert.That(provider.AppliedUserProperties[0].Name, Is.EqualTo("name"));
        }

        [Test]
        public void PropertyMutation_DuplicateNormalizedNames_RejectsEntireBatch()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var batch = new[]
            {
                AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1)),
                AnalyticsUserProperty.Set(" level ", AnalyticsValue.FromInteger(2))
            };

            Assert.Throws<ArgumentException>(() => service.SetUserProperties(batch));
            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
        }

        [Test]
        public async Task PropertyMutation_InputChangedDuringValidation_CommitsCapturedValues()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var original = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            var batch = new[] { original };
            provider.OnUserPropertyValidation = _ => batch[0] = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(2));

            service.SetUserProperties(batch);
            await service.InitializeAsync();

            CollectionAssert.AreEqual(new[] { original }, provider.AppliedUserProperties);
        }

        [Test]
        public async Task PropertyMutation_InvalidBulkEntry_DoesNotPartiallyCommit()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var original = AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(1));
            service.SetUserProperties(new[] { original });

            Assert.Throws<ArgumentException>(() => service.SetUserProperties(new[]
            {
                AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(2)),
                default(AnalyticsUserProperty)
            }));
            await service.InitializeAsync();

            CollectionAssert.AreEqual(new[] { original }, provider.AppliedUserProperties);
        }

        [Test]
        public async Task PropertyMutation_SingleAndBulkUpdates_UseLatestValueAndClearMarker()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
            service.SetUserProperties(new[] { AnalyticsUserProperty.Set("level", AnalyticsValue.FromInteger(2)) });
            service.ClearUserProperty("level");
            await service.InitializeAsync();

            CollectionAssert.AreEqual(new[] { AnalyticsUserProperty.Clear("level") }, provider.AppliedUserProperties);
        }

        [Test]
        public async Task SetUserProperties_WhenDuplicate_RejectsWholeBatch()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Assert.Throws<ArgumentException>(
                () => service.SetUserProperties(
                    new[]
                    {
                        AnalyticsUserProperty.Set(
                            "player_level",
                            AnalyticsValue.FromInteger(1)),
                        AnalyticsUserProperty.Set(
                            "player_level",
                            AnalyticsValue.FromInteger(2))
                    }));

            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            await service.InitializeAsync();
            Assert.That(provider.AppliedUserProperties, Is.Empty);
        }

        [Test]
        public async Task ClearUserProperty_WhenLatestBeforeInitialization_AppliesClear()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            service.SetUserProperty(
                "player_level",
                AnalyticsValue.FromInteger(8));
            service.ClearUserProperty("player_level");

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].Name,
                Is.EqualTo("player_level"));
            Assert.That(provider.AppliedUserProperties[0].HasValue, Is.False);
        }

        [Test]
        public async Task UserPropertySource_WhenFailureRaised_RecordsDegradedState()
        {
            var provider = new LifecycleAnalyticsProvider();
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(
                provider,
                userPropertySource: source);
            await service.InitializeAsync();

            source.RaiseFailure(
                new InvalidOperationException("Variable conversion failed."));

            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError,
                Does.Contain("Variable conversion failed"));
        }

        [Test]
        public void Changed_WhenOneObserverFails_OtherObserversStillRun()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            int notificationCount = 0;
            service.Changed += _ => throw new InvalidOperationException();
            service.Changed += _ => notificationCount++;

            Assert.DoesNotThrow(() => service.Track("safe_notification"));

            Assert.That(notificationCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Changed_ConcurrentUpdates_DispatchesOnlyOneCallbackAtATime()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int active = 0;
            int overlap = 0;
            int timedOut = 0;
            var observed = new List<int>();
            service.Changed += snapshot =>
            {
                if (snapshot.State == AnalyticsServiceState.Disposed)
                {
                    return;
                }

                if (Interlocked.Increment(ref active) != 1)
                {
                    Interlocked.Exchange(ref overlap, 1);
                }

                try
                {
                    lock (observed)
                    {
                        observed.Add(snapshot.PendingEventCount);
                    }

                    if (snapshot.PendingEventCount == 1)
                    {
                        entered.Set();
                        if (!release.Wait(TimeSpan.FromSeconds(5)))
                        {
                            Interlocked.Exchange(ref timedOut, 1);
                        }
                    }
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            };

            Task first = Task.Run(() => service.Track("first"));
            try
            {
                Assert.That(entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
                await Task.Run(() => service.Track("second"));
            }
            finally
            {
                release.Set();
                await first;
            }

            Assert.That(overlap, Is.Zero);
            Assert.That(timedOut, Is.Zero);
            CollectionAssert.AreEqual(new[] { 1, 2 }, observed);
        }

        [Test]
        public async Task Changed_OlderDisableSnapshot_DoesNotFollowNewerEnableSnapshot()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var observed = new List<AnalyticsServiceSnapshot>();
            bool reentered = false;
            Task enabled = null;
            service.Changed += snapshot =>
            {
                if (!snapshot.CollectionEnabled && !reentered)
                {
                    reentered = true;
                    enabled = service.SetCollectionEnabledAsync(true);
                }
            };
            service.Changed += observed.Add;

            await service.SetCollectionEnabledAsync(false);
            Assert.That(enabled, Is.Not.Null);
            await enabled;

            Assert.That(observed.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(observed[0].CollectionEnabled, Is.False);
            Assert.That(observed[observed.Count - 1].CollectionEnabled, Is.True);
            Assert.That(observed[observed.Count - 1], Is.SameAs(service.Current));
        }

        [Test]
        public void Changed_ReentrantTrack_DoesNotNestNotifications()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<int>();
            bool nested = false;
            bool inside = false;
            service.Changed += snapshot =>
            {
                if (inside)
                {
                    nested = true;
                }

                if (snapshot.PendingEventCount == 1)
                {
                    inside = true;
                    service.Track("second");
                    inside = false;
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.PendingEventCount);

            service.Track("first");

            Assert.That(nested, Is.False);
            CollectionAssert.AreEqual(new[] { 1, 2 }, observed);
        }

        [Test]
        public void Changed_ReentrantPropertyUpdate_ObserverOrderIsPreserved()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<int>();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1 && snapshot.PendingUserPropertyCount == 0)
                {
                    service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.PendingUserPropertyCount);

            service.Track("first");

            CollectionAssert.AreEqual(new[] { 0, 1 }, observed);
        }

        [Test]
        public void Changed_DisposeFromObserver_IsTerminalForAllObservers()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<AnalyticsServiceState>();
            service.Changed += snapshot =>
            {
                if (snapshot.State != AnalyticsServiceState.Disposed)
                {
                    service.Dispose();
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.State);

            service.Track("first");

            CollectionAssert.AreEqual(new[] { AnalyticsServiceState.Uninitialized, AnalyticsServiceState.Disposed }, observed);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public async Task Changed_ConcurrentDispose_DoesNotOvertakeActiveDispatch()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int timedOut = 0;
            var observed = new List<AnalyticsServiceState>();
            service.Changed += snapshot =>
            {
                if (snapshot.State == AnalyticsServiceState.Uninitialized)
                {
                    entered.Set();
                    if (!release.Wait(TimeSpan.FromSeconds(5)))
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                    }
                }
            };
            service.Changed += snapshot =>
            {
                lock (observed)
                {
                    observed.Add(snapshot.State);
                }
            };

            Task track = Task.Run(() => service.Track("first"));
            try
            {
                Assert.That(entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
                await Task.Run(() => service.Dispose());
                Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            }
            finally
            {
                release.Set();
                await track;
            }

            Assert.That(timedOut, Is.Zero);
            CollectionAssert.AreEqual(new[] { AnalyticsServiceState.Uninitialized, AnalyticsServiceState.Disposed }, observed);
        }

        [Test]
        public void Changed_ThrowingObserver_DoesNotStrandPendingNotification()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<int>();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1)
                {
                    service.Track("second");
                    throw new InvalidOperationException("Observer failed.");
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.PendingEventCount);

            Assert.DoesNotThrow(() => service.Track("first"));
            service.Track("third");

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, observed);
        }

        [Test]
        public void Changed_MultipleReentrantUpdates_CoalescesToLatestSnapshot()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<AnalyticsServiceSnapshot>();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1)
                {
                    service.Track("second");
                    service.Track("third");
                }
            };
            service.Changed += observed.Add;

            service.Track("first");

            Assert.That(observed.Count, Is.EqualTo(2));
            Assert.That(observed[0].PendingEventCount, Is.EqualTo(1));
            Assert.That(observed[1].PendingEventCount, Is.EqualTo(3));
            Assert.That(observed[1], Is.SameAs(service.Current));
        }

        [Test]
        public async Task Dispose_WhenInitializationIsRunning_CancelsLifetime()
        {
            var provider = new LifecycleAnalyticsProvider
            {
                BlockInitialization = true
            };
            var service = CreateService(provider);
            Task initialization = service.InitializeAsync();
            await provider.WaitForInitializationStartedAsync();

            service.Dispose();

            OperationCanceledException cancellation = null;
            try
            {
                await initialization;
            }
            catch (OperationCanceledException exception)
            {
                cancellation = exception;
            }

            Assert.That(cancellation, Is.Not.Null);
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public void Dispose_WhenRepeated_IsIdempotentAndRejectsMutation()
        {
            var provider = new LifecycleAnalyticsProvider();
            var service = CreateService(provider);

            Assert.DoesNotThrow(service.Dispose);
            Assert.DoesNotThrow(service.Dispose);

            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.Throws<ObjectDisposedException>(
                () => service.Track("after_dispose"));
            Assert.Throws<ObjectDisposedException>(
                () => service.SetDefaultProperties(null));
            Assert.Throws<ObjectDisposedException>(
                () => service.SetUserProperty(
                    "player_level",
                    AnalyticsValue.FromInteger(1)));
            Assert.Throws<ObjectDisposedException>(
                () => service.FlushAsync());
            Assert.Throws<ObjectDisposedException>(
                () => service.InitializeAsync());
            Assert.Throws<ObjectDisposedException>(
                () => service.SetCollectionEnabledAsync(false));
        }

        private static AnalyticsService CreateService(
            LifecycleAnalyticsProvider provider,
            IAnalyticsUserPropertySource userPropertySource = null,
            bool collectionEnabled = true)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(collectionEnabled: collectionEnabled, queueCapacity: 8, batchSize: 4),
                userPropertySource: userPropertySource);
        }

        private sealed class LifecycleAnalyticsProvider : IAnalyticsProvider
        {
            private readonly SemaphoreSlim _initializationRelease =
                new SemaphoreSlim(0, 1);
            private readonly TaskCompletionSource<bool> _initializationStarted =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            private readonly TaskCompletionSource<bool> _collectionChangeStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _collectionChangeRelease = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _flushStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _flushRelease = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private bool _disposed;

            public bool BlockInitialization { get; set; }
            public Exception InitializationFailure { get; set; }
            public int CollectionChangeFailuresRemaining { get; set; }
            public int UserPropertyFailuresRemaining { get; set; }
            public bool BlockCollectionChange { get; set; }
            public bool BlockFlush { get; set; }
            public bool FailAfterCollectionChange { get; set; }
            public bool ActualCollectionEnabled { get; private set; }
            public int InitializeCount { get; private set; }
            public int UserPropertyValidationCount { get; private set; }
            public Action<AnalyticsUserProperty> OnUserPropertyValidation { get; set; }

            public List<bool> CollectionStates { get; } = new List<bool>();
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
                UserPropertyValidationCount++;
                OnUserPropertyValidation?.Invoke(property);
                if (string.IsNullOrWhiteSpace(property.Name))
                {
                    throw new ArgumentException(
                        "User Property name is required.",
                        nameof(property));
                }
            }

            public async Task InitializeAsync(
                bool collectionEnabled,
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                InitializeCount++;
                CollectionStates.Add(collectionEnabled);
                _initializationStarted.TrySetResult(true);

                if (BlockInitialization)
                {
                    await _initializationRelease
                        .WaitAsync(cancellationToken)
                        .ConfigureAwait(false);
                }

                if (InitializationFailure != null)
                {
                    throw InitializationFailure;
                }

                ActualCollectionEnabled = collectionEnabled;
            }

            public async Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                CollectionStates.Add(enabled);
                _collectionChangeStarted.TrySetResult(true);

                if (BlockCollectionChange)
                {
                    await _collectionChangeRelease.Task.ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (CollectionChangeFailuresRemaining > 0)
                {
                    CollectionChangeFailuresRemaining--;
                    if (FailAfterCollectionChange)
                    {
                        ActualCollectionEnabled = enabled;
                    }

                    throw new InvalidOperationException("Collection state change failed.");
                }

                ActualCollectionEnabled = enabled;
            }

            public Task WaitForCollectionChangeStartedAsync()
            {
                return WaitForSignalAsync(_collectionChangeStarted.Task);
            }

            public void ReleaseCollectionChange()
            {
                _collectionChangeRelease.TrySetResult(true);
            }

            public Task SendBatchAsync(
                IReadOnlyList<AnalyticsEvent> events,
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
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
                    throw new InvalidOperationException("User Property synchronization failed.");
                }

                for (int index = 0; index < properties.Count; index++)
                {
                    AppliedUserProperties.Add(properties[index]);
                }

                return Task.CompletedTask;
            }

            public async Task FlushAsync(CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                _flushStarted.TrySetResult(true);

                if (BlockFlush)
                {
                    await _flushRelease.Task.ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
            }

            public Task WaitForFlushStartedAsync()
            {
                return WaitForSignalAsync(_flushStarted.Task);
            }

            public void ReleaseFlush()
            {
                _flushRelease.TrySetResult(true);
            }

            private static async Task WaitForSignalAsync(Task signal)
            {
                Task completed = await Task.WhenAny(signal, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(completed, Is.SameAs(signal), "Timed out waiting for provider operation.");
            }

            public async Task WaitForInitializationStartedAsync()
            {
                Task completed = await Task.WhenAny(
                    _initializationStarted.Task,
                    Task.Delay(TimeSpan.FromSeconds(5)));

                if (!ReferenceEquals(
                        completed,
                        _initializationStarted.Task))
                {
                    Assert.Fail(
                        "Timed out waiting for Analytics initialization.");
                }
            }

            public void ReleaseInitialization()
            {
                _initializationRelease.Release();
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _initializationRelease.Dispose();
            }

            private void ThrowIfDisposed()
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(LifecycleAnalyticsProvider));
                }
            }
        }
    }
}
