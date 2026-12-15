using System.Collections.Generic;
using System.Linq;
using Game.Tracking;
using UnityArchitect.Systems.Analytics;

namespace Game.Rewards
{
    /// <summary>
    /// Tracks <c>resource_earn</c> per rewarded item and <c>spend_resource</c> per wallet spend, with
    /// <c>resource_type</c>, <c>resource_name</c>, <c>resource_amount</c>, <c>reason</c> and <c>placement</c>.
    /// Currencies are typed <c>currency</c>; <see cref="TrackingConfig"/> types other kinds (boosters…) and names
    /// the earn reasons.
    /// </summary>
    internal sealed class RewardAnalyticsObserver : IRewardGrantObserver
    {
        public const string EarnEvent = "resource_earn";
        public const string SpendEvent = "spend_resource";

        private readonly IAnalyticsService _analytics;
        private readonly HashSet<string> _currencies;
        private readonly TrackingConfig _config;

        /// <param name="analytics">Null when the game has no analytics: nothing is tracked.</param>
        /// <param name="config">Null uses the defaults of a new <see cref="TrackingConfig"/>.</param>
        public RewardAnalyticsObserver(IAnalyticsService analytics, IEnumerable<string> currencies,
            TrackingConfig config = null)
        {
            _analytics = analytics;
            _currencies = new HashSet<string>(currencies ?? Enumerable.Empty<string>());
            _config = config != null ? config : UnityEngine.ScriptableObject.CreateInstance<TrackingConfig>();
        }

        public void OnGranted(RewardGrant grant)
        {
            foreach (RewardItem item in grant.Items)
            {
                Track(EarnEvent, item.Kind, item.Amount, _config.EarnReason(grant.Source), grant.Placement);
            }
        }

        public void OnSpent(WalletSpend spend) =>
            Track(SpendEvent, spend.Currency, spend.Amount, spend.Reason, spend.Placement);

        private void Track(string eventName, string kind, long amount, string reason, string placement)
        {
            if (_analytics == null)
            {
                return;
            }

            (string type, string name) = _config.DescribeResource(kind, _currencies.Contains(kind));
            _analytics.Track(eventName, new Dictionary<string, AnalyticsValue>
            {
                ["resource_type"] = AnalyticsValue.FromString(type),
                ["resource_name"] = AnalyticsValue.FromString(name),
                ["resource_amount"] = AnalyticsValue.FromInteger(amount),
                ["reason"] = AnalyticsValue.FromString(reason),
                ["placement"] = AnalyticsValue.FromString(placement ?? string.Empty),
            });
        }
    }
}
