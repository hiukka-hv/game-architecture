using System;
using UnityArchitect.Platforms.Unity.Localization;
using UnityEngine;

namespace Game.Settings
{
    [Serializable]
    public sealed class RestorePurchasesMessages
    {
        [SerializeField, LocalizationKey, Tooltip("Restored packs wait for the player to claim them.")]
        private string claimReadyKey = "ui.settings.restore.claim_ready";

        [SerializeField, LocalizationKey, Tooltip("The store holds nothing this save has not received.")]
        private string nothingKey = "ui.settings.restore.nothing";

        [SerializeField, LocalizationKey, Tooltip("The store has not answered yet; packs may still arrive.")]
        private string pendingKey = "ui.shop.status.restore_requested";

        [SerializeField, LocalizationKey, Tooltip("The store refused, or the player cancelled its sign-in.")]
        private string failedKey = "ui.shop.status.restore_failed";

        public string ClaimReadyKey => claimReadyKey;
        public string NothingKey => nothingKey;
        public string PendingKey => pendingKey;
        public string FailedKey => failedKey;
    }
}
