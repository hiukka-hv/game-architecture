using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;

namespace Game.Settings
{
    [DisallowMultipleComponent]
    public sealed class NotificationSettingsPresenterBinder : PresenterBinder
    {
        [SerializeField]
        private NotificationSettingsView view;

        [SerializeField]
        private SettingsNotificationConfig config;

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
                    "Notification settings view is not assigned.");
            }

            if (config == null)
            {
                throw new InvalidOperationException(
                    "Notification settings config is not assigned.");
            }

            config.Validate();
            return new NotificationSettingsPresenter(
                view,
                serviceProvider.GetRequiredService<
                    ILocalNotificationService>(),
                serviceProvider.GetRequiredService<ILocalizationService>(),
                config,
                serviceProvider.GetRequiredService<ILogService>());
        }
    }
}
