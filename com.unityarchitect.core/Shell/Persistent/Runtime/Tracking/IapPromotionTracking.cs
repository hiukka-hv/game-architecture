using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks where packs are offered: <c>iap_show</c> when a shop or pack offer opens and <c>iap_click</c> when the
    /// player taps buy. Screens call it; without analytics it sends nothing. Main thread, lives with the scope.
    /// </summary>
    public sealed class IapPromotionTracking
    {
        public const string ShowEvent = "iap_show";
        public const string ClickEvent = "iap_click";
        public const string ShopShowType = "shop";
        public const string PackShowType = "pack";

        private readonly IAnalyticsService _analytics;

        public IapPromotionTracking(IAnalyticsService analytics) => _analytics = analytics;

        /// <param name="placement">Where the offer opened, for example the screen that opened the Shop.</param>
        /// <param name="showType"><see cref="ShopShowType"/> or <see cref="PackShowType"/>.</param>
        /// <param name="packId">The pack offered; empty for a whole Shop.</param>
        public void TrackShow(string placement, string showType, string packId = null) =>
            Track(ShowEvent, placement, showType, packId);

        public void TrackClick(string placement, string showType, string packId) =>
            Track(ClickEvent, placement, showType, packId);

        private void Track(string eventName, string placement, string showType, string packId)
        {
            _analytics?.Track(eventName, new Dictionary<string, AnalyticsValue>
            {
                ["placement"] = AnalyticsValue.FromString(placement ?? string.Empty),
                ["show_type"] = AnalyticsValue.FromString(showType ?? string.Empty),
                ["pack_name"] = AnalyticsValue.FromString(packId ?? string.Empty),
            });
        }
    }
}
