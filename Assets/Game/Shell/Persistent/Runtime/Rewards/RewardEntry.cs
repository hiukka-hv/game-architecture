using System;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>One reward as authored in a config (a pack, an offer): a kind, an amount and an optional icon, read
    /// as a <see cref="RewardItem"/> when it is granted.</summary>
    [Serializable]
    public sealed class RewardEntry
    {
        [SerializeField, Tooltip("Reward kind: a currency id such as coin, or a feature kind such as booster_shuffle.")]
        private string kind = "coin";

        [SerializeField, Min(1)]
        private long amount = 100;

        [SerializeField, Tooltip("Drawn for this reward instead of the kind's icon, such as a chest for a big coin " +
            "amount. Empty uses the kind's icon.")]
        private Sprite icon;

        public RewardEntry()
        {
        }

        public RewardEntry(string kind, long amount, Sprite icon = null)
        {
            this.kind = kind;
            this.amount = amount;
            this.icon = icon;
        }

        public string Kind => kind;
        public long Amount => amount;

        /// <summary>The icon set on this reward, or null to use the kind's.</summary>
        public Sprite Icon => icon;

        public RewardItem ToItem() => new RewardItem(kind, amount);
    }
}
