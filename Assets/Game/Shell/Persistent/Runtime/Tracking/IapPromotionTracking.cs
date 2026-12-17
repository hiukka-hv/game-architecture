using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks where packs are offered: <c>iap_show</c> when a shop or pack offer opens and <c>iap_click</c> when the
    /// player taps buy. It remembers each click so <c>iap_purchase</c> reports the same placement and show type.
    /// Screens call it with a placement picked by <see cref="TrackingPlacementAttribute"/>; without analytics it
    /// sends nothing. Main thread, lives with the persistent scope.
    /// </summary>
    public sealed class IapPromotionTracking
    {
        public const string ShowEvent = "iap_show";
        public const string ClickEvent = "iap_click";
        public const string ShopShowType = "shop";
        public const string PackShowType = "pack";

        /// <summary>The <c>pack_name</c> of a whole Shop.</summary>
        public const string NoPack = "null";

        private readonly IAnalyticsService _analytics;
        private readonly Dictionary<string, Click> _clicks = new Dictionary<string, Click>(StringComparer.Ordinal);

        public IapPromotionTracking(IAnalyticsService analytics) => _analytics = analytics;

        /// <param name="placement">Where the offer opened, from the game's <see cref="TrackingConfig"/>.</param>
        /// <param name="showType"><see cref="ShopShowType"/> or <see cref="PackShowType"/>.</param>
        /// <param name="packNames">The packs offered, joined by commas; none for a whole Shop.</param>
        public void TrackShow(string placement, string showType, params string[] packNames) =>
            Track(ShowEvent, placement, showType, Join(packNames));

        /// <param name="productId">The store product the tap buys; its purchase reports this click.</param>
        /// <param name="earnPlacement">Where the player buys it, reported by the purchase's <c>resource_earn</c>;
        /// empty reports <paramref name="placement"/>.</param>
        public void TrackClick(string placement, string showType, string packName, string productId = null,
            string earnPlacement = null)
        {
            Track(ClickEvent, placement, showType, packName);
            _clicks[productId ?? packName ?? string.Empty] = new Click(placement, showType, packName, earnPlacement);
        }

        /// <summary>The placement of the last click on <paramref name="productId"/>, empty when none; kept.</summary>
        public string ClickPlacementOf(string productId) =>
            _clicks.TryGetValue(productId ?? string.Empty, out Click click) ? click.Placement ?? string.Empty
                : string.Empty;

        /// <summary>
        /// The <c>resource_earn</c> placement of the last click on <paramref name="productId"/>: its earn placement,
        /// else its placement; empty when none. Kept.
        /// </summary>
        public string EarnPlacementOf(string productId) =>
            _clicks.TryGetValue(productId ?? string.Empty, out Click click)
                ? (string.IsNullOrEmpty(click.EarnPlacement) ? click.Placement : click.EarnPlacement) ?? string.Empty
                : string.Empty;

        /// <summary>The last click on <paramref name="productId"/>, removed once read.</summary>
        internal bool TryTakeClick(string productId, out string placement, out string showType, out string packName)
        {
            bool found = _clicks.TryGetValue(productId ?? string.Empty, out Click click);
            _clicks.Remove(productId ?? string.Empty);
            placement = click.Placement;
            showType = click.ShowType;
            packName = click.PackName;
            return found;
        }

        private static string Join(string[] packNames)
        {
            string[] names = (packNames ?? Array.Empty<string>()).Where(name => !string.IsNullOrEmpty(name)).ToArray();
            return names.Length == 0 ? NoPack : string.Join(",", names);
        }

        private void Track(string eventName, string placement, string showType, string packName)
        {
            _analytics?.Track(eventName, new Dictionary<string, AnalyticsValue>
            {
                ["placement"] = AnalyticsValue.FromString(placement ?? string.Empty),
                ["show_type"] = AnalyticsValue.FromString(showType ?? string.Empty),
                ["pack_name"] = AnalyticsValue.FromString(string.IsNullOrEmpty(packName) ? NoPack : packName),
            });
        }

        private readonly struct Click
        {
            public Click(string placement, string showType, string packName, string earnPlacement)
            {
                Placement = placement;
                ShowType = showType;
                PackName = packName;
                EarnPlacement = earnPlacement;
            }

            public string Placement { get; }
            public string ShowType { get; }
            public string PackName { get; }
            public string EarnPlacement { get; }
        }
    }
}
