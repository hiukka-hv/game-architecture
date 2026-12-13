using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Time;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class PausePopupPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private PausePopupView view;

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
                    "Pause popup view is not assigned.");
            }

            view.ValidateConfiguration();
            GameplayConfig config =
                serviceProvider.GetRequiredService<GameplayConfig>();
            return new PausePopupPresenter(
                view,
                serviceProvider.GetRequiredService<IGameClock>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                config.ResolveReturnRoute(serviceProvider.GetRequiredService<ApplicationRoutingConfig>()),
                serviceProvider.GetRequiredService<IGameplayLevels>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
