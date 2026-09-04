using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Localization;

namespace Game.Settings
{
    [CreateAssetMenu(
        fileName = "SettingsNotificationConfig",
        menuName = "Game/Settings/Notification Config")]
    public sealed class SettingsNotificationConfig : ScriptableObject
    {
        [SerializeField]
        private string notificationId = "settings.daily_engagement";

        [SerializeField]
        private string group = "engagement";

        [SerializeField]
        [Range(0, 23)]
        private int dailyHour = 19;

        [SerializeField]
        [Range(0, 59)]
        private int dailyMinute;

        [SerializeField]
        [LocalizationKey]
        private string titleLocalizationKey =
            "notification.engagement.title";

        [SerializeField]
        [LocalizationKey]
        private string bodyLocalizationKey =
            "notification.engagement.body";

        [SerializeField]
        private string fallbackTitle = "Your next mission is ready";

        [SerializeField]
        [TextArea]
        private string fallbackBody = "Come back and continue your adventure.";

        public string NotificationId => notificationId ?? string.Empty;

        public LocalNotificationRequest CreateRequest(
            ILocalizationService localization)
        {
            if (localization == null)
            {
                throw new ArgumentNullException(nameof(localization));
            }

            Validate();
            return new LocalNotificationRequest(
                notificationId,
                localization.Get(titleLocalizationKey, fallbackTitle),
                localization.Get(bodyLocalizationKey, fallbackBody),
                LocalNotificationSchedule.Daily(dailyHour, dailyMinute),
                payload: "settings.daily_engagement",
                group: group);
        }

        public void Validate()
        {
            RequireLocalizationKey(
                titleLocalizationKey,
                nameof(titleLocalizationKey));
            RequireLocalizationKey(
                bodyLocalizationKey,
                nameof(bodyLocalizationKey));

            _ = new LocalNotificationRequest(
                notificationId,
                fallbackTitle,
                fallbackBody,
                LocalNotificationSchedule.Daily(dailyHour, dailyMinute),
                group: group);
        }

        private static void RequireLocalizationKey(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
            {
                throw new InvalidOperationException(
                    $"Notification localization key '{fieldName}' is invalid.");
            }
        }
    }
}
