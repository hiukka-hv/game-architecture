using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Rewards;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Tests.Rewards
{
    public sealed class WalletBalancePresenterTests
    {
        private IApplication _application;
        private RewardService _rewards;
        private Wallet _wallet;

        // NUnit here runs no async SetUp, so every test opens the progress first.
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
            var progress = new GamePlayerProgressService(catalog,
                _application.Services.GetRequiredService<IVersionedSaveService>());
            await progress.OpenAsync(new PlayerProgressProfile("environment", "local", "guest",
                PlayerProgressProfileKind.Guest), true);
            _rewards = new RewardService(progress, new IRewardHandler[]
            {
                new CurrencyRewardHandler(new[] { "coin", "gem" })
            }, new IRewardGrantObserver[0]);
            _wallet = new Wallet(progress);
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
        }

        [Test]
        public async Task Initialize_ShowsTheBalanceOfItsCurrency()
        {
            await OpenAsync();
            await GrantAsync("first", "gem", 7);
            var view = new View("gem");

            new WalletBalancePresenter(view, _wallet).Initialize();

            Assert.That(view.Shown, Is.EqualTo(new long[] { 7 }));
        }

        [Test]
        public async Task BalanceChange_UpdatesTheViewUntilDisposed()
        {
            await OpenAsync();
            var view = new View("coin");
            var presenter = new WalletBalancePresenter(view, _wallet);
            presenter.Initialize();

            await GrantAsync("first", "coin", 30);
            long shownBeforeDispose = view.Shown[view.Shown.Count - 1];
            int countBeforeDispose = view.Shown.Count;
            presenter.Dispose();
            await GrantAsync("second", "coin", 5);

            Assert.That(view.Shown[0], Is.EqualTo(0));
            Assert.That(shownBeforeDispose, Is.EqualTo(30));
            Assert.That(view.Shown.Count, Is.EqualTo(countBeforeDispose));
        }

        [Test]
        public async Task RewardOnItsWay_IsHeldBackAndCountsUpAsItLands()
        {
            await OpenAsync();
            await GrantAsync("first", "coin", 10);
            var anchor = new UnityEngine.GameObject("Anchor", typeof(UnityEngine.RectTransform));
            try
            {
                var view = new View("coin") { Anchor = (UnityEngine.RectTransform)anchor.transform };
                var presenter = new WalletBalancePresenter(view, _wallet);
                presenter.Initialize();
                presenter.Activate();

                presenter.Hold(50);
                await GrantAsync("win", "coin", 50);
                presenter.Receive(20);
                presenter.Receive(30);

                Assert.That(presenter.Kind, Is.EqualTo("coin"));
                Assert.That(presenter.Anchor, Is.SameAs(anchor.transform));
                Assert.That(view.Shown, Is.EqualTo(new long[] { 10, 0, 10, 30, 60 }),
                    "Held before the save, then counted up as parts land.");
                presenter.Deactivate();
                Assert.That(presenter.Anchor, Is.Null, "An inactive counter is no target.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(anchor);
            }
        }

        [Test]
        public async Task UpcomingReward_LeavesTheNumberStill_ThenCountsUpAsItLands()
        {
            (View view, WalletBalancePresenter presenter) = await ShowAsync(3000);

            presenter.HoldUpcoming(600);
            await GrantAsync("pack", "coin", 600);
            presenter.Receive(200);
            presenter.Receive(400);

            Assert.That(view.Shown, Is.EqualTo(new long[] { 3000, 3000, 3000, 3200, 3600 }));
        }

        [Test]
        public async Task UpcomingReward_ThatNeverComes_LeavesTheNumberAndOtherRewardsAlone()
        {
            (View view, WalletBalancePresenter presenter) = await ShowAsync(3000);
            presenter.Hold(50);

            presenter.HoldUpcoming(600);
            presenter.ReleaseUpcoming(600);
            await GrantAsync("later", "coin", 10);

            Assert.That(view.Shown, Is.EqualTo(new long[] { 3000, 2950, 2950, 2950, 2960 }),
                "The win's 50 stay held; a later reward shows at once.");
        }

        private async Task<(View, WalletBalancePresenter)> ShowAsync(long coins)
        {
            await OpenAsync();
            await GrantAsync("start", "coin", coins);
            var view = new View("coin");
            var presenter = new WalletBalancePresenter(view, _wallet);
            presenter.Initialize();
            return (view, presenter);
        }

        private Task<bool> GrantAsync(string id, string currency, long amount) =>
            _rewards.GrantAsync(new RewardGrant(id, RewardSource.LevelWin, new[] { new RewardItem(currency, amount) }));

        private sealed class View : IWalletBalanceView
        {
            public View(string currency)
            {
                Currency = currency;
            }

            public string Currency { get; }

            public UnityEngine.RectTransform Anchor { get; set; }

            public List<long> Shown { get; } = new List<long>();

            public void ShowBalance(long amount)
            {
                Shown.Add(amount);
            }
        }
    }
}
