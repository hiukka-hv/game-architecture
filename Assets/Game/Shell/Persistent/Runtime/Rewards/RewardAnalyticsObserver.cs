using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Systems.Analytics;

namespace Game.Rewards
{
    /// <summary>
    /// Tracks <c>resource_earn</c> per rewarded item and <c>resource_spend</c> per wallet spend, with the
    /// parameters every game reports: <c>resource_type</c>, <c>resource_name</c>, <c>resource_amount</c>,
    /// <c>reason</c> and <c>placement</c>. Currencies are typed <c>currency</c>; any other kind is an <c>item</c>.
    /// </summary>
    internal sealed class RewardAnalyticsObserver : IRewardGrantObserver
    {
        public const string EarnEvent = "resource_earn";
        public const string SpendEvent = "resource_spend";
        public const string CurrencyType = "currency";
        public const string ItemType = "item";

        private readonly IAnalyticsService _analytics;
        private readonly HashSet<string> _currencies;

        /// <param name="analytics">Null when the game has no analytics: nothing is tracked.</param>
        public RewardAnalyticsObserver(IAnalyticsService analytics, IEnumerable<string> currencies)
        {
            _analytics = analytics;
            _currencies = new HashSet<string>(currencies ?? Enumerable.Empty<string>());
        }

        public void OnGranted(RewardGrant grant)
        {
            foreach (RewardItem item in grant.Items)
            {
                Track(EarnEvent, item.Kind, item.Amount, grant.Source, grant.Placement);
            }
        }

        public void OnSpent(WalletSpend spend) =>
            Track(SpendEvent, spend.Currency, spend.Amount, spend.Reason, spend.Placement);

        private void Track(string eventName, string kind, long amount, string reason, string placement)
        {
            _analytics?.Track(eventName, new Dictionary<string, AnalyticsValue>
            {
                ["resource_type"] = AnalyticsValue.FromString(_currencies.Contains(kind) ? CurrencyType : ItemType),
                ["resource_name"] = AnalyticsValue.FromString(kind),
                ["resource_amount"] = AnalyticsValue.FromInteger(amount),
                ["reason"] = AnalyticsValue.FromString(reason),
                ["placement"] = AnalyticsValue.FromString(placement ?? string.Empty),
            });
        }
    }
}
