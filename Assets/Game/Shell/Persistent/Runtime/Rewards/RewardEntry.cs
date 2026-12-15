using System;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>One reward as authored in a config (a pack, an offer): a kind and an amount, read as a
    /// <see cref="RewardItem"/> when it is granted.</summary>
    [Serializable]
    public sealed class RewardEntry
    {
        [SerializeField, Tooltip("Reward kind: a currency id such as coin, or a feature kind such as booster_shuffle.")]
        private string kind = "coin";

        [SerializeField, Min(1)]
        private long amount = 100;

        public RewardEntry()
        {
        }

        public RewardEntry(string kind, long amount)
        {
            this.kind = kind;
            this.amount = amount;
        }

        public string Kind => kind;
        public long Amount => amount;

        public RewardItem ToItem() => new RewardItem(kind, amount);
    }
}
