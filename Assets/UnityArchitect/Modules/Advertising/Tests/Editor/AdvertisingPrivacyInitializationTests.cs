using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class AdvertisingConsentInitializationTests
    {
        [Test]
        public async Task GatewayWaitsUntilAdvertisingConsentIsResolved()
        {
            var consent = new ControlledAdvertisingConsentService();
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(gateway, consent);

            Task initialization = service.InitializeAsync();

            Assert.That(consent.InitializeCalls, Is.EqualTo(1));
            Assert.That(gateway.InitializeCalls, Is.EqualTo(0));

            consent.Complete(AdvertisingConsentStatus.Denied);
            await initialization;

            Assert.That(gateway.InitializeCalls, Is.EqualTo(1));
        }

        [Test]
        public void UnknownConsentBlocksGatewayInitialization()
        {
            var consent = new ControlledAdvertisingConsentService();
            consent.Complete(AdvertisingConsentStatus.Unknown);
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(gateway, consent);

            InvalidOperationException exception = Assert.ThrowsAsync<
                InvalidOperationException>(
                async () => await service.InitializeAsync());

            StringAssert.Contains(
                "Primary Consent Provider",
                exception.Message);
            Assert.That(gateway.InitializeCalls, Is.EqualTo(0));
        }

        [Test]
        public void DegradedConsentBlocksGatewayInitialization()
        {
            var consent = new ControlledAdvertisingConsentService();
            consent.Complete(
                AdvertisingConsentStatus.Obtained,
                true,
                "Consent update failed.");
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(gateway, consent);

            InvalidOperationException exception = Assert.ThrowsAsync<
                InvalidOperationException>(
                async () => await service.InitializeAsync());

            StringAssert.Contains("Consent update failed.", exception.Message);
            Assert.That(gateway.InitializeCalls, Is.EqualTo(0));
        }

        [Test]
        public async Task RetryAfterDegradedConsent_RefreshesConsentThenInitializesGateway()
        {
            var consent = new ControlledAdvertisingConsentService();
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(gateway, consent);

            Task first = service.InitializeAsync();
            consent.Complete(
                AdvertisingConsentStatus.Unknown,
                true,
                "Offline.");
            Assert.ThrowsAsync<InvalidOperationException>(
                async () => await first);
            Assert.That(
                service.Current.State,
                Is.EqualTo(AdvertisingServiceState.Failed));

            consent.OnRefresh = () => consent.Complete(
                AdvertisingConsentStatus.NotRequired);
            await service.InitializeAsync();

            Assert.That(consent.InitializeCalls, Is.EqualTo(1));
            Assert.That(consent.RefreshCalls, Is.EqualTo(1));
            Assert.That(gateway.InitializeCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ConsentChangesGateRequestsAfterInitialization()
        {
            var consent = new ControlledAdvertisingConsentService();
            consent.Complete(AdvertisingConsentStatus.Obtained);
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(gateway, consent);

            await service.InitializeAsync();

            AdvertisingOperationResult initial =
                await service.PreloadAsync("test.banner");
            Assert.That(
                initial.Status,
                Is.EqualTo(AdvertisingOperationStatus.Completed));

            consent.Complete(AdvertisingConsentStatus.Required);

            AdvertisingOperationResult blocked =
                await service.PreloadAsync("test.banner");
            Assert.That(
                blocked.Status,
                Is.EqualTo(AdvertisingOperationStatus.NotReady));
            Assert.That(service.Current.CanRequestAds, Is.False);
            Assert.That(
                service.Current.ConsentStatus,
                Is.EqualTo(AdvertisingConsentStatus.Required));

            consent.Complete(AdvertisingConsentStatus.Denied);

            AdvertisingOperationResult limited =
                await service.PreloadAsync("test.banner");
            Assert.That(
                limited.Status,
                Is.EqualTo(AdvertisingOperationStatus.Completed));
            Assert.That(service.Current.CanRequestAds, Is.True);
            Assert.That(
                service.Current.ConsentStatus,
                Is.EqualTo(AdvertisingConsentStatus.Denied));
        }

        [Test]
        public async Task ConsentChangeBlocksNativeOverlayUpdates()
        {
            var consent = new ControlledAdvertisingConsentService();
            consent.Complete(AdvertisingConsentStatus.Obtained);
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(
                gateway,
                consent,
                "test.native",
                "native");

            await service.InitializeAsync();
            consent.Complete(AdvertisingConsentStatus.Required);

            AdvertisingOperationResult result =
                await service.UpdateNativeOverlayAsync(
                    new AdvertisingNativeOverlayRequest(
                        "test.native",
                        new AdvertisingNativeOverlayRect(
                            0f,
                            0f,
                            0.5f,
                            0.5f)));

            Assert.That(
                result.Status,
                Is.EqualTo(AdvertisingOperationStatus.NotReady));
            Assert.That(gateway.NativeUpdateCalls, Is.EqualTo(0));
        }

        [Test]
        public async Task ConsentChangeHidesVisibleDisplay()
        {
            var consent = new ControlledAdvertisingConsentService();
            consent.Complete(AdvertisingConsentStatus.Obtained);
            var gateway = new RecordingAdvertisingGateway();
            using var service = CreateService(gateway, consent);

            await service.InitializeAsync();
            await service.SetDisplayVisibleAsync("test.banner", true);

            Assert.That(
                service.Current.TryGetPlacement(
                    "test.banner",
                    out AdvertisingPlacementSnapshot visible) &&
                visible.IsVisible,
                Is.True);

            consent.Complete(AdvertisingConsentStatus.Required);
            await Task.Yield();

            Assert.That(gateway.HideCalls, Is.EqualTo(1));
            Assert.That(
                service.Current.TryGetPlacement(
                    "test.banner",
                    out AdvertisingPlacementSnapshot hidden) &&
                hidden.IsVisible,
                Is.False);
        }

        [Test]
        public async Task ConsentIsRecheckedBeforeGatewayPresentation()
        {
            var consent = new ControlledAdvertisingConsentService();
            consent.Complete(AdvertisingConsentStatus.Obtained);
            var gateway = new RecordingAdvertisingGateway();
            var guard = new ControlledAdvertisingPresentationGuard();
            using var service = CreateService(
                gateway,
                consent,
                "test.interstitial",
                "interstitial",
                AdvertisingBehavior.Fullscreen,
                guard);

            await service.InitializeAsync();
            Task<AdvertisingShowResult> showing =
                service.ShowAsync("test.interstitial");

            Assert.That(guard.AcquireCalls, Is.EqualTo(1));
            consent.Complete(AdvertisingConsentStatus.Required);
            guard.CompleteAcquire();

            AdvertisingShowResult result = await showing;

            Assert.That(
                result.Status,
                Is.EqualTo(AdvertisingShowStatus.NotReady));
            Assert.That(gateway.ShowCalls, Is.EqualTo(0));
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public void DisposeUnsubscribesFromConsentChanges()
        {
            var consent = new ControlledAdvertisingConsentService();
            var gateway = new RecordingAdvertisingGateway();
            AdvertisingService service = CreateService(gateway, consent);

            Assert.That(consent.SubscriberCount, Is.EqualTo(1));

            service.Dispose();

            Assert.That(consent.SubscriberCount, Is.EqualTo(0));
        }

        private static AdvertisingService CreateService(
            RecordingAdvertisingGateway gateway,
            IAdvertisingConsentService consent,
            string placementId = "test.banner",
            string formatKey = "banner",
            AdvertisingBehavior behavior = AdvertisingBehavior.Display,
            IAdvertisingPresentationGuard presentationGuard = null)
        {
            return new AdvertisingService(
                gateway,
                new[]
                {
                    new AdvertisingPlacementDefinition(
                        placementId,
                        formatKey,
                        behavior,
                        false,
                        TimeSpan.Zero,
                        0)
                },
                new AllowAllAdvertisingAccessPolicy(),
                consent,
                presentationGuard);
        }
    }

    internal sealed class ControlledAdvertisingConsentService :
        IAdvertisingConsentService
    {
        private readonly TaskCompletionSource<bool> _completion =
            new TaskCompletionSource<bool>();

        public int InitializeCalls { get; private set; }

        public int RefreshCalls { get; private set; }

        public Action OnRefresh { get; set; }

        public int SubscriberCount =>
            _changed?.GetInvocationList().Length ?? 0;

        public AdvertisingConsentSnapshot Current { get; private set; } =
            AdvertisingConsentSnapshot.Uninitialized();

        private event Action<AdvertisingConsentSnapshot> _changed;

        public event Action<AdvertisingConsentSnapshot> Changed
        {
            add => _changed += value;
            remove => _changed -= value;
        }

        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            InitializeCalls++;
            await _completion.Task;
        }

        public Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            RefreshCalls++;
            OnRefresh?.Invoke();
            return Task.CompletedTask;
        }

        public Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Complete(
            AdvertisingConsentStatus status,
            bool degraded = false,
            string error = "")
        {
            Current = new AdvertisingConsentSnapshot(
                true,
                degraded,
                status,
                error);
            _completion.TrySetResult(true);
            _changed?.Invoke(Current);
        }

        public void Dispose()
        {
            _changed = null;
        }
    }

    internal sealed class RecordingAdvertisingGateway :
        IAdvertisingGateway,
        IAdvertisingNativeOverlayGateway
    {
        public int InitializeCalls { get; private set; }
        public int NativeUpdateCalls { get; private set; }
        public int HideCalls { get; private set; }
        public int ShowCalls { get; private set; }

        private AdvertisingPlacementDefinition _placement;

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

        public Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default)
        {
            InitializeCalls++;
            _placement = placements[0];
            Current = new AdvertisingGatewaySnapshot(
                true,
                false,
                AdvertisingConsentStatus.Obtained,
                true,
                new[]
                {
                    new AdvertisingPlacementSnapshot(
                        _placement.Id,
                        _placement.FormatKey,
                        _placement.Behavior,
                        AdvertisingAvailability.Ready,
                        false)
                });
            Changed?.Invoke(Current);
            return Task.CompletedTask;
        }

        public Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                new AdvertisingOperationResult(
                    placementId,
                    AdvertisingOperationStatus.Completed));

        public Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default)
        {
            ShowCalls++;
            return Task.FromResult(
                new AdvertisingShowResult(
                    request.RequestId,
                    request.PlacementId,
                    AdvertisingShowStatus.Completed));
        }

        public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            if (!visible)
            {
                HideCalls++;
            }

            Current = new AdvertisingGatewaySnapshot(
                true,
                false,
                AdvertisingConsentStatus.Obtained,
                true,
                new[]
                {
                    new AdvertisingPlacementSnapshot(
                        _placement.Id,
                        _placement.FormatKey,
                        _placement.Behavior,
                        AdvertisingAvailability.Ready,
                        visible)
                });
            Changed?.Invoke(Current);
            return PreloadAsync(placementId, cancellationToken);
        }

        public Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default) =>
            PreloadAsync(placementId, cancellationToken);

        public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default)
        {
            NativeUpdateCalls++;
            return PreloadAsync(request.PlacementId, cancellationToken);
        }

        public void Dispose()
        {
        }
    }

    internal sealed class ControlledAdvertisingPresentationGuard :
        IAdvertisingPresentationGuard,
        IAdvertisingPresentationLease
    {
        private readonly TaskCompletionSource<IAdvertisingPresentationLease>
            _completion =
                new TaskCompletionSource<IAdvertisingPresentationLease>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

        public int AcquireCalls { get; private set; }
        public int ReleaseCalls { get; private set; }

        public Task<IAdvertisingPresentationLease> AcquireAsync(
            string placementId,
            AdvertisingBehavior behavior,
            CancellationToken cancellationToken = default)
        {
            AcquireCalls++;
            return _completion.Task;
        }

        public Task ReleaseAsync(
            CancellationToken cancellationToken = default)
        {
            ReleaseCalls++;
            return Task.CompletedTask;
        }

        public void CompleteAcquire()
        {
            _completion.TrySetResult(this);
        }
    }
}
