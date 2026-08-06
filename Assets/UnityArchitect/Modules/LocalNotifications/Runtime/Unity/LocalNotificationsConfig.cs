using System;
using UnityEngine;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
    [CreateAssetMenu(
        fileName = "LocalNotificationsConfig",
        menuName = "Unity Architect/Local Notifications/Config")]
    public sealed class LocalNotificationsConfig : ScriptableObject
    {
        private const string DefaultRegistryKey =
            "local_notifications_registry";

        [Header("Ownership")]
        [SerializeField]
        [Tooltip(
            "Save key for logical-to-native notification ownership. " +
            "Changing it abandons the previous owned schedule registry.")]
        private string registryKey = DefaultRegistryKey;

        [Header("Android Channel")]
        [SerializeField]
        private string androidChannelId = "game_reminders";

        [SerializeField]
        private string androidChannelName = "Game reminders";

        [SerializeField]
        [TextArea]
        private string androidChannelDescription =
            "Optional reminders scheduled by the game.";

        [Header("Presentation")]
        [SerializeField]
        private bool alert = true;

        [SerializeField]
        private bool badge = true;

        [SerializeField]
        private bool sound = true;

        [SerializeField]
        private bool vibrate = true;

        public string RegistryKey => registryKey;
        public string AndroidChannelId => androidChannelId;
        public string AndroidChannelName => androidChannelName;
        public string AndroidChannelDescription => androidChannelDescription;
        public bool Alert => alert;
        public bool Badge => badge;
        public bool Sound => sound;
        public bool Vibrate => vibrate;

        public void Validate()
        {
            SaveKeyValidator.Validate(registryKey);
            Require(androidChannelId, nameof(androidChannelId), 100);
            Require(androidChannelName, nameof(androidChannelName), 100);
            Require(
                androidChannelDescription,
                nameof(androidChannelDescription),
                300);

            if (!alert && !badge && !sound && !vibrate)
            {
                throw new InvalidOperationException(
                    "Local Notifications must enable at least one " +
                    "presentation option.");
            }
        }

        private static void Require(
            string value,
            string fieldName,
            int maximumLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Local Notifications {fieldName} is required.");
            }

            if (value.Length > maximumLength)
            {
                throw new InvalidOperationException(
                    $"Local Notifications {fieldName} cannot exceed " +
                    $"{maximumLength} characters.");
            }
        }
    }
}
