using System.Collections.Generic;
using Game.Persistent;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks ads from the advertising service's own events: <c>ad_request</c> when the game asks for a rewarded ad,
    /// <c>ad_impression</c> when an ad is shown,
    /// <c>ad_revenue</c> when the network pays for it and <c>ad_complete</c> when a fullscreen or rewarded ad closes.
    /// </summary>
    internal sealed class AdTrackingObserver : TrackingObserver
    {
        public const string RequestEvent = "ad_request";
        public const string ImpressionEvent = "ad_impression";
        public const string RevenueEvent = "ad_revenue";
        public const string CompleteEvent = "ad_complete";

        private readonly IAdvertisingService _ads;
        private readonly IAnalyticsService _analytics;
        private readonly GameRewardedAds _rewarded;

        public AdTrackingObserver(IAdvertisingService ads, IAnalyticsService analytics, GameRewardedAds rewarded = null)
        {
            _rewarded = rewarded;
            _ads = ads ?? throw Missing(nameof(ads));
            _analytics = analytics ?? throw Missing(nameof(analytics));
        }

        protected override void Subscribe()
        {
            _ads.ImpressionRecorded += OnImpression;
            _ads.RevenuePaid += OnRevenue;
            _ads.ShowCompleted += OnShowCompleted;
            if (_rewarded != null)
            {
                _rewarded.Requested += OnRequested;
            }
        }

        protected override void Unsubscribe()
        {
            _ads.ImpressionRecorded -= OnImpression;
            _ads.RevenuePaid -= OnRevenue;
            _ads.ShowCompleted -= OnShowCompleted;
            if (_rewarded != null)
            {
                _rewarded.Requested -= OnRequested;
            }
        }

        private void OnRequested(GameAdRequest request)
        {
            _analytics.Track(RequestEvent, new Dictionary<string, AnalyticsValue>
            {
                ["ad_format"] = AnalyticsValue.FromString(ToSnakeCase(request.FormatKey)),
                ["placement"] = AnalyticsValue.FromString(request.PlacementId),
                ["is_load"] = AnalyticsValue.FromBoolean(request.IsLoaded),
            });
        }

        private void OnImpression(AdvertisingImpression impression)
        {
            _analytics.Track(ImpressionEvent, new Dictionary<string, AnalyticsValue>
            {
                ["ad_format"] = AnalyticsValue.FromString(ToSnakeCase(impression.FormatKey)),
                ["ad_platform"] = AnalyticsValue.FromString(ToSnakeCase(impression.ProviderKey)),
                ["ad_network"] = AnalyticsValue.FromString(impression.Network ?? string.Empty),
                ["placement"] = AnalyticsValue.FromString(impression.PlacementId),
            });
        }

        private void OnRevenue(AdvertisingRevenue revenue)
        {
            _analytics.Track(RevenueEvent, new Dictionary<string, AnalyticsValue>
            {
                ["ad_format"] = AnalyticsValue.FromString(ToSnakeCase(revenue.FormatKey)),
                ["ad_platform"] = AnalyticsValue.FromString(ToSnakeCase(revenue.ProviderKey)),
                ["ad_network"] = AnalyticsValue.FromString(revenue.Network ?? string.Empty),
                ["placement"] = AnalyticsValue.FromString(revenue.PlacementId),
                ["value"] = AnalyticsValue.FromNumber((double)revenue.Value),
                ["currency"] = AnalyticsValue.FromString(revenue.CurrencyCode ?? string.Empty),
                ["precision"] = AnalyticsValue.FromString(ToSnakeCase(revenue.Precision.ToString())),
            });
        }

        private void OnShowCompleted(AdvertisingShowResult result)
        {
            _analytics.Track(CompleteEvent, new Dictionary<string, AnalyticsValue>
            {
                ["placement"] = AnalyticsValue.FromString(result.PlacementId),
                ["result"] = AnalyticsValue.FromString(ToSnakeCase(result.Status.ToString())),
                ["is_rewarded"] = AnalyticsValue.FromBoolean(result.RewardEarned),
            });
        }
    }
}
