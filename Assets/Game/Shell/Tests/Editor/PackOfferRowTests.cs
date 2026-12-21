using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Shop;
using Game.Tests.Persistent.IAP;
using Game.Tests.Tracking;
using Game.Tracking;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    [Timeout(5000)]
    public sealed class PackOfferRowTests
    {
        private const string RowPath = "Assets/Game/Shell/Menu/Shop/Prefabs/ShopPackRow.prefab";

        private IAPPackTestWorld _world;
        private TrackingObserverTests.FakeAnalytics _analytics;
        private FakeIAPService _iap;
        private ShopPackView _view;
        private PackOfferRow _row;
        private int _bought;
        private int _soldOut;

        [TearDown]
        public void TearDown()
        {
            _row?.Stop();
            _world?.Dispose();
            if (_view != null)
            {
                UnityEngine.Object.DestroyImmediate(_view.gameObject);
            }
        }

        [Test]
        public async Task Purchase_Succeeded_RaisesBoughtAndReportsShowAndClick()
        {
            await CreateAsync("starter");
            _row.Start(CancellationToken.None);

            Tap();

            Assert.That(_iap.LastProductId, Is.EqualTo("starter"));
            Assert.That(_bought, Is.EqualTo(1));
            Assert.That(_row.IsPurchasing, Is.False);
            Assert.That(_analytics.Names, Is.EqualTo(new[] { "iap_show", "iap_click" }));
        }

        [Test]
        public async Task Purchase_Cancelled_DoesNotRaiseBoughtAndCanBeTriedAgain()
        {
            await CreateAsync("starter");
            _iap.Result = IAPPurchaseStatus.Cancelled;
            _row.Start(CancellationToken.None);

            Tap();
            Tap();

            Assert.That(_bought, Is.Zero);
            Assert.That(_iap.PurchaseCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Blocked_IgnoresTheTap()
        {
            await CreateAsync("starter");
            _row.Start(CancellationToken.None);
            _row.SetBlocked(true);

            Tap();

            Assert.That(_iap.PurchaseCount, Is.Zero);
        }

        [Test]
        public async Task PackBoughtElsewhere_RaisesSoldOut()
        {
            await CreateAsync("starter");
            _row.Start(CancellationToken.None);

            await _world.Processor().ProcessAsync(IAPPackTestWorld.Order("order-1", "starter"));

            Assert.That(_soldOut, Is.EqualTo(1));
            Assert.That(_row.Offer, Is.Null);
        }

        [Test]
        public async Task StartedOutOfSight_ReportsShowOnceWhenItShows()
        {
            await CreateAsync("starter");
            _row.Start(CancellationToken.None, false);
            Assert.That(_analytics.Names, Is.Empty);

            _row.TrackShown();
            _row.TrackShown();

            Assert.That(_analytics.Names, Is.EqualTo(new[] { "iap_show" }));
        }

        private async Task CreateAsync(string packId)
        {
            _bought = _soldOut = 0;
            _world = await IAPPackTestWorld.CreateAsync();
            _analytics = new TrackingObserverTests.FakeAnalytics();
            _iap = new FakeIAPService();
            _view = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RowPath))
                .GetComponent<ShopPackView>();
            var services = new PackOfferRow.Services(_iap, _world.Packs, new KeyLocalization(),
                new NoopLogService(), new IapPromotionTracking(_analytics));
            _row = new PackOfferRow(_view, _world.Catalog.FindById(packId), services, () => "offer", "buy_offer");
            _row.Bought += () => _bought++;
            _row.SoldOut += () => _soldOut++;
        }

        // Edit Mode does not run the row's OnEnable, so its Buy tap is raised at the view's event.
        private void Tap()
        {
            var tapped = (Action<string>)typeof(ShopPackView)
                .GetField(nameof(ShopPackView.PurchaseRequested), BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(_view);
            tapped(_view.PackId);
        }

        private sealed class FakeIAPService : IIAPService
        {
            public IAPServiceSnapshot Current { get; } = new IAPServiceSnapshot(IAPServiceState.Ready, new[]
            {
                new IAPProductSnapshot("starter", IAPProductType.Consumable, IAPProductAvailability.Available,
                    "Starter", "Starter", "$2.99", 2.99m, "USD")
            }, true, 0, string.Empty);

            public IAPPurchaseStatus Result { get; set; } = IAPPurchaseStatus.Succeeded;
            public int PurchaseCount { get; private set; }
            public string LastProductId { get; private set; }

            public event Action<IAPServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<IAPPurchaseResult> PurchaseCompleted
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task<IAPPurchaseResult> PurchaseAsync(string productId,
                CancellationToken cancellationToken = default)
            {
                PurchaseCount++;
                LastProductId = productId;
                return Task.FromResult(new IAPPurchaseResult(Result, productId, "order-1"));
            }

            public Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(new IAPRestoreResult(true));

            public Task RetryPendingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class KeyLocalization : ILocalizationService
        {
            public string CurrentLocale => "en";
            public string FallbackLocale => "en";
            public System.Collections.Generic.IReadOnlyList<string> AvailableLocales => new[] { "en" };

            public event Action<string> LocaleChanged
            {
                add { }
                remove { }
            }

            public void SetLocale(string locale)
            {
            }

            public bool TryGet(string key, out string value)
            {
                value = null;
                return false;
            }

            public string Get(string key, string fallback = null) => fallback ?? key;

            public string Format(string key, params object[] arguments) => key;
        }

        private sealed class NoopLogService : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => false;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
            }
        }
    }
}
