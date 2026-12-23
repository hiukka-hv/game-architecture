using System;
using Game.ApplicationRouting;
using Game.Rewards;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Creates the <see cref="LevelResultPopupPresenter"/> for the popup prefab it sits on.</summary>
    [DisallowMultipleComponent]
    public sealed class LevelResultPopupPresenterBinder : PresenterBinder
    {
        [SerializeField] private LevelResultPopupView view;
        [SerializeField] private LevelResultPopupNavigationTarget navigationTarget;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null || navigationTarget == null)
            {
                throw new InvalidOperationException("Level result popup view or navigation target is not assigned.");
            }

            view.ValidateConfiguration();
            GameplayConfig config = serviceProvider.GetRequiredService<GameplayConfig>();
            return new LevelResultPopupPresenter(
                view,
                navigationTarget,
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<IApplicationRouteNavigator>(),
                config.ResolveReturnRoute(
                    serviceProvider.GetRequiredService<ApplicationRoutingConfig>()),
                serviceProvider.GetRequiredService<IGameplayLevels>(),
                serviceProvider.GetRequiredService<ILogService>(),
                serviceProvider.GetRequiredService<ILevelWinInterstitial>(),
                config.ReturnHomeFromLevel,
                serviceProvider.GetService<IRewardPresentationService>(),
                serviceProvider.GetService<ILevelWinDouble>());
        }
    }
}
