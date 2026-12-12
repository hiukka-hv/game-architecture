using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.UINavigation;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class SettingsPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private SettingsView view;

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
                    "Settings view is not assigned.");
            }

            return new SettingsPresenter(
                view,
                serviceProvider.GetRequiredService<GameSettings>(),
                serviceProvider.GetRequiredService<
                    IGameSettingsPersistence>(),
                serviceProvider.GetRequiredService<
                    ILocalizationService>(),
                serviceProvider.GetRequiredService<IQualityService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
