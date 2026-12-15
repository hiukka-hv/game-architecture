using System;
using System.Collections.Generic;

namespace Game.Tracking
{
    /// <summary>
    /// The tracking placement of each ad placement's current show, such as <c>level_end</c> for the interstitial
    /// after a win. A caller sets it just before showing; <c>ad_request</c>, <c>ad_impression</c> and
    /// <c>ad_complete</c> report it, or the ad placement id when none was set. Main thread.
    /// </summary>
    public sealed class AdTrackingPlacements
    {
        private readonly Dictionary<string, string> _placements =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Reports the next show of <paramref name="adPlacementId"/> as <paramref name="placement"/>;
        /// empty goes back to the ad placement id.</summary>
        public void Use(string adPlacementId, string placement)
        {
            string key = adPlacementId ?? string.Empty;
            if (string.IsNullOrEmpty(placement))
            {
                _placements.Remove(key);
            }
            else
            {
                _placements[key] = placement;
            }
        }

        /// <summary>The tracking placement of <paramref name="adPlacementId"/>, or the id itself.</summary>
        public string PlacementOf(string adPlacementId) =>
            _placements.TryGetValue(adPlacementId ?? string.Empty, out string placement)
                ? placement
                : adPlacementId ?? string.Empty;
    }
}
