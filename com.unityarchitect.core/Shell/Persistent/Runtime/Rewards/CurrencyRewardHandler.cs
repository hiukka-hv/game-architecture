using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Rewards
{
    /// <summary>Stores currencies (coin, gem, heart…) in the wallet: one handler for every configured currency.</summary>
    internal sealed class CurrencyRewardHandler : IRewardHandler, IRewardKindSource
    {
        private readonly HashSet<string> _currencies;

        public CurrencyRewardHandler(IEnumerable<string> currencies)
        {
            _currencies = new HashSet<string>((currencies ?? throw new ArgumentNullException(nameof(currencies)))
                .Select(RewardItem.RequireKind), StringComparer.Ordinal);
        }

        public bool CanHandle(string kind) => _currencies.Contains(kind);

        public IEnumerable<string> Kinds => _currencies;

        public void Apply(PlayerProgressDraft draft, RewardItem item)
        {
            WalletData wallet = RewardsProgress.WalletOf(draft);
            wallet.Add(item.Kind, item.Amount);
            draft.Set(RewardsProgress.Wallet, wallet);
        }
    }
}
