using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;

namespace Game.Rewards
{
    /// <summary>Tracks one <c>resource_earn</c> event per rewarded item, with the grant's source and placement.</summary>
    internal sealed class RewardAnalyticsObserver : IRewardGrantObserver
    {
        public const string EventName = "resource_earn";

        private readonly IAnalyticsService _analytics;

        /// <param name="analytics">Null when the game has no analytics: grants are then not tracked.</param>
        public RewardAnalyticsObserver(IAnalyticsService analytics)
        {
            _analytics = analytics;
        }

        public void OnGranted(RewardGrant grant)
        {
            if (_analytics == null)
            {
                return;
            }

            foreach (RewardItem item in grant.Items)
            {
                _analytics.Track(EventName, new Dictionary<string, AnalyticsValue>
                {
                    ["resource"] = AnalyticsValue.FromString(item.Kind),
                    ["amount"] = AnalyticsValue.FromInteger(item.Amount),
                    ["reason"] = AnalyticsValue.FromString(grant.Source),
                    ["placement"] = AnalyticsValue.FromString(grant.Placement),
                });
            }
        }
    }
}
