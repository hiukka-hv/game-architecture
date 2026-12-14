using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using Game.ApplicationRouting;
using Game.Gameplay;

namespace Game.Mission
{
    [DisallowMultipleComponent]
    public sealed class LosePopupPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private LosePopupView view;

        [SerializeField]
        private ResultPopupNavigationTarget navigationTarget;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Lose popup view is not assigned.");
            }

            if (navigationTarget == null)
            {
                throw new InvalidOperationException("Lose popup navigation target is not assigned.");
            }

            view.ValidateConfiguration();
            return new LosePopupPresenter(
                view,
                navigationTarget,
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<IApplicationRouteNavigator>(),
                serviceProvider.GetRequiredService<GameplayConfig>().ResolveReturnRoute(
                    serviceProvider.GetRequiredService<ApplicationRoutingConfig>()),
                serviceProvider.GetRequiredService<IGameplayLevels>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
