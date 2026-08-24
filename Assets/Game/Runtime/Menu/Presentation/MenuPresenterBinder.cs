using System;
using Game.Gameplay;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Menu
{
    [DisallowMultipleComponent]
    public sealed class MenuPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private MenuView view;

        [SerializeField, PopupRoute]
        private string settingsPopupRoute;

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
                    "Menu view is not assigned.");
            }

            return new MenuPresenter(
                view,
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<IGameplayFlow>(),
                serviceProvider.GetRequiredService<IInputService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                serviceProvider.GetRequiredService<GameplayConfig>(),
                settingsPopupRoute);
        }
    }
}
