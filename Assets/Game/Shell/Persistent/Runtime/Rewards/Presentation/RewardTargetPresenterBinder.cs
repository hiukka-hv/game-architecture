using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>Binds a <see cref="RewardTargetView"/>; list it in the screen's ViewRoot binders.</summary>
    [DisallowMultipleComponent]
    public sealed class RewardTargetPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private RewardTargetView view;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Reward target view is not assigned.");
            }

            view.ValidateConfiguration();
            return new RewardTargetPresenter(view, serviceProvider.GetService<RewardBalances>(),
                serviceProvider.GetService<IRewardTargetRegistry>());
        }
    }
}
