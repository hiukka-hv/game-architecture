using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using Game.Gameplay;
using Game.Mission;
using Game.Persistent;
using Game.PlayerProgress.Tests;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;

namespace Game.Tests.Mission
{
    public sealed class MissionRewardedAdClaimServiceTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;

        [SetUp]
        public async Task SetUp()
        {
            _context = await MissionProgressFixture.CreateAsync();
            await _context.SeedMissionAsync(3);
        }

        [TearDown]
        public async Task TearDown()
        {
            await _context.DisposeAsync();
        }

        [Test]
        public async Task ClaimAsync_WhenRewardIsEarned_CommitsExactlyOnceAndReopens()
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService();
            MissionRewardedAdClaimService claims = CreateService(advertising);
            Assert.That((await claims.ClaimAsync(Result())).CoinBalance, Is.EqualTo(25));
            Assert.That((await claims.ClaimAsync(Result())).Outcome,
                Is.EqualTo(MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That(advertising.ShowCalls, Is.EqualTo(1));
            Assert.That(_context.Save.WriteCount, Is.EqualTo(1));
            await _context.ReopenAsync();
            Assert.That((await CreateService(advertising).GetStateAsync(Result())).CoinBalance, Is.EqualTo(25));
        }

        [Test]
        public async Task ClaimAsync_WhenRewardedFormatIsRemoved_RewardsWithoutAnAd()
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService { AccessAllowed = false };
            var removal = new AdRemoval();
            removal.SetDebug("rewarded", true);
            MissionRewardClaimResult claim = await CreateService(advertising, removal).ClaimAsync(Result());
            Assert.That(claim.Outcome, Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Rewarded));
            Assert.That(claim.CoinBalance, Is.EqualTo(25));
            Assert.That(advertising.ShowCalls, Is.Zero);
        }

        [Test]
        public async Task ClaimAsync_WhenRequestsOverlap_ShowsAndCommitsOnce()
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService { HoldShow = true };
            MissionRewardedAdClaimService claims = CreateService(advertising);
            Task<MissionRewardClaimResult> first = claims.ClaimAsync(Result());
            await advertising.ShowStarted.Task;
            Task<MissionRewardClaimResult> second = claims.ClaimAsync(Result());
            Task<MissionRewardClaimResult> state = claims.GetStateAsync(Result());
            Assert.That(state.IsCompleted, Is.False);
            advertising.CompleteShow(AdvertisingShowStatus.RewardEarned);
            Assert.That((await first).Outcome, Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Rewarded));
            Assert.That((await second).Outcome, Is.EqualTo(MissionRewardClaimResult.OutcomeKind.AlreadyClaimed));
            Assert.That((await state).CoinBalance, Is.EqualTo(25));
            Assert.That(advertising.ShowCalls, Is.EqualTo(1));
            Assert.That(_context.Save.WriteCount, Is.EqualTo(1));
        }

        [TestCase(AdvertisingShowStatus.Completed, (int)MissionRewardClaimResult.OutcomeKind.NotEarned)]
        [TestCase(AdvertisingShowStatus.Skipped, (int)MissionRewardClaimResult.OutcomeKind.NotEarned)]
        [TestCase(AdvertisingShowStatus.NotReady, (int)MissionRewardClaimResult.OutcomeKind.Unavailable)]
        [TestCase(AdvertisingShowStatus.Failed, (int)MissionRewardClaimResult.OutcomeKind.Failed)]
        public async Task ClaimAsync_WhenNotEarned_DoesNotWrite(AdvertisingShowStatus status, int expected)
        {
            MissionRewardClaimResult result = await CreateService(
                new RecordingAdvertisingService { ShowStatus = status }).ClaimAsync(Result());
            Assert.That((int)result.Outcome, Is.EqualTo(expected));
            Assert.That(result.CoinBalance, Is.Zero);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task ClaimAsync_WhenBlocked_DoesNotShow()
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService { AccessAllowed = false };
            Assert.That((await CreateService(advertising).ClaimAsync(Result())).Outcome,
                Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Unavailable));
            Assert.That(advertising.ShowCalls, Is.Zero);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task ClaimAsync_WhenCancelledBeforeStart_DoesNotShow()
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                try
                {
                    await CreateService(advertising).ClaimAsync(Result(), cancellation.Token);
                    Assert.Fail("Cancelled claims must not start.");
                }
                catch (OperationCanceledException)
                {
                    Assert.That(advertising.ShowCalls, Is.Zero);
                }
            }
        }

        [Test]
        public async Task ClaimAsync_WhenCallerCancelsAndShutdownStarts_DrainsEarnedRewardToOriginalProfile()
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService { HoldShow = true };
            MissionRewardedAdClaimService claims = CreateService(advertising);
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task<MissionRewardClaimResult> claim = claims.ClaimAsync(Result(), cancellation.Token);
                await advertising.ShowStarted.Task;
                IDebugDataEditor editor = _context.Editors.Find(MissionProgressDefinitions.Results.Id);
                Assert.That(editor.Capabilities, Is.EqualTo(DebugDataCapabilities.ReadOnly));
                DebugDataSnapshot baseline = await editor.ReadAsync(default);
                try
                {
                    await editor.WriteAsync(baseline, baseline.WithValue("LastSequence", "0"), false, default);
                    Assert.Fail("Diagnostics must not invalidate a pending reward's mission.");
                }
                catch (InvalidOperationException)
                {
                    Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence,
                        Is.EqualTo(3));
                }
                cancellation.Cancel();
                Task shutdown = _context.Owner.ShutdownAsync().AsTask();
                Assert.That(shutdown.IsCompleted, Is.False);
                advertising.CompleteShow(AdvertisingShowStatus.RewardEarned);
                Assert.That((await claim).CoinBalance, Is.EqualTo(25));
                await shutdown;
            }
            await _context.ReopenAsync();
            Assert.That((await CreateService(new RecordingAdvertisingService()).GetStateAsync(Result())).CoinBalance,
                Is.EqualTo(25));
        }

        [Test]
        public async Task ClaimAsync_WhenSaveFails_DoesNotPublishReward()
        {
            _context.Save.FailWrites = true;
            try
            {
                await CreateService(new RecordingAdvertisingService()).ClaimAsync(Result());
                Assert.Fail("A failed durable reward must not report success.");
            }
            catch (IOException)
            {
                Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Rewards).CoinBalance, Is.Zero);
                Assert.That(_context.Save.WriteCount, Is.Zero);
            }
        }

        [TestCase(4L)]
        [TestCase(long.MaxValue)]
        public async Task Claim_WhenSequenceIsNotRecorded_DoesNotShowOrCommit(long sequence)
        {
            RecordingAdvertisingService advertising = new RecordingAdvertisingService();
            MissionRewardedAdClaimService claims = CreateService(advertising);
            MissionResult result = new MissionResult(sequence, MissionProgressFixture.CompletedMission(), 7f);
            Assert.That((await claims.GetStateAsync(result)).Outcome, Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Unavailable));
            Assert.That((await claims.ClaimAsync(result)).Outcome, Is.EqualTo(MissionRewardClaimResult.OutcomeKind.Unavailable));
            Assert.That(advertising.ShowCalls, Is.Zero);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        private MissionRewardedAdClaimService CreateService(RecordingAdvertisingService advertising)
        {
            return CreateService(advertising, new AdRemoval());
        }

        private MissionRewardedAdClaimService CreateService(RecordingAdvertisingService advertising, AdRemoval removal)
        {
            return new MissionRewardedAdClaimService(Rewarded(advertising, removal),
                new MissionRewardRepository(_context.Owner), "reward", 25);
        }

        /// <summary>Rewarded ads over the fake service, with one rewarded placement <c>reward</c>.</summary>
        internal static GameRewardedAds Rewarded(IAdvertisingService advertising, AdRemoval removal = null) =>
            new GameRewardedAds(advertising, new RewardCatalog(), removal ?? new AdRemoval());

        private sealed class RewardCatalog : IAdvertisingCatalog
        {
            public IReadOnlyList<AdvertisingPlacementDefinition> Placements { get; } = new[]
            {
                new AdvertisingPlacementDefinition("reward", "rewarded", AdvertisingBehavior.Rewarded, false,
                    TimeSpan.Zero, 0)
            };
        }

        private static MissionResult Result()
        {
            return new MissionResult(1, MissionProgressFixture.CompletedMission(), 7f);
        }

        private sealed class RecordingAdvertisingService :
            IAdvertisingService
        {
            private readonly TaskCompletionSource<AdvertisingShowStatus>
                _showCompletion =
                    new TaskCompletionSource<AdvertisingShowStatus>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            public bool AccessAllowed { get; set; } = true;
            public bool HoldShow { get; set; }
            public AdvertisingShowStatus ShowStatus { get; set; } =
                AdvertisingShowStatus.RewardEarned;
            public int ShowCalls { get; private set; }
            public TaskCompletionSource<bool> ShowStarted { get; } =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public AdvertisingServiceSnapshot Current => null;

            public event Action<AdvertisingServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingShowResult> ShowCompleted
            {
                add { }
                remove { }
            }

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
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public AdvertisingAccessDecision CanShow(string placementId)
            {
                return AccessAllowed
                    ? AdvertisingAccessDecision.Allow()
                    : AdvertisingAccessDecision.Block(
                        "test access blocked");
            }

            public bool IsRemoved(string placementId) => false;

            public void SetRemoved(string placementId, bool removed)
            {
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public async Task<AdvertisingShowResult> ShowAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ShowCalls++;
                ShowStarted.TrySetResult(true);
                AdvertisingShowStatus status = HoldShow
                    ? await _showCompletion.Task
                    : ShowStatus;
                return new AdvertisingShowResult(
                    "test-request",
                    placementId,
                    status,
                    status.ToString());
            }

            public Task<AdvertisingOperationResult> ShowDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(
                    request.PlacementId,
                    cancellationToken);
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public void CompleteShow(AdvertisingShowStatus status)
            {
                _showCompletion.TrySetResult(status);
            }

            private static Task<AdvertisingOperationResult> OperationAsync(
                string placementId,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(
                    new AdvertisingOperationResult(
                        placementId,
                        AdvertisingOperationStatus.Completed));
            }
        }

    }
}
