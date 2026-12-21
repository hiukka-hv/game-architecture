using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class AdvertisingServiceLifecycleTests
    {
        [Test]
        public async Task InitializeAsync_WhenCalledConcurrently_InitializesGatewayOnce()
        {
            var gateway = new ControlledAdvertisingGateway
            {
                HoldInitialization = true,
            };
            using AdvertisingService service = AdvertisingTestFactory.CreateService(
                gateway,
                AdvertisingTestFactory.Rewarded());

            Task first = service.InitializeAsync();
            Task second = service.InitializeAsync();
            await AdvertisingTestFactory.WaitUntilAsync(() => gateway.InitializeCalls == 1);

            gateway.CompleteInitialization();
            await Task.WhenAll(first, second);

            Assert.That(gateway.InitializeCalls, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_WhenCallerCancels_OwnedInitializationContinues()
        {
            var gateway = new ControlledAdvertisingGateway
            {
                HoldInitialization = true,
            };
            using AdvertisingService service = AdvertisingTestFactory.CreateService(
                gateway,
                AdvertisingTestFactory.Rewarded());
            using var cancellation = new CancellationTokenSource();

            Task waiting = service.InitializeAsync(cancellation.Token);
            await AdvertisingTestFactory.WaitUntilAsync(() => gateway.InitializeCalls == 1);
            cancellation.Cancel();

            OperationCanceledException cancellationException = null;
            try
            {
                await waiting;
            }
            catch (OperationCanceledException exception)
            {
                cancellationException = exception;
            }
            finally
            {
                gateway.CompleteInitialization();
            }

            Assert.That(cancellationException, Is.Not.Null);
            Assert.That(cancellationException.CancellationToken, Is.EqualTo(cancellation.Token));
            await service.InitializeAsync();

            Assert.That(gateway.InitializeCalls, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_WhenGatewayFails_AllowsRetry()
        {
            var gateway = new ControlledAdvertisingGateway
            {
                InitializationFailuresRemaining = 1,
            };
            using AdvertisingService service = AdvertisingTestFactory.CreateService(
                gateway,
                AdvertisingTestFactory.Rewarded());

            InvalidOperationException exception = Assert.ThrowsAsync<
                InvalidOperationException>(async () => await service.InitializeAsync());

            StringAssert.Contains("simulated initialization failure", exception.Message);
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Failed));

            await service.InitializeAsync();

            Assert.That(gateway.InitializeCalls, Is.EqualTo(2));
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Ready));
        }

        [Test]
        public async Task GatewayRecovery_AfterADegradedStart_PreloadsAutomaticPlacements()
        {
            var gateway = new ControlledAdvertisingGateway { IsDegraded = true };
            using AdvertisingService service = AdvertisingTestFactory.CreateService(
                gateway,
                AdvertisingTestFactory.Rewarded(autoPreload: true));

            await service.InitializeAsync();
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Degraded));
            Assert.That(gateway.PreloadCalls, Is.Zero);

            gateway.Recover();
            await AdvertisingTestFactory.WaitUntilAsync(() => gateway.PreloadCalls == 1);

            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Ready));
        }

        [Test]
        public async Task Changed_WhenObserverThrows_NotifiesRemainingObservers()
        {
            var gateway = new ControlledAdvertisingGateway();
            using AdvertisingService service = AdvertisingTestFactory.CreateService(
                gateway,
                AdvertisingTestFactory.Rewarded());
            int notifications = 0;
            service.Changed += _ => throw new InvalidOperationException("observer");
            service.Changed += _ => notifications++;

            await service.InitializeAsync();

            Assert.That(notifications, Is.GreaterThanOrEqualTo(2));
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Ready));
        }

        [Test]
        public void Dispose_WhenRepeated_IsIdempotentAndRejectsFurtherUse()
        {
            var gateway = new ControlledAdvertisingGateway();
            AdvertisingService service = AdvertisingTestFactory.CreateService(
                gateway,
                AdvertisingTestFactory.Rewarded());

            service.Dispose();
            service.Dispose();

            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Disposed));
            Assert.Throws<ObjectDisposedException>(() => service.CanShow("reward"));
        }

        [Test]
        public void InitializeAsync_WhenObserverDisposes_DoesNotInvokeGateway()
        {
            var gateway = new ControlledAdvertisingGateway();
            using AdvertisingService service = AdvertisingTestFactory.CreateService(gateway, AdvertisingTestFactory.Rewarded());
            service.Changed += snapshot =>
            {
                if (snapshot.State == AdvertisingServiceState.Initializing)
                {
                    service.Dispose();
                }
            };

            Assert.CatchAsync<OperationCanceledException>(async () => await service.InitializeAsync().ConfigureAwait(false));
            Assert.That(gateway.InitializeCalls, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Disposed));
        }

        [Test]
        public async Task InitializeAsync_WhenDisposedDuringInitialization_SettlesAllWaiters()
        {
            var gateway = new ControlledAdvertisingGateway { HoldInitialization = true };
            using AdvertisingService service = AdvertisingTestFactory.CreateService(gateway, AdvertisingTestFactory.Rewarded());
            Task first = service.InitializeAsync();
            Task second = service.InitializeAsync();
            await AdvertisingTestFactory.WaitUntilAsync(() => gateway.InitializeCalls == 1);

            service.Dispose();

            Assert.CatchAsync<OperationCanceledException>(async () => await first.ConfigureAwait(false));
            Assert.CatchAsync<OperationCanceledException>(async () => await second.ConfigureAwait(false));
            Assert.That(service.Current.State, Is.EqualTo(AdvertisingServiceState.Disposed));
            Assert.That(service.Current.CanRequestAds, Is.False);
        }

        [Test]
        public void Dispose_WhenPolicyThrows_StillNotifiesAndIsIdempotent()
        {
            var gateway = new ControlledAdvertisingGateway();
            var policy = new MutableAdvertisingAccessPolicy { ThrowOnDispose = true };
            using AdvertisingService service = AdvertisingTestFactory.CreateService(gateway, AdvertisingTestFactory.Rewarded(), policy);
            int terminalNotifications = 0;
            service.Changed += snapshot =>
            {
                if (snapshot.State == AdvertisingServiceState.Disposed)
                {
                    terminalNotifications++;
                }
            };

            Assert.Throws<AggregateException>(service.Dispose);
            Assert.DoesNotThrow(service.Dispose);
            Assert.That(terminalNotifications, Is.EqualTo(1));
            Assert.That(policy.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void CompositePolicy_WhenLaterPolicyIsInvalid_DoesNotSubscribe()
        {
            var policy = new MutableAdvertisingAccessPolicy();
            Assert.Throws<ArgumentException>(() => new CompositeAdvertisingAccessPolicy(new IAdvertisingAccessPolicy[] { policy, null }));
            Assert.That(policy.SubscriptionCount, Is.Zero);
        }

        [Test]
        public void CompositePolicy_WhenCleanupThrows_DisposesAllPolicies()
        {
            var first = new MutableAdvertisingAccessPolicy();
            var second = new MutableAdvertisingAccessPolicy { ThrowOnDispose = true };
            using var composite = new CompositeAdvertisingAccessPolicy(new IAdvertisingAccessPolicy[] { first, second });
            Assert.Throws<AggregateException>(composite.Dispose);
            Assert.That(first.DisposeCount, Is.EqualTo(1));
            Assert.That(second.DisposeCount, Is.EqualTo(1));
            Assert.That(first.SubscriptionCount, Is.Zero);
            Assert.That(second.SubscriptionCount, Is.Zero);
        }

        private static class AdvertisingTestFactory
        {
            internal static AdvertisingService CreateService(
                ControlledAdvertisingGateway gateway,
                AdvertisingPlacementDefinition placement,
                IAdvertisingAccessPolicy accessPolicy = null,
                IAdvertisingPresentationGuard presentationGuard = null,
                IAdvertisingClock clock = null)
            {
                return new AdvertisingService(
                    gateway,
                    new[] { placement },
                    accessPolicy ?? new AllowAllAdvertisingAccessPolicy(),
                    null,
                    presentationGuard ?? NoOpAdvertisingPresentationGuard.Instance,
                    clock ?? new TestAdvertisingClock());
            }

            internal static AdvertisingPlacementDefinition Rewarded(
                TimeSpan? minimumInterval = null,
                int maxShowsPerSession = 0,
                bool autoPreload = false)
            {
                return new AdvertisingPlacementDefinition(
                    "reward",
                    "rewarded",
                    AdvertisingBehavior.Rewarded,
                    autoPreload,
                    minimumInterval ?? TimeSpan.Zero,
                    maxShowsPerSession);
            }

            internal static AdvertisingPlacementDefinition Fullscreen()
            {
                return new AdvertisingPlacementDefinition(
                    "interstitial",
                    "interstitial",
                    AdvertisingBehavior.Fullscreen,
                    false,
                    TimeSpan.Zero,
                    0);
            }

            internal static AdvertisingPlacementDefinition Display(
                string placementId = "banner",
                string formatKey = "banner")
            {
                return new AdvertisingPlacementDefinition(
                    placementId,
                    formatKey,
                    AdvertisingBehavior.Display,
                    false,
                    TimeSpan.Zero,
                    0);
            }

            internal static async Task WaitUntilAsync(Func<bool> predicate)
            {
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    if (predicate())
                    {
                        return;
                    }

                    await Task.Yield();
                }

                Assert.Fail("The asynchronous advertising condition was not reached.");
            }
        }

        private sealed class ControlledAdvertisingGateway :
        IAdvertisingGateway,
        IAdvertisingNativeOverlayGateway
        {
            private readonly TaskCompletionSource<bool> _initializationCompletion =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<AdvertisingShowStatus>
                _showCompletion =
                    new TaskCompletionSource<AdvertisingShowStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly Dictionary<string, AdvertisingPlacementSnapshot>
                _placements =
                    new Dictionary<string, AdvertisingPlacementSnapshot>(StringComparer.Ordinal);

            private IReadOnlyList<AdvertisingPlacementDefinition> _definitions =
                Array.Empty<AdvertisingPlacementDefinition>();

            public bool IsDegraded { get; set; }
            public bool HoldInitialization { get; set; }
            public bool HoldShow { get; set; }
            public int InitializationFailuresRemaining { get; set; }
            public AdvertisingShowStatus ShowStatus { get; set; } =
                AdvertisingShowStatus.Completed;
            public bool ReturnMismatchedShowResult { get; set; }
            public bool ReturnMismatchedOperationResult { get; set; }
            public int InitializeCalls { get; private set; }
            public int PreloadCalls { get; private set; }
            public int ShowCalls { get; private set; }
            public int VisibilityCalls { get; private set; }
            public int HideCalls { get; private set; }
            public int DestroyCalls { get; private set; }
            public int NativeUpdateCalls { get; private set; }

            public AdvertisingGatewaySnapshot Current { get; private set; } =
                AdvertisingGatewaySnapshot.Uninitialized();

            public event Action<AdvertisingGatewaySnapshot> Changed;
            public event Action<AdvertisingImpression> ImpressionRecorded
            {
                add { }
                remove { }
            }
            public event Action<AdvertisingClick> ClickRecorded
            {
                add { }
                remove { }
            }
            public event Action<AdvertisingRevenue> RevenuePaid
            {
                add { }
                remove { }
            }
            public event Action<AdvertisingFailure> FailureReported
            {
                add { }
                remove { }
            }

            public async Task InitializeAsync(
                IReadOnlyList<AdvertisingPlacementDefinition> placements,
                CancellationToken cancellationToken = default)
            {
                InitializeCalls++;
                if (InitializationFailuresRemaining > 0)
                {
                    InitializationFailuresRemaining--;
                    throw new InvalidOperationException("A simulated initialization failure occurred.");
                }

                if (HoldInitialization)
                {
                    using (cancellationToken.Register(() => _initializationCompletion.TrySetCanceled()))
                    {
                        await _initializationCompletion.Task;
                    }
                }

                _definitions = placements;
                _placements.Clear();
                for (int index = 0; index < placements.Count; index++)
                {
                    AdvertisingPlacementDefinition placement = placements[index];
                    _placements.Add(placement.Id, CreatePlacement( placement, AdvertisingAvailability.Ready, false));
                }

                Publish();
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PreloadCalls++;
                SetPlacement(placementId, AdvertisingAvailability.Ready, false);
                return Task.FromResult(Operation(placementId));
            }

            public async Task<AdvertisingShowResult> ShowAsync(
                AdvertisingShowRequest request,
                CancellationToken cancellationToken = default)
            {
                ShowCalls++;
                SetPlacement(request.PlacementId, AdvertisingAvailability.Showing, false);
                AdvertisingShowStatus status = ShowStatus;

                if (HoldShow)
                {
                    using (cancellationToken.Register(() => _showCompletion.TrySetCanceled()))
                    {
                        status = await _showCompletion.Task;
                    }
                }

                SetPlacement(request.PlacementId, AdvertisingAvailability.Ready, false);
                return new AdvertisingShowResult(
                    ReturnMismatchedShowResult ? "different-request" : request.RequestId,
                    ReturnMismatchedShowResult ? _definitions[0].Id : request.PlacementId,
                    status);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                VisibilityCalls++;
                if (!visible)
                {
                    HideCalls++;
                }

                SetPlacement(placementId, AdvertisingAvailability.Ready, visible);
                return Task.FromResult(Operation(placementId));
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DestroyCalls++;
                SetPlacement(placementId, AdvertisingAvailability.Unknown, false);
                return Task.FromResult(Operation(placementId));
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                NativeUpdateCalls++;
                return Task.FromResult(Operation(request.PlacementId));
            }

            public void Recover()
            {
                IsDegraded = false;
                Publish();
            }

            public void CompleteInitialization()
            {
                _initializationCompletion.TrySetResult(true);
            }

            public void CompleteShow(AdvertisingShowStatus status)
            {
                _showCompletion.TrySetResult(status);
            }

            public void Dispose()
            {
                Changed = null;
            }

            private AdvertisingOperationResult Operation(string placementId)
            {
                return new AdvertisingOperationResult(
                    ReturnMismatchedOperationResult ? _definitions[0].Id : placementId,
                    AdvertisingOperationStatus.Completed);
            }

            private void SetPlacement(string placementId, AdvertisingAvailability availability, bool visible)
            {
                AdvertisingPlacementDefinition definition = null;
                for (int index = 0; index < _definitions.Count; index++)
                {
                    if (string.Equals(_definitions[index].Id, placementId, StringComparison.Ordinal))
                    {
                        definition = _definitions[index];
                        break;
                    }
                }

                if (definition == null)
                {
                    throw new ArgumentException(
                        $"Unknown test placement '{placementId}'.",
                        nameof(placementId));
                }

                _placements[placementId] = CreatePlacement(definition, availability, visible);
                Publish();
            }

            private void Publish()
            {
                AdvertisingPlacementSnapshot[] placements =
                    new AdvertisingPlacementSnapshot[_placements.Count];
                int index = 0;
                foreach (AdvertisingPlacementSnapshot placement in _placements.Values)
                {
                    placements[index++] = placement;
                }

                Current = new AdvertisingGatewaySnapshot(
                    true,
                    IsDegraded,
                    AdvertisingConsentStatus.NotRequired,
                    !IsDegraded,
                    placements);
                Changed?.Invoke(Current);
            }

            private static AdvertisingPlacementSnapshot CreatePlacement(
                AdvertisingPlacementDefinition definition,
                AdvertisingAvailability availability,
                bool visible)
            {
                return new AdvertisingPlacementSnapshot(
                    definition.Id,
                    definition.FormatKey,
                    definition.Behavior,
                    availability,
                    visible);
            }
        }

        private sealed class TestAdvertisingClock : IAdvertisingClock
        {
            public double ElapsedSeconds { get; set; }
        }

        private sealed class RecordingAdvertisingPresentationGuard :
        IAdvertisingPresentationGuard,
        IAdvertisingPresentationLease
        {
            public int AcquireCalls { get; private set; }
            public int ReleaseCalls { get; private set; }
            public bool ThrowOnRelease { get; set; }

            public Task<IAdvertisingPresentationLease> AcquireAsync(
                string placementId,
                AdvertisingBehavior behavior,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AcquireCalls++;
                return Task.FromResult<IAdvertisingPresentationLease>(this);
            }

            public Task ReleaseAsync(CancellationToken cancellationToken = default)
            {
                ReleaseCalls++;
                if (ThrowOnRelease)
                {
                    throw new InvalidOperationException("lease release failed");
                }

                return Task.CompletedTask;
            }
        }

        private sealed class MutableAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingOperationAccessPolicy,
        IAdvertisingAccessPolicyChangeSource
        {
            public bool IsAllowed { get; set; } = true;
            public bool ThrowOnDispose { get; set; }
            public int DisposeCount { get; private set; }
            public int SubscriptionCount => _changed?.GetInvocationList().Length ?? 0;
            private Action _changed;

            public event Action Changed
            {
                add => _changed += value;
                remove => _changed -= value;
            }

            public AdvertisingAccessDecision Evaluate(AdvertisingPlacementDefinition placement)
            {
                return Decision();
            }

            public AdvertisingAccessDecision Evaluate(AdvertisingAccessContext context)
            {
                return Decision();
            }

            public void NotifyChanged()
            {
                _changed?.Invoke();
            }

            public void Dispose()
            {
                DisposeCount++;
                _changed = null;
                if (ThrowOnDispose)
                {
                    throw new InvalidOperationException("policy cleanup failed");
                }
            }

            private AdvertisingAccessDecision Decision()
            {
                return IsAllowed
                    ? AdvertisingAccessDecision.Allow()
                    : AdvertisingAccessDecision.Block("test policy blocked");
            }
        }
    }
}
