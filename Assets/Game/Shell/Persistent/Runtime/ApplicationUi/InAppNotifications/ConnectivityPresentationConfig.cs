using System;
using Game.Persistent.Network;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [CreateAssetMenu(
        fileName = "ConnectivityPresentationConfig",
        menuName = "Game/Application UI/Connectivity Presentation Config")]
    public sealed class ConnectivityPresentationConfig : ScriptableObject
    {
        [SerializeField]
        private ConnectivityAccessPolicy accessPolicy;

        [Min(0f)]
        [SerializeField]
        private float lossGraceSeconds = 1.5f;

        [SerializeField]
        private bool showRecoveryToast = true;

        [Min(0.1f)]
        [SerializeField]
        private float preferredReminderIntervalSeconds = 15f;

        [LocalizationKey]
        [SerializeField]
        private string unavailableMessageKey =
            "ui.system.network.no_connection";

        [LocalizationKey]
        [SerializeField]
        private string restoredMessageKey =
            "ui.system.network.restored";

        [LocalizationKey]
        [SerializeField]
        private string requiredTitleKey =
            "ui.system.network.required.title";

        [LocalizationKey]
        [SerializeField]
        private string requiredMessageKey =
            "ui.system.network.required.message";

        [LocalizationKey]
        [SerializeField]
        private string retryActionKey =
            "ui.system.network.retry";

        public ConnectivityAccessPolicy AccessPolicy => accessPolicy;
        public float LossGraceSeconds => lossGraceSeconds;
        public bool ShowRecoveryToast => showRecoveryToast;
        public float PreferredReminderIntervalSeconds =>
            preferredReminderIntervalSeconds;
        public string UnavailableMessageKey => unavailableMessageKey;
        public string RestoredMessageKey => restoredMessageKey;
        public string RequiredTitleKey => requiredTitleKey;
        public string RequiredMessageKey => requiredMessageKey;
        public string RetryActionKey => retryActionKey;

        public void Validate()
        {
            if (accessPolicy == null)
            {
                throw new InvalidOperationException(
                    "Connectivity presentation requires an access policy.");
            }

            accessPolicy.Validate();

            if (float.IsNaN(lossGraceSeconds) ||
                float.IsInfinity(lossGraceSeconds) ||
                lossGraceSeconds < 0f)
            {
                throw new InvalidOperationException(
                    "Connectivity loss grace must be finite and non-negative.");
            }

            if (float.IsNaN(preferredReminderIntervalSeconds) ||
                float.IsInfinity(preferredReminderIntervalSeconds) ||
                preferredReminderIntervalSeconds <= 0f)
            {
                throw new InvalidOperationException(
                    "Connectivity preferred reminder interval must be " +
                    "finite and greater than zero.");
            }

            if (string.IsNullOrWhiteSpace(unavailableMessageKey))
            {
                throw new InvalidOperationException(
                    "Connectivity unavailable localization key is required.");
            }

            if (showRecoveryToast &&
                string.IsNullOrWhiteSpace(restoredMessageKey))
            {
                throw new InvalidOperationException(
                    "Connectivity restored localization key is required.");
            }

            if (string.IsNullOrWhiteSpace(requiredTitleKey) ||
                string.IsNullOrWhiteSpace(requiredMessageKey) ||
                string.IsNullOrWhiteSpace(retryActionKey))
            {
                throw new InvalidOperationException(
                    "Connectivity required title, message, and retry " +
                    "localization keys are required.");
            }
        }
    }
}
