using System;
using System.Collections.Generic;
using System.Linq;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Rewards
{
    /// <summary>A currency and how much of it the player holds.</summary>
    [Serializable]
    public sealed class WalletBalance
    {
        public string Currency;
        public long Amount;
    }

    /// <summary>Every currency balance, saved with the player's progress.</summary>
    [Serializable]
    public sealed class WalletData
    {
        public List<WalletBalance> Balances = new List<WalletBalance>();

        public long BalanceOf(string currency) =>
            Balances.FirstOrDefault(balance => balance.Currency == currency)?.Amount ?? 0;

        public void Add(string currency, long amount)
        {
            WalletBalance balance = Balances.FirstOrDefault(entry => entry.Currency == currency);
            if (balance == null)
            {
                balance = new WalletBalance { Currency = currency };
                Balances.Add(balance);
            }

            balance.Amount = checked(balance.Amount + amount);
        }
    }

    /// <summary>The latest grant ids, so a grant given again is recognised and pays nothing.</summary>
    [Serializable]
    public sealed class RewardLedgerData
    {
        public const int Capacity = 256;

        public List<string> RecentGrants = new List<string>();

        public bool Contains(string grantId) => RecentGrants.Contains(grantId);

        public void Record(string grantId)
        {
            RecentGrants.Add(grantId);
            if (RecentGrants.Count > Capacity)
            {
                RecentGrants.RemoveRange(0, RecentGrants.Count - Capacity);
            }
        }
    }

    /// <summary>
    /// The progress sections the reward system owns. They are optional: saves made before a game had rewards lack
    /// them and still load, and a missing section reads as empty.
    /// </summary>
    public static class RewardsProgress
    {
        public static readonly PlayerProgressDataDefinition<WalletData> Wallet =
            new PlayerProgressDataDefinition<WalletData>("rewards.wallet", 1, () => new WalletData(),
                data => data.Balances == null || data.Balances.Any(b => b == null || b.Amount < 0
                    || string.IsNullOrEmpty(b.Currency)) ? "Invalid wallet data." : null, isRequired: false);

        public static readonly PlayerProgressDataDefinition<RewardLedgerData> Ledger =
            new PlayerProgressDataDefinition<RewardLedgerData>("rewards.ledger", 1, () => new RewardLedgerData(),
                data => data.RecentGrants == null || data.RecentGrants.Count > RewardLedgerData.Capacity
                    ? "Invalid reward ledger data." : null, isRequired: false);

        /// <summary>The wallet in the draft, or an empty one when this save has none yet.</summary>
        public static WalletData WalletOf(PlayerProgressDraft draft) => OrNew(() => draft.Read(Wallet));

        /// <summary>The saved wallet, or an empty one when this save has none yet.</summary>
        public static WalletData WalletOf(PlayerProgressSession session) => OrNew(() => session.Read(Wallet));

        /// <summary>The ledger in the draft, or an empty one when this save has none yet.</summary>
        public static RewardLedgerData LedgerOf(PlayerProgressDraft draft) => OrNew(() => draft.Read(Ledger));

        /// <summary>The saved ledger, or an empty one when this save has none yet.</summary>
        public static RewardLedgerData LedgerOf(PlayerProgressSession session) => OrNew(() => session.Read(Ledger));

        private static TData OrNew<TData>(Func<TData> read) where TData : class, new()
        {
            try
            {
                return read();
            }
            catch (KeyNotFoundException)
            {
                return new TData();
            }
        }
    }

    internal sealed class RewardsProgressContributor : IPlayerProgressDefinitionContributor
    {
        public void RegisterDefinitions(GamePlayerProgressCatalog catalog)
        {
            catalog.Register(RewardsProgress.Wallet);
            catalog.Register(RewardsProgress.Ledger, editable: false);
        }
    }
}
