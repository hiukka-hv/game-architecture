using System.Collections.Generic;
using System.Linq;
using Game.Tracking;
using UnityArchitect.Systems.Analytics;

namespace Game.Rewards
{
    /// <summary>Reports each currency's balance as the <c>balance_&lt;currency&gt;_n</c> user property.</summary>
    internal sealed class WalletUserPropertySource : ITrackingUserPropertySource
    {
        private readonly Wallet _wallet;
        private readonly IReadOnlyList<string> _currencies;

        public WalletUserPropertySource(Wallet wallet, IEnumerable<string> currencies)
        {
            _wallet = wallet;
            _currencies = currencies.ToList();
        }

        public void Collect(IDictionary<string, AnalyticsValue> properties)
        {
            foreach (string currency in _currencies)
            {
                properties["balance_" + currency + "_n"] = AnalyticsValue.FromInteger(_wallet.BalanceOf(currency));
            }
        }
    }
}
