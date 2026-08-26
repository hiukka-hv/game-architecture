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

        [LocalizationKey]
        [SerializeField]
        private string unavailableMessageKey =
            "ui.system.network.no_connection";

        [LocalizationKey]
        [SerializeField]
        private string restoredMessageKey =
            "ui.system.network.restored";

        public ConnectivityAccessPolicy AccessPolicy => accessPolicy;
        public float LossGraceSeconds => lossGraceSeconds;
        public bool ShowRecoveryToast => showRecoveryToast;
        public string UnavailableMessageKey => unavailableMessageKey;
        public string RestoredMessageKey => restoredMessageKey;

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
        }
    }
}
