using System;
using UnityEngine;
using UnityArchitect.Systems.LocalNotifications;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
    [CreateAssetMenu(
        fileName = "LocalNotification",
        menuName = "Unity Architect/Local Notifications/Notification Template")]
    public sealed class LocalNotificationTemplate : ScriptableObject
    {
        public const int MaximumIdLength =
            LocalNotificationRequest.MaximumIdLength;

        [SerializeField]
        [Tooltip(
            "Stable logical identifier. Renaming this asset does not change " +
            "scheduled-notification ownership.")]
        private string notificationId = "notification";

        [SerializeField]
        private string defaultTitle = "Notification";

        [SerializeField]
        [TextArea]
        private string defaultBody = "Notification content";

        [SerializeField]
        [Min(0)]
        private int badge;

        [SerializeField]
        private bool showInForeground;

        [SerializeField]
        private string group = string.Empty;

        [SerializeField]
        private LocalNotificationSchedulePreset defaultSchedule =
            new LocalNotificationSchedulePreset();

        public string NotificationId => notificationId ?? string.Empty;
        public string DefaultTitle => defaultTitle ?? string.Empty;
        public string DefaultBody => defaultBody ?? string.Empty;
        public int Badge => badge;
        public bool ShowInForeground => showInForeground;
        public string Group => group ?? string.Empty;
        public LocalNotificationSchedulePreset DefaultSchedule =>
            defaultSchedule ??= new LocalNotificationSchedulePreset();

        public LocalNotificationContent DefaultContent =>
            new LocalNotificationContent(DefaultTitle, DefaultBody);

        public LocalNotificationRequest CreateRequest(string payload = "")
        {
            return CreateRequest(DefaultSchedule.CreateSchedule(), payload);
        }

        public LocalNotificationRequest CreateRequest(
            LocalNotificationContent content,
            string payload = "")
        {
            return CreateRequest(
                content,
                DefaultSchedule.CreateSchedule(),
                payload);
        }

        public LocalNotificationRequest CreateRequest(
            LocalNotificationSchedule schedule,
            string payload = "")
        {
            return CreateRequest(DefaultContent, schedule, payload);
        }

        public LocalNotificationRequest CreateRequest(
            LocalNotificationContent content,
            LocalNotificationSchedule schedule,
            string payload = "")
        {
            return new LocalNotificationRequest(
                NotificationId,
                content,
                schedule,
                payload,
                badge,
                showInForeground,
                Group);
        }

        public void Validate()
        {
            CreateRequest(
                LocalNotificationSchedule.After(TimeSpan.FromSeconds(1)));
            DefaultSchedule.Validate();
        }
    }
}
