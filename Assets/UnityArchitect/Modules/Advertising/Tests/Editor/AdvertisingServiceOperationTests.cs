using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class AdvertisingServiceOperationTests
    {
        [Test]
        public async Task ShowAsync_WhenRewardedCompletes_GrantsRewardExactlyOnce()
        {
            var gateway = new OperationGateway
            {
                ShowStatus = AdvertisingShowStatus.RewardEarned,
            };
            var guard = new OperationPresentationGuard();
            using AdvertisingService service = CreateService(
                gateway,
                Rewarded(maxShowsPerSession: 1),
                presentationGuard: guard);
            int completionCount = 0;
            service.ShowCompleted += _ => completionCount++;
            await service.InitializeAsync();

            AdvertisingShowResult first = await service.ShowAsync("reward");
            AdvertisingShowResult second = await service.ShowAsync("reward");

            Assert.That(first.RewardEarned, Is.True);
            Assert.That(second.Status, Is.EqualTo(AdvertisingShowStatus.Skipped));
            Assert.That(gateway.ShowCalls, Is.EqualTo(1));
            Assert.That(guard.AcquireCalls, Is.EqualTo(1));
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
            Assert.That(completionCount, Is.EqualTo(2));
        }

        [Test]
        public async Task ShowAsync_WhenNonRewardedGatewayReportsReward_RejectsReward()
        {
            var gateway = new OperationGateway
            {
                ShowStatus = AdvertisingShowStatus.RewardEarned,
            };
            using AdvertisingService service = CreateService(gateway, Fullscreen());
            await service.InitializeAsync();

            AdvertisingShowResult result =
                await service.ShowAsync("interstitial");

            Assert.That(result.Status, Is.EqualTo(AdvertisingShowStatus.Failed));
            StringAssert.Contains("Only rewarded", result.Message);
        }

        [Test]
        [Timeout(5000)]
        public async Task ShowAsync_WhenCallerCancels_ProviderCompletionRetainsOwnership()
        {
            var gateway = new OperationGateway
            {
                HoldShow = true,
            };
            var guard = new OperationPresentationGuard();
            using AdvertisingService service = CreateService(gateway, Rewarded(), presentationGuard: guard);
            var ownedCompletion =
                new TaskCompletionSource<AdvertisingShowResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            service.ShowCompleted += result =>
                ownedCompletion.TrySetResult(result);
            await service.InitializeAsync();
            using var cancellation = new CancellationTokenSource();

            Task<AdvertisingShowResult> waiting =
                service.ShowAsync("reward", cancellation.Token);
            await WaitUntilAsync(() => gateway.ShowCalls == 1);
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
                gateway.CompleteShow(AdvertisingShowStatus.RewardEarned);
            }

            Assert.That(cancellationException, Is.Not.Null);
            Assert.That(cancellationException.CancellationToken, Is.EqualTo(cancellation.Token));
            AdvertisingShowResult result = await ownedCompletion.Task;

            Assert.That(result.RewardEarned, Is.True);
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
            Assert.That(service.Current.IsFullScreenShowing, Is.False);
        }

        [Test]
        public async Task ShowAsync_WhenAnotherFullscreenOwnsPresentation_BlocksSecondShow()
        {
            var gateway = new OperationGateway
            {
                HoldShow = true,
            };
            using AdvertisingService service = CreateService(gateway, Rewarded());
            await service.InitializeAsync();

            Task<AdvertisingShowResult> first = service.ShowAsync("reward");
            await WaitUntilAsync(() => gateway.ShowCalls == 1);
            AdvertisingShowResult second = await service.ShowAsync("reward");

            Assert.That(second.Status, Is.EqualTo(AdvertisingShowStatus.NotReady));
            gateway.CompleteShow(AdvertisingShowStatus.Completed);
            await first;
        }

        [Test]
        public async Task CanShow_WhenCooldownAndSessionLimitApply_ReportsEachBoundary()
        {
            var gateway = new OperationGateway();
            var clock = new OperationClock();
            using AdvertisingService service = CreateService(
                gateway,
                Rewarded(TimeSpan.FromSeconds(10d), 2),
                clock: clock);
            await service.InitializeAsync();

            await service.ShowAsync("reward");
            AdvertisingAccessDecision cooldown = service.CanShow("reward");

            clock.ElapsedSeconds = 10d;
            AdvertisingAccessDecision available = service.CanShow("reward");
            await service.ShowAsync("reward");
            AdvertisingAccessDecision limit = service.CanShow("reward");

            Assert.That(cooldown.Allowed, Is.False);
            StringAssert.Contains("cooldown", cooldown.Reason);
            Assert.That(available.Allowed, Is.True);
            Assert.That(limit.Allowed, Is.False);
            StringAssert.Contains("session limit", limit.Reason);
        }

        [Test]
        public async Task DisplayOperations_WhenRemoved_HideAndRecoverRequestedVisibility()
        {
            var gateway = new OperationGateway();
            using AdvertisingService service = CreateService(gateway, Display());
            await service.InitializeAsync();

            AdvertisingOperationResult shown =
                await service.ShowDisplayAsync("banner");
            service.SetRemoved("banner", true);
            await WaitUntilAsync(() => gateway.HideCalls == 1);
            AdvertisingOperationResult blocked =
                await service.ShowDisplayAsync("banner");
            service.SetRemoved("banner", false);
            AdvertisingOperationResult restored =
                await service.ShowDisplayAsync("banner");
            AdvertisingOperationResult destroyed =
                await service.DestroyDisplayAsync("banner");

            Assert.That(shown.Succeeded, Is.True);
            Assert.That(blocked.Status, Is.EqualTo(AdvertisingOperationStatus.Skipped));
            Assert.That(restored.Succeeded, Is.True);
            Assert.That(destroyed.Succeeded, Is.True);
            Assert.That(service.IsRemoved("banner"), Is.False);
            Assert.That(gateway.DestroyCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task AccessPolicy_WhenVisibleDisplayBecomesBlocked_HidesDisplay()
        {
            var gateway = new OperationGateway();
            var policy = new OperationAccessPolicy();
            using AdvertisingService service = CreateService(gateway, Display(), policy);
            await service.InitializeAsync();
            await service.ShowDisplayAsync("banner");

            policy.IsAllowed = false;
            policy.NotifyChanged();
            await WaitUntilAsync(() => gateway.HideCalls == 1);

            AdvertisingOperationResult blocked =
                await service.ShowDisplayAsync("banner");
            Assert.That(blocked.Status, Is.EqualTo(AdvertisingOperationStatus.Skipped));
        }

        [Test]
        public async Task AccessPolicy_WhenPolicyThrows_BlocksInsteadOfFailingCaller()
        {
            var gateway = new OperationGateway();
            var policy = new OperationAccessPolicy { ThrowOnEvaluate = true };
            using AdvertisingService service = CreateService(gateway, Display(), policy);
            await service.InitializeAsync();

            AdvertisingAccessDecision decision = service.CanShow("banner");
            AdvertisingOperationResult preload = await service.PreloadAsync("banner");
            AdvertisingOperationResult display = await service.ShowDisplayAsync("banner");

            Assert.That(decision.Allowed, Is.False);
            Assert.That(preload.Status, Is.Not.EqualTo(AdvertisingOperationStatus.Completed));
            Assert.That(display.Status, Is.EqualTo(AdvertisingOperationStatus.Skipped));
        }

        [Test]
        public async Task AccessPolicy_WhenPolicyThrows_ReportsFailureOncePerPlacement()
        {
            var gateway = new OperationGateway();
            var policy = new OperationAccessPolicy { ThrowOnEvaluate = true };
            using AdvertisingService service = CreateService(gateway, Display(), policy);
            var failures = new List<AdvertisingFailure>();
            service.FailureReported += failures.Add;
            await service.InitializeAsync();

            service.CanShow("banner");
            service.CanShow("banner");
            await service.PreloadAsync("banner");

            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0].Stage, Is.EqualTo(AdvertisingFailureStage.Policy));
            Assert.That(failures[0].PlacementId, Is.EqualTo("banner"));
            Assert.That(failures[0].Message, Is.EqualTo("test policy failure"));
        }

        [Test]
        public async Task AccessPolicy_WhenPolicyRecoversAndThrowsAgain_ReportsFailureAgain()
        {
            var gateway = new OperationGateway();
            var policy = new OperationAccessPolicy { ThrowOnEvaluate = true };
            using AdvertisingService service = CreateService(gateway, Display(), policy);
            int failureCount = 0;
            service.FailureReported += _ => failureCount++;
            await service.InitializeAsync();

            service.CanShow("banner");
            policy.ThrowOnEvaluate = false;
            service.CanShow("banner");
            policy.ThrowOnEvaluate = true;
            service.CanShow("banner");

            Assert.That(failureCount, Is.EqualTo(2));
        }

        [Test]
        public async Task UpdateNativeOverlayAsync_WhenNativePlacement_ForwardsLayout()
        {
            var gateway = new OperationGateway();
            using AdvertisingService service = CreateService(gateway, Display("native-slot", "native"));
            await service.InitializeAsync();

            AdvertisingOperationResult result =
                await service.UpdateNativeOverlayAsync(
                    new AdvertisingNativeOverlayRequest(
                        "native-slot",
                        new AdvertisingNativeOverlayRect(
                            0.1f,
                            0.2f,
                            0.3f,
                            0.4f)));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(gateway.NativeUpdateCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ShowAsync_WhenPresentationCleanupFails_ReturnsFailure()
        {
            var gateway = new OperationGateway();
            var guard = new OperationPresentationGuard
            {
                ThrowOnRelease = true,
            };
            using AdvertisingService service = CreateService(gateway, Rewarded(), presentationGuard: guard);
            await service.InitializeAsync();

            AdvertisingShowResult result = await service.ShowAsync("reward");

            Assert.That(result.Status, Is.EqualTo(AdvertisingShowStatus.Failed));
            StringAssert.Contains("cleanup failed", result.Message);
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ShowAsync_WhenRewardEarnedAndLeaseReleaseFails_PreservesReward()
        {
            var gateway = new OperationGateway { ShowStatus = AdvertisingShowStatus.RewardEarned };
            var guard = new OperationPresentationGuard { ThrowOnRelease = true };
            using AdvertisingService service = CreateService(gateway, Rewarded(), presentationGuard: guard);
            await service.InitializeAsync();

            AdvertisingShowResult result = await service.ShowAsync("reward");

            Assert.That(result.RewardEarned, Is.True);
            StringAssert.Contains("cleanup failed", result.Message);
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ShowAsync_WhenPolicyChangesDuringLeaseAcquisition_DoesNotPresent()
        {
            var gateway = new OperationGateway();
            var policy = new OperationAccessPolicy();
            var guard = new OperationPresentationGuard { OnAcquire = () => policy.IsAllowed = false };
            using AdvertisingService service = CreateService(gateway, Rewarded(), policy, guard);
            await service.InitializeAsync();

            AdvertisingShowResult result = await service.ShowAsync("reward");

            Assert.That(result.Status, Is.EqualTo(AdvertisingShowStatus.Skipped));
            Assert.That(gateway.ShowCalls, Is.Zero);
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task ShowAsync_WhenRemovedDuringLeaseAcquisition_DoesNotPresent()
        {
            var gateway = new OperationGateway();
            var guard = new OperationPresentationGuard();
            using AdvertisingService service = CreateService(gateway, Rewarded(), presentationGuard: guard);
            guard.OnAcquire = () => service.SetRemoved("reward", true);
            await service.InitializeAsync();

            AdvertisingShowResult result = await service.ShowAsync("reward");

            Assert.That(result.Status, Is.EqualTo(AdvertisingShowStatus.Skipped));
            Assert.That(gateway.ShowCalls, Is.Zero);
            Assert.That(guard.ReleaseCalls, Is.EqualTo(1));
        }

        private static AdvertisingService CreateService(
            OperationGateway gateway,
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
                clock ?? new OperationClock());
        }

        private static AdvertisingPlacementDefinition Rewarded(
            TimeSpan? minimumInterval = null,
            int maxShowsPerSession = 0)
        {
            return new AdvertisingPlacementDefinition(
                "reward",
                "rewarded",
                AdvertisingBehavior.Rewarded,
                false,
                minimumInterval ?? TimeSpan.Zero,
                maxShowsPerSession);
        }

        private static AdvertisingPlacementDefinition Fullscreen()
        {
            return new AdvertisingPlacementDefinition(
                "interstitial",
                "interstitial",
                AdvertisingBehavior.Fullscreen,
                false,
                TimeSpan.Zero,
                0);
        }

        private static AdvertisingPlacementDefinition Display(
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

        private static async Task WaitUntilAsync(Func<bool> predicate)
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

        private sealed class OperationGateway :
            IAdvertisingGateway,
            IAdvertisingNativeOverlayGateway
        {
            private readonly TaskCompletionSource<AdvertisingShowStatus>
                _showCompletion =
                    new TaskCompletionSource<AdvertisingShowStatus>(TaskCreationOptions.RunContinuationsAsynchronously);

            private AdvertisingPlacementDefinition _placement;

            public bool HoldShow { get; set; }
            public AdvertisingShowStatus ShowStatus { get; set; } =
                AdvertisingShowStatus.Completed;
            public int ShowCalls { get; private set; }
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

            public Task InitializeAsync(
                IReadOnlyList<AdvertisingPlacementDefinition> placements,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _placement = placements[0];
                Publish(AdvertisingAvailability.Ready, false);
                return Task.CompletedTask;
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Publish(AdvertisingAvailability.Ready, false);
                return Task.FromResult(Completed(placementId));
            }

            public async Task<AdvertisingShowResult> ShowAsync(
                AdvertisingShowRequest request,
                CancellationToken cancellationToken = default)
            {
                ShowCalls++;
                Publish(AdvertisingAvailability.Showing, false);
                AdvertisingShowStatus status = ShowStatus;
                if (HoldShow)
                {
                    using (cancellationToken.Register(() => _showCompletion.TrySetCanceled()))
                    {
                        status = await _showCompletion.Task;
                    }
                }

                Publish(AdvertisingAvailability.Ready, false);
                return new AdvertisingShowResult(request.RequestId, request.PlacementId, status);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!visible)
                {
                    HideCalls++;
                }

                Publish(AdvertisingAvailability.Ready, visible);
                return Task.FromResult(Completed(placementId));
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DestroyCalls++;
                Publish(AdvertisingAvailability.Unknown, false);
                return Task.FromResult(Completed(placementId));
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                NativeUpdateCalls++;
                return Task.FromResult(Completed(request.PlacementId));
            }

            public void CompleteShow(AdvertisingShowStatus status)
            {
                _showCompletion.TrySetResult(status);
            }

            public void Dispose()
            {
                Changed = null;
            }

            private AdvertisingOperationResult Completed(string placementId)
            {
                return new AdvertisingOperationResult(placementId, AdvertisingOperationStatus.Completed);
            }

            private void Publish(AdvertisingAvailability availability, bool isVisible)
            {
                Current = new AdvertisingGatewaySnapshot(
                    true,
                    false,
                    AdvertisingConsentStatus.NotRequired,
                    true,
                    new[]
                    {
                        new AdvertisingPlacementSnapshot(
                            _placement.Id,
                            _placement.FormatKey,
                            _placement.Behavior,
                            availability,
                            isVisible),
                    });
                Changed?.Invoke(Current);
            }
        }

        private sealed class OperationClock : IAdvertisingClock
        {
            public double ElapsedSeconds { get; set; }
        }

        private sealed class OperationPresentationGuard :
            IAdvertisingPresentationGuard,
            IAdvertisingPresentationLease
        {
            public int AcquireCalls { get; private set; }
            public int ReleaseCalls { get; private set; }
            public bool ThrowOnRelease { get; set; }
            public Action OnAcquire { get; set; }

            public Task<IAdvertisingPresentationLease> AcquireAsync(
                string placementId,
                AdvertisingBehavior behavior,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AcquireCalls++;
                OnAcquire?.Invoke();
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

        private sealed class OperationAccessPolicy :
            IAdvertisingAccessPolicy,
            IAdvertisingOperationAccessPolicy,
            IAdvertisingAccessPolicyChangeSource
        {
            public bool IsAllowed { get; set; } = true;

            public bool ThrowOnEvaluate { get; set; }

            public event Action Changed;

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
                Changed?.Invoke();
            }

            public void Dispose()
            {
                Changed = null;
            }

            private AdvertisingAccessDecision Decision()
            {
                if (ThrowOnEvaluate)
                {
                    throw new InvalidOperationException("test policy failure");
                }

                return IsAllowed
                    ? AdvertisingAccessDecision.Allow()
                    : AdvertisingAccessDecision.Block("test policy blocked");
            }
        }
    }
}
