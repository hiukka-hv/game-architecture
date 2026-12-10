using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;

namespace Game.Rewards
{
    /// <summary>
    /// Reads and spends currencies. Earning goes through <see cref="RewardService"/>, so every gain has a grant id
    /// and a source; spending is a single saved commit that never takes a balance below zero.
    /// </summary>
    public sealed class Wallet
    {
        private readonly GamePlayerProgressService _progress;

        public Wallet(GamePlayerProgressService progress)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        }

        /// <summary>Raised when any saved progress changes, balances included.</summary>
        public event Action Changed
        {
            add => _progress.Changed += value;
            remove => _progress.Changed -= value;
        }

        public long BalanceOf(string currency) =>
            _progress.Session?.Read(RewardsProgress.Wallet).BalanceOf(currency) ?? 0;

        /// <returns>False when the balance is too low: nothing is spent.</returns>
        public Task<bool> TrySpendAsync(string currency, long amount, CancellationToken cancellationToken = default)
        {
            RewardItem.RequireKind(currency);
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "A spend must be positive.");
            }

            return RewardsProgressEdit.RunAsync(_progress, draft =>
            {
                WalletData wallet = draft.Read(RewardsProgress.Wallet);
                if (wallet.BalanceOf(currency) < amount)
                {
                    return false;
                }

                wallet.Add(currency, -amount);
                draft.Set(RewardsProgress.Wallet, wallet);
                return true;
            }, cancellationToken);
        }
    }
}
