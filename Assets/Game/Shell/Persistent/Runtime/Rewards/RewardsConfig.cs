using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// The game's currencies. Each one gets a wallet balance and can be granted as a reward; other reward kinds
    /// (boosters, skins…) come from the features that register an <see cref="IRewardHandler"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Rewards Config", fileName = "RewardsConfig")]
    public sealed class RewardsConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Currency
        {
            [Tooltip("Lowercase id used in grants, saves and analytics, e.g. coin.")]
            public string id = "coin";

            [Tooltip("Shown where the currency appears and where earned rewards fly to.")]
            public Sprite icon;
        }

        [SerializeField]
        private List<Currency> currencies = new List<Currency> { new Currency() };

        public IReadOnlyList<Currency> Currencies => currencies;

        public IEnumerable<string> CurrencyIds => currencies.Select(currency => currency.id);

        public Sprite IconOf(string kind) => currencies.FirstOrDefault(currency => currency.id == kind)?.icon;

        public void Validate()
        {
            var seen = new HashSet<string>();
            foreach (Currency currency in currencies)
            {
                RewardItem.RequireKind(currency?.id);
                if (!seen.Add(currency.id))
                {
                    throw new InvalidOperationException($"Currency '{currency.id}' is listed twice.");
                }
            }
        }
    }
}
