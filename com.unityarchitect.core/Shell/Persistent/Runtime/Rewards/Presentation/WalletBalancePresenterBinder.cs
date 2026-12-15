using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Rewards
{
    /// <summary>Binds a <see cref="WalletBalanceView"/> to the wallet; list it in the screen's ViewRoot binders.</summary>
    [DisallowMultipleComponent]
    public sealed class WalletBalancePresenterBinder : PresenterBinder
    {
        [SerializeField]
        private WalletBalanceView view;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Wallet balance view is not assigned.");
            }

            view.ValidateConfiguration();
            return new WalletBalancePresenter(view, serviceProvider.GetRequiredService<Wallet>(),
                serviceProvider.GetService<IRewardTargetRegistry>());
        }
    }
}
