using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;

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

            [Tooltip("The currency's name where an amount is listed, e.g. in a Shop pack."), LocalizationKey]
            public string nameKey = "ui.reward.coin";
        }

        [SerializeField]
        private List<Currency> currencies = new List<Currency> { new Currency() };

        [Tooltip("How earned rewards are shown arriving in their counters.")]
        [SerializeField]
        private RewardPresentationSettings presentation = new RewardPresentationSettings();

        public IReadOnlyList<Currency> Currencies => currencies;

        public RewardPresentationSettings Presentation => presentation ?? (presentation = new RewardPresentationSettings());

        public IEnumerable<string> CurrencyIds => currencies.Select(currency => currency.id);

        public Sprite IconOf(string kind) => currencies.FirstOrDefault(currency => currency.id == kind)?.icon;

        /// <summary>The localization key of a currency's name; null for a kind that is not a currency.</summary>
        public string NameKeyOf(string kind)
        {
            string key = currencies.FirstOrDefault(currency => currency.id == kind)?.nameKey;
            return string.IsNullOrWhiteSpace(key) ? null : key;
        }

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
