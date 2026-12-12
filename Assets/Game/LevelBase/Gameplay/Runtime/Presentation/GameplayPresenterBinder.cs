using System;
using Game.ApplicationRouting;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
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
            GameplayConfig config =
                serviceProvider.GetRequiredService<GameplayConfig>();
            var presenter = new GameplayPresenter(
                view,
                sceneContext,
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                serviceProvider.GetRequiredService<IGameplayRouteHost>(),
                serviceProvider.GetRequiredService<IInputService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                config,
                config.ResolveReturnRoute(serviceProvider.GetRequiredService<ApplicationRoutingConfig>()));

            // Mode HUDs reach the route's pause and return-to-menu through the scene services.
            sceneContext.SceneServices = new GameplayServices(serviceProvider, presenter);
            return presenter;
        }
    }
}
