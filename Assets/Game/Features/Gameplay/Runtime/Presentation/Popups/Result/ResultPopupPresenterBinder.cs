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
    public sealed class ResultPopupPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private ResultPopupView view;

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
                    "Result popup view is not assigned.");
            }

            if (navigationTarget == null)
            {
                throw new InvalidOperationException(
                    "Result popup navigation target is not assigned.");
            }

            view.ValidateConfiguration();
            GameplayConfig config =
                serviceProvider.GetRequiredService<GameplayConfig>();
            return new ResultPopupPresenter(
                view,
                navigationTarget,
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                config.ReturnRoute,
                serviceProvider.GetRequiredService<
                    MissionRewardedAdClaimService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                serviceProvider.GetService<IGameplayLevels>());
        }
    }
}
