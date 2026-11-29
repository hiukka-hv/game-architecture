using System;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Input;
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

        [SerializeField, PopupRoute]
        private string shopPopupRoute;

        [SerializeField]
        private ApplicationRoute startRoute;

        [SerializeField, InputMapId]
        private string inputMapId = "Menu";

        [SerializeField, InputActionId(nameof(inputMapId))]
        private string startActionId = "Start";

        [Tooltip("System back (Android back, Escape): closes the top popup, then leaves the app from the root Menu.")]
        [SerializeField, InputActionId(nameof(inputMapId))]
        private string backActionId = "Back";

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
                serviceProvider.GetRequiredService<
                    IApplicationRouteNavigator>(),
                serviceProvider.GetRequiredService<IInputService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                startRoute,
                inputMapId,
                startActionId,
                settingsPopupRoute,
                shopPopupRoute,
                backActionId);
        }
    }
}
