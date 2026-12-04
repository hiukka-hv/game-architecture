using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class WinPopupPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private WinPopupView view;

        [SerializeField]
        private ResultPopupNavigationTarget navigationTarget;

        protected override IPresenter CreatePresenter(
            IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException(
                    "Win popup view is not assigned.");
            }

            if (navigationTarget == null)
            {
                throw new InvalidOperationException(
                    "Win popup navigation target is not assigned.");
            }

            view.ValidateConfiguration();
            GameplayConfig config =
                serviceProvider.GetRequiredService<GameplayConfig>();
            return new WinPopupPresenter(
                view,
                navigationTarget,
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                config.ReturnRoute,
                serviceProvider.GetRequiredService<
                    MissionRewardedAdClaimService>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
