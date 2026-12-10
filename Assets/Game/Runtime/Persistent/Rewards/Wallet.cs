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

        /// <summary>Raised after a spend is saved; analytics hears it as <c>resource_spend</c>.</summary>
        public event Action<WalletSpend> Spent;

        /// <returns>0 before a player's progress is open.</returns>
        public long BalanceOf(string currency) =>
            _progress.IsOpen ? _progress.Session.Read(RewardsProgress.Wallet).BalanceOf(currency) : 0;

        /// <param name="reason">Why it is spent: a <see cref="SpendReason"/> or a feature's own reason.</param>
        /// <param name="placement">Where the player spent it, such as <c>shop</c>; empty when unknown.</param>
        /// <returns>False when the balance is too low: nothing is spent.</returns>
        public async Task<bool> TrySpendAsync(string currency, long amount, string reason, string placement = "",
            CancellationToken cancellationToken = default)
        {
            var spend = new WalletSpend(currency, amount, reason, placement);
            bool spent = await RewardsProgressEdit.RunAsync(_progress, draft =>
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

            if (spent)
            {
                Spent?.Invoke(spend);
            }

            return spent;
        }
    }
}
