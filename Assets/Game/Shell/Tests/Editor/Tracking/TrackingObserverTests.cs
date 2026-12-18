using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Rewards;
using Game.Tracking;
using NUnit.Framework;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.Tests.Tracking
{
    public sealed class TrackingObserverTests
    {
        [Test]
        public async Task Iap_TracksNewPurchasesWithTheirPrice_NotRestores()
        {
            var analytics = new FakeAnalytics();
            var iap = new FakeIap();
            var promotions = new IapPromotionTracking(analytics);
            var observer = new IapTrackingObserver(iap, analytics, promotions);
            await observer.InitializeAsync();

            promotions.TrackClick("home_shop", IapPromotionTracking.ShopShowType, "small_pack", "pack_small");
            iap.Complete(new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, "pack_small", "order_1"));
            iap.Complete(new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, "pack_small", "order_2", isRestored: true));
            await observer.ShutdownAsync();
            iap.Complete(new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, "pack_small", "order_3"));

            Assert.That(analytics.Names, Is.EqualTo(new[] { "iap_click", "iap_purchase" }),
                "restores and purchases after shutdown are not tracked");
            IReadOnlyDictionary<string, AnalyticsValue> purchase = analytics.Events[1].Properties;
            Assert.That(purchase["placement"], Is.EqualTo(AnalyticsValue.FromString("home_shop")));
            Assert.That(purchase["show_type"], Is.EqualTo(AnalyticsValue.FromString("shop")));
            Assert.That(purchase["pack_name"], Is.EqualTo(AnalyticsValue.FromString("small_pack")));
            Assert.That(purchase["price"], Is.EqualTo(AnalyticsValue.FromNumber((double)1.99m)));
            Assert.That(purchase.ContainsKey("currency"), Is.False, "USD prices send no currency");
        }

        [Test]
        public async Task Iap_WithPackFulfillments_TracksWhenThePackIsPaid_NotWhenTheStoreConfirms()
        {
            var analytics = new FakeAnalytics();
            var iap = new FakeIap();
            var fulfillments = new Game.Persistent.IAP.IAPPackFulfillments();
            var observer = new IapTrackingObserver(iap, analytics, null, fulfillments);
            await observer.InitializeAsync();

            iap.Complete(new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, "pack_small", "order_1"));
            typeof(Game.Persistent.IAP.IAPPackFulfillments)
                .GetMethod("Raise", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(fulfillments, new object[]
                {
                    new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, "pack_small", "order_2")
                });
            await observer.ShutdownAsync();

            Assert.That(analytics.Names, Is.EqualTo(new[] { "iap_purchase" }));
            Assert.That(analytics.Events[0].Properties["order_id"], Is.EqualTo(AnalyticsValue.FromString("order_2")));
        }

        [Test]
        public void IapPromotion_SendsPlacementShowTypeAndPack()
        {
            var analytics = new FakeAnalytics();
            var tracking = new IapPromotionTracking(analytics);

            tracking.TrackShow("home", IapPromotionTracking.ShopShowType);
            tracking.TrackShow("ingame_popup", IapPromotionTracking.PackShowType, "doublepack", "starterpack");
            tracking.TrackClick("level_fail", IapPromotionTracking.PackShowType, "starter");
            new IapPromotionTracking(null).TrackShow("home", IapPromotionTracking.ShopShowType);

            Assert.That(analytics.Names, Is.EqualTo(new[] { "iap_show", "iap_show", "iap_click" }));
            Assert.That(analytics.Events[0].Properties["pack_name"], Is.EqualTo(AnalyticsValue.FromString("null")));
            Assert.That(analytics.Events[1].Properties["pack_name"],
                Is.EqualTo(AnalyticsValue.FromString("doublepack,starterpack")));
            Assert.That(analytics.Events[2].Properties["placement"], Is.EqualTo(AnalyticsValue.FromString("level_fail")));
            Assert.That(analytics.Events[2].Properties["show_type"], Is.EqualTo(AnalyticsValue.FromString("pack")));
            Assert.That(analytics.Events[2].Properties["pack_name"], Is.EqualTo(AnalyticsValue.FromString("starter")));
        }

        [Test]
        public void IapPromotion_EarnPlacementIsWhereThePackIsBought_ElseWhereTheShopOpened()
        {
            var promotions = new IapPromotionTracking(new FakeAnalytics());

            promotions.TrackClick("coin_plus_home", IapPromotionTracking.ShopShowType, "coins", "coins_1", "shop");
            promotions.TrackClick("home_popup", IapPromotionTracking.PackShowType, "starter", "starter_1");

            Assert.That(promotions.EarnPlacementOf("coins_1"), Is.EqualTo("shop"));
            Assert.That(promotions.ClickPlacementOf("coins_1"), Is.EqualTo("coin_plus_home"));
            Assert.That(promotions.EarnPlacementOf("starter_1"), Is.EqualTo("home_popup"));
            Assert.That(promotions.EarnPlacementOf("unknown"), Is.Empty);
        }

        [Test]
        public void Feature_TracksOnlyTheListedFeaturesWithPlacementOpenIndexAndDuration()
        {
            var analytics = new FakeAnalytics();
            DateTime now = new DateTime(2026, 1, 1);
            var counts = new FeatureTracking(analytics, null, null, null);
            TrackingConfig config = FeatureConfig(("popup.settings", "settings"), ("popup.spin", "lucky_spin"));
            var observer = new FeatureTrackingObserver(new FakePopups(), analytics, () => now, counts, config);

            counts.SetOpenPlacement("settings", "home_icon");
            observer.OnRoutesChanged(new[] { "popup.settings" });
            now = now.AddSeconds(3);
            observer.OnRoutesChanged(new[] { "popup.settings", "popup.win" });
            observer.OnRoutesChanged(new[] { "popup.win" });
            observer.OnRoutesChanged(new[] { "popup.win", "popup.settings" });
            counts.TrackFirstShow("lucky_spin", "end_level_icon");
            counts.TrackFirstShow("lucky_spin", "end_level_icon");

            Assert.That(analytics.Names, Is.EqualTo(new[]
                { "feature_open", "feature_close", "feature_open", "feature_first_show" }));
            Assert.That(analytics.Events[0].Properties["feature_name"], Is.EqualTo(AnalyticsValue.FromString("settings")));
            Assert.That(analytics.Events[0].Properties["placement"], Is.EqualTo(AnalyticsValue.FromString("home_icon")));
            Assert.That(analytics.Events[1].Properties["open_index"], Is.EqualTo(AnalyticsValue.FromInteger(1)));
            Assert.That(analytics.Events[1].Properties["feature_duration"], Is.EqualTo(AnalyticsValue.FromInteger(3000)));
            Assert.That(analytics.Events[2].Properties["placement"], Is.EqualTo(AnalyticsValue.FromString("")));
            Assert.That(analytics.Events[2].Properties["open_index"], Is.EqualTo(AnalyticsValue.FromInteger(2)));
            Assert.That(analytics.Events[3].Properties["placement"],
                Is.EqualTo(AnalyticsValue.FromString("end_level_icon")));
            UnityEngine.Object.DestroyImmediate(config);
        }

        [Test]
        public void Feature_WithoutAConfigTracksNothing()
        {
            var analytics = new FakeAnalytics();
            var observer = new FeatureTrackingObserver(new FakePopups(), analytics);

            observer.OnRoutesChanged(new[] { "popup.settings" });
            observer.OnRoutesChanged(Array.Empty<string>());

            Assert.That(analytics.Names, Is.Empty);
        }

        [Test]
        public void AdPlacements_ReportTheTrackingPlacementOrTheAdPlacementId()
        {
            var placements = new AdTrackingPlacements();

            placements.Use("reward", "buy_booster");
            string set = placements.PlacementOf("reward");
            placements.Use("reward", null);

            Assert.That(set, Is.EqualTo("buy_booster"));
            Assert.That(placements.PlacementOf("reward"), Is.EqualTo("reward"));
            Assert.That(placements.PlacementOf("inter"), Is.EqualTo("inter"));
        }

        private static TrackingConfig FeatureConfig(params (string Route, string Name)[] features)
        {
            TrackingConfig config = ScriptableObject.CreateInstance<TrackingConfig>();
            var serialized = new UnityEditor.SerializedObject(config);
            UnityEditor.SerializedProperty list = serialized.FindProperty("features");
            list.arraySize = features.Length;
            for (int index = 0; index < features.Length; index++)
            {
                UnityEditor.SerializedProperty entry = list.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("route").stringValue = features[index].Route;
                entry.FindPropertyRelative("name").stringValue = features[index].Name;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        [TestCase("rewarded", "REWARDED")]
        [TestCase("interstitial", "INTER")]
        [TestCase("Banner", "BANNER")]
        [TestCase("app_open", "APP_OPEN")]
        public void Ads_ReportTheFormatInUpperCase(string formatKey, string expected)
        {
            Assert.That(AdTrackingObserver.FormatName(formatKey), Is.EqualTo(expected));
        }

        [Test]
        public async Task UserProperties_SendOnlyChangedValues()
        {
            var analytics = new FakeAnalytics();
            var source = new Source { Level = 1 };
            var observer = new UserPropertyTrackingObserver(analytics,
                new ITrackingUserPropertySource[] { new DebugUserPropertySource(true), source }, null);

            await observer.InitializeAsync();
            observer.Refresh();
            source.Level = 2;
            observer.Refresh();

            Assert.That(analytics.Properties, Is.EqualTo(new[] { "debug", "max_level", "max_level" }));
        }

        [Test]
        public void Rewards_TrackEarnAndSpendWithTypedResources()
        {
            var analytics = new FakeAnalytics();
            TrackingConfig config = ScriptableObject.CreateInstance<TrackingConfig>();
            typeof(TrackingConfig).GetField("resourceTypes", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(config, new List<TrackingConfig.ResourceTypeRule>
                    { new TrackingConfig.ResourceTypeRule("booster_", "booster") });
            var observer = new RewardAnalyticsObserver(analytics, new[] { "coin" }, config);

            observer.OnGranted(new RewardGrant("level_win_3", RewardSource.LevelWin,
                new[] { new RewardItem("coin", 30), new RewardItem("booster_shuffle", 1) }, "win_popup"));
            observer.OnSpent(new WalletSpend("coin", 10, SpendReason.Continue, "lose_popup"));

            Assert.That(analytics.Names, Is.EqualTo(new[] { "resource_earn", "resource_earn", "spend_resource" }));
            Assert.That(analytics.Events[0].Properties["resource_type"], Is.EqualTo(AnalyticsValue.FromString("currency")));
            Assert.That(analytics.Events[0].Properties["reason"], Is.EqualTo(AnalyticsValue.FromString("reward")));
            Assert.That(analytics.Events[1].Properties["resource_type"], Is.EqualTo(AnalyticsValue.FromString("booster")));
            Assert.That(analytics.Events[1].Properties["resource_name"], Is.EqualTo(AnalyticsValue.FromString("shuffle")));
            Assert.That(analytics.Events[2].Properties["resource_amount"], Is.EqualTo(AnalyticsValue.FromInteger(10)));
            Assert.That(analytics.Events[2].Properties["reason"], Is.EqualTo(AnalyticsValue.FromString("continue")));
            Assert.That(analytics.Events[2].Properties["placement"], Is.EqualTo(AnalyticsValue.FromString("lose_popup")));
        }

        private sealed class Source : ITrackingUserPropertySource
        {
            public int Level;

            public void Collect(IDictionary<string, AnalyticsValue> properties) =>
                properties["max_level"] = AnalyticsValue.FromInteger(Level);
        }

        internal sealed class FakeAnalytics : IAnalyticsService
        {
            public readonly List<(string Name, IReadOnlyDictionary<string, AnalyticsValue> Properties)> Events =
                new List<(string, IReadOnlyDictionary<string, AnalyticsValue>)>();

            public readonly List<string> Properties = new List<string>();

            public List<string> Names => Events.ConvertAll(e => e.Name);

            public AnalyticsServiceSnapshot Current => null;

            public event Action<AnalyticsServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public AnalyticsTrackResult Track(string eventName,
                IReadOnlyDictionary<string, AnalyticsValue> properties = null)
            {
                Events.Add((eventName, properties));
                return default;
            }

            public AnalyticsTrackResult Track(AnalyticsEventRequest request) => throw new NotSupportedException();

            public void SetDefaultProperties(IReadOnlyDictionary<string, AnalyticsValue> properties)
            {
            }

            public void SetUserProperty(string name, AnalyticsValue value) => Properties.Add(name);

            public void ClearUserProperty(string name)
            {
            }

            public void SetUserProperties(IReadOnlyList<AnalyticsUserProperty> properties)
            {
            }

            public Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public Task FlushAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class FakeIap : IIAPService
        {
            public IAPServiceSnapshot Current { get; } = new IAPServiceSnapshot(IAPServiceState.Ready,
                new[]
                {
                    new IAPProductSnapshot("pack_small", IAPProductType.Consumable, IAPProductAvailability.Available,
                        "Small", "Small pack", "$1.99", 1.99m, "USD")
                }, 0, null);

            public event Action<IAPServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<IAPPurchaseResult> PurchaseCompleted;

            public void Complete(IAPPurchaseResult result) => PurchaseCompleted?.Invoke(result);

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task<IAPPurchaseResult> PurchaseAsync(string productId,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task RetryPendingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class FakePopups : IUIPopupService
        {
            public string CurrentRoute => null;
            public int Depth => 0;
            public int QueuedCount => 0;
            public bool IsNavigating => false;

            public event Action Changed
            {
                add { }
                remove { }
            }

            public Task PresentAsync(UINavigationRequest request,
                UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task<bool> DismissAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default) =>
                Task.FromResult(false);

            public Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public UINavigationSnapshot GetSnapshot() => throw new NotSupportedException();
        }
    }
}
