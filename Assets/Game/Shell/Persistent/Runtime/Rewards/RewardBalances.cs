using System;
using System.Collections.Generic;
using System.Linq;
using Game.Persistent;

namespace Game.Rewards
{
    /// <summary>
    /// How much of any reward kind the player holds: a currency from the <see cref="Wallet"/>, another kind from the
    /// handler that is both its <see cref="IRewardKindSource"/> and <see cref="IRewardBalanceSource"/>. 0 before the
    /// player's progress opens. Main thread only.
    /// </summary>
    public sealed class RewardBalances
    {
        private readonly Wallet _wallet;
        private readonly GamePlayerProgressService _progress;
        private readonly IReadOnlyList<IRewardHandler> _handlers;
        private readonly HashSet<string> _currencies;

        public RewardBalances(Wallet wallet, GamePlayerProgressService progress, IEnumerable<IRewardHandler> handlers,
            IEnumerable<string> currencies)
        {
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _handlers = (handlers ?? Enumerable.Empty<IRewardHandler>()).ToList();
            _currencies = new HashSet<string>(currencies ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        }

        /// <summary>Raised when any saved progress changes, balances included.</summary>
        public event Action Changed
        {
            add => _progress.Changed += value;
            remove => _progress.Changed -= value;
        }

        /// <summary>The amount held; 0 for a kind no handler reports.</summary>
        public long BalanceOf(string kind)
        {
            if (string.IsNullOrEmpty(kind) || !_progress.IsOpen)
            {
                return 0;
            }

            if (_currencies.Contains(kind))
            {
                return _wallet.BalanceOf(kind);
            }

            IRewardBalanceSource source = _handlers.Where(handler => handler is IRewardKindSource kinds &&
                    kinds.Kinds.Contains(kind)).OfType<IRewardBalanceSource>().FirstOrDefault();
            return source?.BalanceOf(_progress.Session, kind) ?? 0;
        }
    }
}
