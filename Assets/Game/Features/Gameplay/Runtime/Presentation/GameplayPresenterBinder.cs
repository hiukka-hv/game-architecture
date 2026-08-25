using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.UINavigation;
using Game.Persistent.ApplicationUi.InAppNotifications;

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

            GameplayConfig config =
                serviceProvider.GetRequiredService<GameplayConfig>();
            MissionSensoryFeedback sensoryFeedback =
                new MissionSensoryFeedback(
                    serviceProvider.GetRequiredService<
                        IUiSensoryFeedbackService>());
            MissionResultRepository results =
                new MissionResultRepository(
                    serviceProvider.GetRequiredService<ISaveService>());
            MissionNotificationCoordinator notifications =
                new MissionNotificationCoordinator(
                    config.MissionConfig,
                    config.MissionSnapshotChannel,
                    serviceProvider.GetRequiredService<
                        IInAppNotificationService>(),
                    sensoryFeedback,
                    results,
                    serviceProvider.GetRequiredService<IUIPopupService>(),
                    config.ResultPopupRoute,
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
                config);
        }
    }
}
