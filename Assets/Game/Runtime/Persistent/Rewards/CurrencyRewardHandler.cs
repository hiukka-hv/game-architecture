using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Rewards
{
    /// <summary>Stores currencies (coin, gem, heart…) in the wallet: one handler for every configured currency.</summary>
    internal sealed class CurrencyRewardHandler : IRewardHandler
    {
        private readonly HashSet<string> _currencies;

        public CurrencyRewardHandler(IEnumerable<string> currencies)
        {
            _currencies = new HashSet<string>((currencies ?? throw new ArgumentNullException(nameof(currencies)))
                .Select(RewardItem.RequireKind), StringComparer.Ordinal);
        }

        public bool CanHandle(string kind) => _currencies.Contains(kind);

        public void Apply(PlayerProgressDraft draft, RewardItem item)
        {
            WalletData wallet = draft.Read(RewardsProgress.Wallet);
            wallet.Add(item.Kind, item.Amount);
            draft.Set(RewardsProgress.Wallet, wallet);
        }
    }
}
