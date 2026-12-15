using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>Keeps a balance view in step with the wallet.</summary>
    /// <summary>
    /// Shows a currency's balance and, while active, is the <see cref="IRewardTarget"/> of that currency: an earned
    /// reward on its way is held back from the number and counted up as it lands.
    /// </summary>
    public sealed class WalletBalancePresenter : Presenter<IWalletBalanceView>, IRewardTarget
    {
        private readonly Wallet _wallet;
        private readonly IRewardTargetRegistry _targets;
        private IDisposable _registration;
        private long _held;

        public WalletBalancePresenter(IWalletBalanceView view, Wallet wallet, IRewardTargetRegistry targets = null)
            : base(view)
        {
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _targets = targets;
        }

        public string Kind => View.Currency;

        public RectTransform Anchor => IsActive ? View.Anchor : null;

        public void Hold(long amount)
        {
            _held += Math.Max(0, amount);
            Refresh();
        }

        public void Receive(long amount)
        {
            _held = Math.Max(0, _held - Math.Max(0, amount));
            Refresh();
        }

        protected override void OnActivate()
        {
            _registration ??= _targets?.Register(this);
        }

        protected override void OnDeactivate()
        {
            _registration?.Dispose();
            _registration = null;
        }

        protected override void OnInitialize()
        {
            _wallet.Changed += Refresh;
            Refresh();
        }

        protected override void OnDispose()
        {
            _registration?.Dispose();
            _registration = null;
            _wallet.Changed -= Refresh;
        }

        private void Refresh()
        {
            View.ShowBalance(Math.Max(0, _wallet.BalanceOf(View.Currency) - _held));
        }
    }
}
