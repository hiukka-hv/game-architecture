using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;

namespace Game.Persistent.Analytics.Consent
{
    [CreateAssetMenu(
        fileName = "AnalyticsConsentPresentationConfig",
        menuName = "Game/Analytics/Consent Presentation Config")]
    public sealed class AnalyticsConsentPresentationConfig : ScriptableObject
    {
        [LocalizationKey]
        [SerializeField]
        private string titleKey = "ui.analytics.consent.title";

        [LocalizationKey]
        [SerializeField]
        private string messageKey = "ui.analytics.consent.message";

        [LocalizationKey]
        [SerializeField]
        private string allowActionKey = "ui.analytics.consent.allow";

        [LocalizationKey]
        [SerializeField]
        private string declineActionKey = "ui.analytics.consent.decline";

        public string TitleKey => titleKey;
        public string MessageKey => messageKey;
        public string AllowActionKey => allowActionKey;
        public string DeclineActionKey => declineActionKey;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(titleKey) ||
                string.IsNullOrWhiteSpace(messageKey) ||
                string.IsNullOrWhiteSpace(allowActionKey) ||
                string.IsNullOrWhiteSpace(declineActionKey))
            {
                throw new InvalidOperationException(
                    "Analytics consent title, message, allow, and decline " +
                    "localization keys are required.");
            }
        }
    }
}
