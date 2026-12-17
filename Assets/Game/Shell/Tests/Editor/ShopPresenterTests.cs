using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Shop;
using Game.Tests.Tracking;
using Game.Tracking;
using Game.Tests.Persistent.IAP;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests
{
    [Timeout(5000)]
    public sealed class ShopPresenterTests
    {
        private IAPPackTestWorld _world;
        private ShopPresenter _presenter;

        [TearDown]
        public void TearDown()
        {
            _presenter?.Dispose();
            _presenter = null;
            _world?.Dispose();
            _world = null;
        }

        [Test]
        public async Task Activate_WhenUninitialized_InitializesAndRetriesPending()
        {
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Uninitialized, false, false));
            RecordingShopView view = await ShowAsync(iap);

            await WaitUntilAsync(() => iap.RetryPendingCount == 1 && view.Status == "Shop ready");

            Assert.That(iap.InitializeCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Activate_ShowsEveryPackWithItsStorePriceAndRewards()
        {
            RecordingShopView view =
                await ShowAsync(new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true)));

            Assert.That(view.Packs.Select(pack => pack.PackId),
                Is.EqualTo(new[] { "coins_small", "starter", "coins_large" }));
            ShopPackItem starter = view.Pack("starter");
            Assert.That(starter.Title, Is.EqualTo("Starter"));
            Assert.That(starter.Price, Is.EqualTo("$2.99"));
            Assert.That(starter.Rewards, Is.EqualTo("300 coin + 5 gem"));
            Assert.That(starter.OriginalPrice, Is.Null);
            Assert.That(starter.IsInteractable, Is.True);
        }

        [Test]
        public async Task Activate_LeavesOutPacksNotSoldInTheShop()
        {
            _world = await IAPPackTestWorld.CreateAsync();
            _world.Catalog.FindById("starter").SoldInShop = false;

            RecordingShopView view = Show(new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true)));

            Assert.That(view.Packs.Select(pack => pack.PackId), Is.EqualTo(new[] { "coins_small", "coins_large" }));
        }

        [Test]
        public async Task Activate_WhenTheStoreHasNotListedAProduct_ShowsItUnavailable()
        {
            RecordingShopView view =
                await ShowAsync(new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, false)));

            Assert.That(view.Pack("starter").Price, Is.EqualTo("Price unavailable"));
            Assert.That(view.Pack("starter").IsInteractable, Is.False);
        }

        [Test]
        public async Task Tracking_SendsShowWhenOpenedAndClickPerPurchaseTap()
        {
            var analytics = new TrackingObserverTests.FakeAnalytics();
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            _world = await IAPPackTestWorld.CreateAsync();
            RecordingShopView view = Show(iap, tracking: new IapPromotionTracking(analytics));

            view.RequestPurchase("coins_small");
            await WaitUntilAsync(() => iap.PurchaseCount == 1);

            Assert.That(analytics.Names, Is.EqualTo(new[] { "iap_show", "iap_click" }));
            Assert.That(analytics.Events[1].Properties["pack_name"],
                Is.EqualTo(UnityArchitect.Systems.Analytics.AnalyticsValue.FromString("coins_small")));
        }

        [Test]
        public async Task Tracking_ReportsThePlacementTheShopOpenedFrom()
        {
            var analytics = new TrackingObserverTests.FakeAnalytics();
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            _world = await IAPPackTestWorld.CreateAsync();
            var view = new RecordingShopView();
            _presenter = new ShopPresenter(view, iap, _world.Packs, new FixedLocalizationService(),
                new RecordingPopupService(), new NoopLogService(), null, new IapPromotionTracking(analytics),
                () => "coin_plus", null);
            _presenter.Initialize();
            _presenter.Activate();

            Assert.That(analytics.Events[0].Properties["placement"],
                Is.EqualTo(UnityArchitect.Systems.Analytics.AnalyticsValue.FromString("coin_plus")));
        }

        [Test]
        public async Task Activate_DrawsEachRewardWithItsIconAndCurrencyFlag()
        {
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            _world = await IAPPackTestWorld.CreateAsync();
            var config = UnityEngine.ScriptableObject.CreateInstance<Game.Rewards.RewardsConfig>();
            var gemIcon = UnityEngine.Sprite.Create(UnityEngine.Texture2D.whiteTexture,
                new UnityEngine.Rect(0, 0, 4, 4), UnityEngine.Vector2.zero);
            var view = new RecordingShopView();
            try
            {
                _presenter = new ShopPresenter(view, iap, _world.Packs, new FixedLocalizationService(),
                    new RecordingPopupService(), new NoopLogService(), config, null, () => "shop",
                    new Game.Rewards.RewardIcons(config, new[] { new IconSource("gem", gemIcon) }));
                _presenter.Initialize();
                _presenter.Activate();

                ShopRewardItem[] rewards = view.Pack("starter").RewardItems.ToArray();
                Assert.That(rewards.Select(reward => reward.Kind), Is.EqualTo(new[] { "coin", "gem" }));
                Assert.That(rewards.Select(reward => reward.IsCurrency), Is.EqualTo(new[] { true, false }));
                Assert.That(rewards[1].Icon, Is.SameAs(gemIcon));
                Assert.That(ShopRewardView.AmountText(rewards[0], 0), Is.EqualTo("300"));
                Assert.That(ShopRewardView.AmountText(rewards[1], 0), Is.EqualTo("x5"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gemIcon);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void RewardIcons_PrefersTheRewardsOwnIconOverItsKinds()
        {
            var kindIcon = UnityEngine.Sprite.Create(UnityEngine.Texture2D.whiteTexture,
                new UnityEngine.Rect(0, 0, 4, 4), UnityEngine.Vector2.zero);
            var chestIcon = UnityEngine.Sprite.Create(UnityEngine.Texture2D.whiteTexture,
                new UnityEngine.Rect(0, 0, 4, 4), UnityEngine.Vector2.zero);
            try
            {
                var icons = new Game.Rewards.RewardIcons(null, new[] { new IconSource("gem", kindIcon) });

                Assert.That(icons.IconOf(new Game.Rewards.RewardEntry("gem", 5, chestIcon)), Is.SameAs(chestIcon));
                Assert.That(icons.IconOf(new Game.Rewards.RewardEntry("gem", 5)), Is.SameAs(kindIcon));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(kindIcon);
                UnityEngine.Object.DestroyImmediate(chestIcon);
            }
        }

        [Test]
        public async Task Purchase_BuysThePackProductAndShowsItBusy()
        {
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            var completion = new TaskCompletionSource<IAPPurchaseResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            iap.PurchaseCompletion = completion;
            RecordingShopView view = await ShowAsync(iap);

            view.RequestPurchase("coins_small");
            await WaitUntilAsync(() => iap.PurchaseCount == 1);

            Assert.That(iap.LastProductId, Is.EqualTo("coins_small"));
            Assert.That(view.Pack("coins_small").IsBusy, Is.True);
            Assert.That(view.Packs.Any(pack => pack.IsInteractable), Is.False);
            Assert.That(view.Status, Is.EqualTo("Processing purchase..."));

            completion.SetResult(new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, "coins_small", "order-1"));
            await WaitUntilAsync(() => !view.Pack("coins_small").IsBusy);
            Assert.That(view.Status, Is.EqualTo("Purchase completed"));
        }

        [Test]
        public async Task Purchase_DuringASale_BuysTheSaleProductAndShowsTheFullPrice()
        {
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            _world = await IAPPackTestWorld.CreateAsync();
            _world.Clock.UtcNow = IAPPackTestWorld.SaleTime;
            RecordingShopView view = Show(iap);

            ShopPackItem large = view.Pack("coins_large");
            view.RequestPurchase("coins_large");
            await WaitUntilAsync(() => iap.PurchaseCount == 1);

            Assert.That(large.Price, Is.EqualTo("$3.99"));
            Assert.That(large.OriginalPrice, Is.EqualTo("$7.99"));
            Assert.That(large.SaleEnds, Is.EqualTo("Ends in 12h 00m"));
            Assert.That(iap.LastProductId, Is.EqualTo("coins_large_sale"));
        }

        [Test]
        public async Task PackBought_ALimitedPackLeavesTheList()
        {
            RecordingShopView view =
                await ShowAsync(new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true)));

            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "starter"));

            Assert.That(view.Packs.Select(pack => pack.PackId), Has.No.Member("starter"));
        }

        [Test]
        public async Task Restore_WhenStoreInitialized_DelegatesAndRestoresInteraction()
        {
            var iap = new RecordingIAPService(Snapshot(IAPServiceState.Degraded, false, false));
            RecordingShopView view = await ShowAsync(iap);
            Assert.That(view.RestoreInteractable, Is.True);

            view.RequestRestore();
            await WaitUntilAsync(() => iap.RestoreCount == 1 && !view.RestoreBusy);

            Assert.That(view.Status, Is.EqualTo("Restore requested"));
            Assert.That(view.RestoreInteractable, Is.True);
        }

        [Test]
        public async Task Close_WhenRequested_DismissesPopup()
        {
            var popups = new RecordingPopupService();
            RecordingShopView view =
                await ShowAsync(new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true)), popups);

            view.RequestClose();

            await WaitUntilAsync(() => popups.DismissCount == 1);
        }

        private async Task<RecordingShopView> ShowAsync(RecordingIAPService iap, RecordingPopupService popups = null)
        {
            _world = await IAPPackTestWorld.CreateAsync();
            return Show(iap, popups);
        }

        private RecordingShopView Show(RecordingIAPService iap, RecordingPopupService popups = null,
            IapPromotionTracking tracking = null)
        {
            var view = new RecordingShopView();
            _presenter = new ShopPresenter(view, iap, _world.Packs, new FixedLocalizationService(),
                popups ?? new RecordingPopupService(), new NoopLogService(), tracking: tracking);
            _presenter.Initialize();
            _presenter.Activate();
            return view;
        }

        private static IAPServiceSnapshot Snapshot(IAPServiceState state, bool canPurchase, bool productsListed)
        {
            return new IAPServiceSnapshot(state, new[]
            {
                Product("coins_small", "Coins Small", "$0.99", 0.99m, productsListed),
                Product("starter", "Starter", "$2.99", 2.99m, productsListed),
                Product("coins_large", "Coins Large", "$7.99", 7.99m, productsListed),
                Product("coins_large_sale", "Coins Large", "$3.99", 3.99m, productsListed),
            }, canPurchase, 0, string.Empty);
        }

        private static IAPProductSnapshot Product(string id, string title, string price, decimal amount,
            bool listed) => new IAPProductSnapshot(id, IAPProductType.Consumable,
            listed ? IAPProductAvailability.Available : IAPProductAvailability.Unknown, title, title, price, amount,
            "USD");

        private static async Task WaitUntilAsync(Func<bool> predicate)
        {
            for (int index = 0; index < 100 && !predicate(); index++)
            {
                await Task.Yield();
            }

            Assert.That(predicate(), Is.True);
        }

        private sealed class IconSource : Game.Rewards.IRewardHandler, Game.Rewards.IRewardIconSource
        {
            private readonly string _kind;
            private readonly UnityEngine.Sprite _icon;

            public IconSource(string kind, UnityEngine.Sprite icon)
            {
                _kind = kind;
                _icon = icon;
            }

            public bool CanHandle(string kind) => kind == _kind;

            public void Apply(UnityArchitect.Systems.PlayerProgress.PlayerProgressDraft draft,
                Game.Rewards.RewardItem item)
            {
            }

            public UnityEngine.Sprite IconOf(string kind) => kind == _kind ? _icon : null;
        }

        private sealed class RecordingShopView : IShopView
        {
            public event Action<string> PurchaseRequested;
            public event Action RestoreRequested;
            public event Action CloseRequested;

            public IReadOnlyList<ShopPackItem> Packs { get; private set; } = new ShopPackItem[0];
            public string Status { get; private set; }
            public bool RestoreBusy { get; private set; }
            public bool RestoreInteractable { get; private set; }

            public ShopPackItem Pack(string packId) => Packs.Single(pack => pack.PackId == packId);

            public void RequestPurchase(string packId) => PurchaseRequested?.Invoke(packId);

            public void RequestRestore() => RestoreRequested?.Invoke();

            public void RequestClose() => CloseRequested?.Invoke();

            public void SetPacks(IReadOnlyList<ShopPackItem> packs) => Packs = packs;

            public UnityEngine.RectTransform PackAnchor(string packId) => null;

            public void SetStatus(string value) => Status = value;

            public void SetRestoreBusy(bool isBusy) => RestoreBusy = isBusy;

            public void SetCloseBusy(bool isBusy)
            {
            }

            public void SetRestoreInteractable(bool isInteractable) => RestoreInteractable = isInteractable;

            public void SetCloseInteractable(bool isInteractable)
            {
            }
        }

        private sealed class RecordingIAPService : IIAPService
        {
            public IAPServiceSnapshot Current { get; private set; }
            public int InitializeCount { get; private set; }
            public int PurchaseCount { get; private set; }
            public int RestoreCount { get; private set; }
            public int RetryPendingCount { get; private set; }
            public string LastProductId { get; private set; }
            public TaskCompletionSource<IAPPurchaseResult>
                PurchaseCompletion { get; set; }

            public event Action<IAPServiceSnapshot> Changed;
            public event Action<IAPPurchaseResult> PurchaseCompleted;

            public RecordingIAPService(IAPServiceSnapshot current)
            {
                Current = current;
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                InitializeCount++;
                Current = Snapshot(IAPServiceState.Ready, true, true);
                Changed?.Invoke(Current);
                return Task.CompletedTask;
            }

            public async Task<IAPPurchaseResult> PurchaseAsync(
                string productId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PurchaseCount++;
                LastProductId = productId;
                IAPPurchaseResult result = PurchaseCompletion == null
                    ? new IAPPurchaseResult(
                        IAPPurchaseStatus.Succeeded,
                        productId,
                        "order-1")
                    : await PurchaseCompletion.Task;
                PurchaseCompleted?.Invoke(result);
                return result;
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RestoreCount++;
                return Task.FromResult(new IAPRestoreResult(true));
            }

            public Task RetryPendingAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RetryPendingCount++;
                return Task.CompletedTask;
            }
        }

        private sealed class FixedLocalizationService : ILocalizationService
        {
            private readonly Dictionary<string, string> _values =
                new Dictionary<string, string>
                {
                    ["ui.shop.status.ready"] = "Shop ready",
                    ["ui.shop.status.degraded"] =
                        "Shop available with limitations",
                    ["ui.shop.status.purchased"] = "Purchase completed",
                    ["ui.shop.status.purchasing"] =
                        "Processing purchase...",
                    ["ui.shop.status.restore_requested"] =
                        "Restore requested",
                    ["ui.shop.price.unavailable"] = "Price unavailable"
                };

            public string CurrentLocale => "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales =>
                new[] { "en" };

            public event Action<string> LocaleChanged
            {
                add { }
                remove { }
            }

            public void SetLocale(string locale)
            {
            }

            public bool TryGet(string key, out string value) =>
                _values.TryGetValue(key, out value);

            public string Get(string key, string fallback = null) =>
                _values.TryGetValue(key, out string value)
                    ? value
                    : fallback ?? key;

            public string Format(string key, params object[] arguments) =>
                string.Format(Get(key), arguments);
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
            public string CurrentRoute => "shop";
            public int Depth => 1;
            public int QueuedCount => 0;
            public bool IsNavigating => false;
            public int DismissCount { get; private set; }

            public event Action Changed
            {
                add { }
                remove { }
            }

            public Task PresentAsync(
                UINavigationRequest request,
                UIPopupPresentationMode mode =
                    UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                return DismissAsync(cancellationToken);
            }

            public Task<bool> DismissAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DismissCount++;
                return Task.FromResult(true);
            }

            public Task DismissAllAsync(
                bool clearQueue = true,
                CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public UINavigationSnapshot GetSnapshot() => default;
        }

        private sealed class NoopLogService : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }
    }
}
