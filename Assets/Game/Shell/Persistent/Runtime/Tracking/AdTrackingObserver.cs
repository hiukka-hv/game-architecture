using System.Collections.Generic;
using Game.Persistent;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks ads from the advertising service's own events: <c>ad_request</c> when the game asks for a rewarded ad,
    /// <c>ad_impression</c> with its revenue when the network pays for a shown ad, and <c>ad_complete</c> when a
    /// fullscreen or rewarded ad closes. <c>ad_format</c> is upper case (<c>REWARDED</c>, <c>INTER</c>…).
    /// </summary>
    internal sealed class AdTrackingObserver : TrackingObserver
    {
        public const string RequestEvent = "ad_request";
        public const string ImpressionEvent = "ad_impression";
        public const string CompleteEvent = "ad_complete";

        private readonly IAdvertisingService _ads;
        private readonly IAnalyticsService _analytics;
        private readonly GameRewardedAds _rewarded;
        private readonly AdTrackingPlacements _placements;

        public AdTrackingObserver(IAdvertisingService ads, IAnalyticsService analytics, GameRewardedAds rewarded = null,
            AdTrackingPlacements placements = null)
        {
            _placements = placements ?? new AdTrackingPlacements();
            _rewarded = rewarded;
            _ads = ads ?? throw Missing(nameof(ads));
            _analytics = analytics ?? throw Missing(nameof(analytics));
        }

        protected override void Subscribe()
        {
            _ads.RevenuePaid += OnRevenue;
            _ads.ShowCompleted += OnShowCompleted;
            if (_rewarded != null)
            {
                _rewarded.Requested += OnRequested;
            }
        }

        protected override void Unsubscribe()
        {
            _ads.RevenuePaid -= OnRevenue;
            _ads.ShowCompleted -= OnShowCompleted;
            if (_rewarded != null)
            {
                _rewarded.Requested -= OnRequested;
            }
        }

        private void OnRequested(GameAdRequest request)
        {
            _placements.Use(request.PlacementId, request.TrackingPlacement);
            _analytics.Track(RequestEvent, new Dictionary<string, AnalyticsValue>
            {
                ["ad_format"] = AnalyticsValue.FromString(FormatName(request.FormatKey)),
                ["placement"] = AnalyticsValue.FromString(_placements.PlacementOf(request.PlacementId)),
                ["is_load"] = AnalyticsValue.FromBoolean(request.IsLoaded),
            });
        }

        private void OnRevenue(AdvertisingRevenue revenue)
        {
            _analytics.Track(ImpressionEvent, new Dictionary<string, AnalyticsValue>
            {
                ["ad_format"] = AnalyticsValue.FromString(FormatName(revenue.FormatKey)),
                ["ad_platform"] = AnalyticsValue.FromString(ToSnakeCase(revenue.ProviderKey)),
                ["ad_source"] = AnalyticsValue.FromString(revenue.Network ?? string.Empty),
                ["placement"] = AnalyticsValue.FromString(_placements.PlacementOf(revenue.PlacementId)),
                ["value"] = AnalyticsValue.FromNumber((double)revenue.Value),
                ["currency"] = AnalyticsValue.FromString(revenue.CurrencyCode ?? string.Empty),
            });
        }

        /// <summary>The upper-case <c>ad_format</c> of a format key; <c>interstitial</c> is <c>INTER</c>.</summary>
        internal static string FormatName(string formatKey)
        {
            string key = ToSnakeCase(formatKey);
            return key == "interstitial" ? "INTER" : key.ToUpperInvariant();
        }

        private void OnShowCompleted(AdvertisingShowResult result)
        {
            _analytics.Track(CompleteEvent, new Dictionary<string, AnalyticsValue>
            {
                ["placement"] = AnalyticsValue.FromString(_placements.PlacementOf(result.PlacementId)),
                ["result"] = AnalyticsValue.FromString(ToSnakeCase(result.Status.ToString())),
                ["is_rewarded"] = AnalyticsValue.FromBoolean(result.RewardEarned),
            });
        }
    }
}
