using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Shows a currency's balance and, while active, is the <see cref="IRewardTarget"/> of that currency: an earned
    /// reward on its way is held back from the number and counted up as it lands.
    /// </summary>
    public sealed class WalletBalancePresenter : Presenter<IWalletBalanceView>, IRewardTarget
    {
        private readonly Wallet _wallet;
        private readonly IRewardTargetRegistry _targets;
        private IDisposable _registration;
        private readonly RewardHold _hold = new RewardHold();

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
            _hold.Hold(amount);
            Refresh();
        }

        public void HoldUpcoming(long amount)
        {
            _hold.HoldUpcoming(amount, _wallet.BalanceOf(View.Currency));
            Refresh();
        }

        public void ReleaseUpcoming(long amount)
        {
            _hold.ReleaseUpcoming(amount);
            Refresh();
        }

        public void Receive(long amount)
        {
            _hold.Receive(amount);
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
            View.ShowBalance(_hold.ShownOf(_wallet.BalanceOf(View.Currency)));
        }
    }
}
