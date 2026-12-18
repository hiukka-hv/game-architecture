using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using Game.Rewards;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests.Rewards
{
    public sealed class RewardClaimsTests
    {
        private IApplication _application;
        private GamePlayerProgressService _progress;
        private RewardService _rewards;
        private Wallet _wallet;
        private Presentation _presentation;

        private async Task OpenAsync()
        {
            var builder = new ApplicationBuilder();
            var serializer = new RewardServiceTests.Serializer();
            builder.Services.AddSingleton<ISaveStorage>(new RewardServiceTests.MemoryStorage());
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            var catalog = new GamePlayerProgressCatalog(serializer, 64 * 1024);
            new RewardsProgressContributor().RegisterDefinitions(catalog);
            _progress = new GamePlayerProgressService(catalog,
                _application.Services.GetRequiredService<IVersionedSaveService>());
            await _progress.OpenAsync(new PlayerProgressProfile("environment", "local", "guest",
                PlayerProgressProfileKind.Guest), true);
            _rewards = new RewardService(_progress, new IRewardHandler[]
            {
                new CurrencyRewardHandler(new[] { "coin" }), new BoosterHandler()
            }, Array.Empty<IRewardGrantObserver>());
            _wallet = new Wallet(_progress);
            _presentation = new Presentation();
        }

        [TearDown]
        public void TearDown() => _application?.Dispose();

        [Test]
        public async Task Claim_PaysOnceByIdAndPresentsWhatWasPaid()
        {
            await OpenAsync();
            var claims = new RewardClaims(_rewards, _presentation);
            var claim = new RewardClaim(new[] { new RewardItem("coin", 50) }, RewardSource.Gift, "gift_1");

            RewardClaimResult first = await claims.ClaimAsync(claim);
            RewardClaimResult second = await claims.ClaimAsync(claim);

            Assert.That(first.Outcome, Is.EqualTo(RewardClaimOutcome.Claimed));
            Assert.That(second.Outcome, Is.EqualTo(RewardClaimOutcome.AlreadyClaimed));
            Assert.That(claims.WasClaimed("gift_1"), Is.True);
            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(50));
            Assert.That(_presentation.Presented, Is.EqualTo(new[] { "coin:50" }));
            Assert.That(_presentation.Held, Is.Zero);
        }

        [Test]
        public async Task Claim_ReturnsWhileTheFlightPlays_AndCancellingShowsTheRealBalance()
        {
            await OpenAsync();
            _presentation.Block = true;
            var claims = new RewardClaims(_rewards, _presentation);
            using var screen = new CancellationTokenSource();

            Task<RewardClaimResult> claim = claims.ClaimAsync(
                new RewardClaim(new[] { new RewardItem("coin", 40) }, RewardSource.Gift), screen.Token);
            RewardClaimResult result = await claim;

            Assert.That(result.Outcome, Is.EqualTo(RewardClaimOutcome.Claimed));
            Assert.That(_presentation.Held, Is.EqualTo(40));
            screen.Cancel();
            Assert.That(_presentation.Held, Is.Zero);
        }

        [Test]
        public async Task ClaimAndPresent_WaitsForTheFlightAfterSavingTheReward()
        {
            await OpenAsync();
            _presentation.FlightFinished = new UniTaskCompletionSource();
            var claims = new RewardClaims(_rewards, _presentation);
            var reward = new RewardClaim(new[] { new RewardItem("coin", 25) }, RewardSource.Gift);

            Task<RewardClaimResult> claim = claims.ClaimAndPresentAsync(reward);
            await _presentation.FlightStarted.Task;

            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(25));
            Assert.That(claim.IsCompleted, Is.False);
            _presentation.FlightFinished.TrySetResult();
            Assert.That((await claim).Outcome, Is.EqualTo(RewardClaimOutcome.Claimed));
            Assert.That(_presentation.Held, Is.Zero);
        }

        [Test]
        public async Task Claim_WithoutAnIdPaysEveryTime()
        {
            await OpenAsync();
            var claims = new RewardClaims(_rewards);
            var claim = new RewardClaim(new[] { new RewardItem("coin", 5) }, RewardSource.Gift);

            await claims.ClaimAsync(claim);
            await claims.ClaimAsync(claim);

            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(10));
        }

        [Test]
        public async Task Claim_WithAnAdBonusAndNoRewardedAds_IsDeclinedAndPaysNothing()
        {
            await OpenAsync();
            var claims = new RewardClaims(_rewards, _presentation);
            var claim = new RewardClaim(new[] { new RewardItem("coin", 20) }, RewardSource.Gift, "gift_ad",
                adBonus: new RewardAdBonus("rewarded_gift", 3));

            RewardClaimResult result = await claims.ClaimAsync(claim);

            Assert.That(result.Outcome, Is.EqualTo(RewardClaimOutcome.Declined));
            Assert.That(_wallet.BalanceOf("coin"), Is.Zero);
            Assert.That(claims.WasClaimed("gift_ad"), Is.False);
            Assert.That(_presentation.Presented, Is.Empty);
        }

        [Test]
        public void AdBonus_MultipliesEveryPaidItem()
        {
            var claim = new RewardClaim(new[] { new RewardItem("coin", 20), new RewardItem("booster_hint", 1) },
                RewardSource.Gift, adBonus: new RewardAdBonus("rewarded_gift", 3));

            Assert.That(claim.PaidItems.Select(item => item.Amount), Is.EqualTo(new long[] { 60, 3 }));
        }

        [Test]
        public async Task Claim_WhenTheSaveFails_ReportsFailedAndReleasesTheHeldAmount()
        {
            await OpenAsync();
            var claims = new RewardClaims(_rewards, _presentation);
            var claim = new RewardClaim(new[] { new RewardItem("unknown_kind", 1) }, RewardSource.Gift);

            RewardClaimResult result = await claims.ClaimAsync(claim);

            Assert.That(result.Outcome, Is.EqualTo(RewardClaimOutcome.Failed));
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(_presentation.Presented, Is.Empty);
            Assert.That(_presentation.Held, Is.Zero);
        }

        [Test]
        public async Task Balances_ReadCurrenciesFromTheWalletAndOtherKindsFromTheirHandler()
        {
            await OpenAsync();
            var balances = new RewardBalances(_wallet, _progress, new IRewardHandler[] { new BoosterHandler() },
                new[] { "coin" });
            int changes = 0;
            balances.Changed += () => changes++;

            await _rewards.GrantAsync(new RewardGrant("g", RewardSource.Gift,
                new[] { new RewardItem("coin", 7), new RewardItem("booster_hint", 2) }));

            Assert.That(balances.BalanceOf("coin"), Is.EqualTo(7));
            Assert.That(balances.BalanceOf("booster_hint"), Is.EqualTo(2));
            Assert.That(balances.BalanceOf("nothing"), Is.Zero);
            Assert.That(changes, Is.GreaterThan(0));
        }

        [Test]
        public void FlyLook_TakesTheRequestThenTheKindThenTheDefault()
        {
            var config = ScriptableObject.CreateInstance<RewardsConfig>();
            try
            {
                RewardPresentationSettings settings = config.Presentation;
                settings.Fly.startSound = "default_start";
                settings.Fly.landSound = "default_land";
                // The inspector list, filled as a game would in its config asset.
                ((List<RewardKindPresentation>)settings.Kinds).Add(new RewardKindPresentation
                {
                    kind = "coin", style = "burst",
                    fly = new RewardFlyOverride { landSound = "coin_land", maxIcons = 4 }
                });

                RewardFlyLook look = settings.FlyLookOf("coin", new RewardFlyOverride { startSound = "chest" });

                Assert.That(look.StartSound, Is.EqualTo("chest"));
                Assert.That(look.LandSound, Is.EqualTo("coin_land"));
                Assert.That(look.MaxIcons, Is.EqualTo(4));
                Assert.That(settings.FlyLookOf("gem", null).LandSound, Is.EqualTo("default_land"));
                Assert.That(settings.StyleOf("coin", null), Is.EqualTo("burst"));
                Assert.That(settings.StyleOf("coin", "fly"), Is.EqualTo("fly"));
                Assert.That(settings.StyleOf("gem", null), Is.EqualTo(settings.DefaultStyle));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        // Stores boosters in the wallet under a private key and reads them back as their own kind.
        private sealed class BoosterHandler : IRewardHandler, IRewardKindSource, IRewardBalanceSource
        {
            public IEnumerable<string> Kinds => new[] { "booster_hint" };

            public bool CanHandle(string kind) => kind.StartsWith("booster_", StringComparison.Ordinal);

            public void Apply(PlayerProgressDraft draft, RewardItem item)
            {
                WalletData wallet = RewardsProgress.WalletOf(draft);
                wallet.Add("_" + item.Kind, item.Amount);
                draft.Set(RewardsProgress.Wallet, wallet);
            }

            public long BalanceOf(PlayerProgressSession progress, string kind) =>
                progress.Read(RewardsProgress.Wallet).BalanceOf("_" + kind);
        }

        // Counts what is held back from the counters and what is shown.
        private sealed class Presentation : IRewardPresentationService
        {
            public long Held { get; private set; }
            public bool Block { get; set; }
            public UniTaskCompletionSource FlightStarted { get; } = new UniTaskCompletionSource();
            public UniTaskCompletionSource FlightFinished { get; set; }
            public List<string> Presented { get; } = new List<string>();

            public RewardReservation Reserve(IEnumerable<RewardItem> items)
            {
                RewardItem[] held = items.ToArray();
                Held += held.Sum(item => item.Amount);
                return new RewardReservation(held, reservation => Held -= reservation.Items.Sum(item => item.Amount));
            }

            public async UniTask PresentAsync(RewardPresentationRequest request, CancellationToken cancellationToken)
            {
                Presented.AddRange(request.Items.Select(item => $"{item.Kind}:{item.Amount}"));
                FlightStarted.TrySetResult();
                if (FlightFinished != null)
                {
                    await FlightFinished.Task;
                }

                if (Block)
                {
                    await UniTask.Never(cancellationToken);
                }

                request.Reservation?.Dispose();
            }
        }
    }
}
