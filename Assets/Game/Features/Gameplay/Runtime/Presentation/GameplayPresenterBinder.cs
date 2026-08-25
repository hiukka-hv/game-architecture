using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;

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

            return new GameplayPresenter(
                view,
                sceneContext,
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                serviceProvider.GetRequiredService<IGameplayRouteHost>(),
                serviceProvider.GetRequiredService<IInputService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                serviceProvider.GetRequiredService<GameplayConfig>());
        }
    }
}
