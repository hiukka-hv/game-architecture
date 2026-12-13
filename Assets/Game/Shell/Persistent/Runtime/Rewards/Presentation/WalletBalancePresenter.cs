using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Rewards
{
    /// <summary>Keeps a balance view in step with the wallet.</summary>
    public sealed class WalletBalancePresenter : Presenter<IWalletBalanceView>
    {
        private readonly Wallet _wallet;

        public WalletBalancePresenter(IWalletBalanceView view, Wallet wallet) : base(view)
        {
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        protected override void OnInitialize()
        {
            _wallet.Changed += Refresh;
            Refresh();
        }

        protected override void OnDispose()
        {
            _wallet.Changed -= Refresh;
        }

        private void Refresh()
        {
            View.ShowBalance(_wallet.BalanceOf(View.Currency));
        }
    }
}
