using System;
using Game.ApplicationRouting;
using Game.Persistent;
using Game.Persistent.ApplicationUi.InAppNotifications;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class GameplayPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private GameplayView view;

        [SerializeField]
        private GameplaySceneContext sceneContext;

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
                    "Gameplay view is not assigned.");
            }

            view.ValidateConfiguration();

            if (sceneContext == null)
            {
                throw new InvalidOperationException(
                    "Gameplay scene context is not assigned.");
            }

            sceneContext.ValidateConfiguration();
            sceneContext.LevelProgress = serviceProvider.GetRequiredService<GamePlayerProgressService>();
            sceneContext.SceneServices = serviceProvider;

            GameplayConfig config =
                serviceProvider.GetRequiredService<GameplayConfig>();
            MissionModeConfig mission =
                serviceProvider.GetRequiredService<MissionModeConfig>();
            MissionSensoryFeedback sensoryFeedback =
                new MissionSensoryFeedback(
                    serviceProvider.GetRequiredService<
                        IUiSensoryFeedbackService>());
            MissionNotificationCoordinator notifications =
                new MissionNotificationCoordinator(
                    mission.MissionConfig,
                    mission.MissionSnapshotChannel,
                    serviceProvider.GetRequiredService<
                        IInAppNotificationService>(),
                    sensoryFeedback,
                    serviceProvider.GetRequiredService<
                        MissionResultRepository>(),
                    serviceProvider.GetRequiredService<IUIPopupService>(),
                    config.WinPopupRoute,
                    config.LosePopupRoute,
                    serviceProvider.GetRequiredService<ILogService>());

            return new GameplayPresenter(
                view,
                sceneContext,
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                serviceProvider.GetRequiredService<IGameplayRouteHost>(),
                serviceProvider.GetRequiredService<IInputService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILocalizationService>(),
                serviceProvider.GetRequiredService<MissionSessionFactory>(),
                notifications,
                serviceProvider.GetRequiredService<ILogService>(),
                config,
                mission);
        }
    }
}
