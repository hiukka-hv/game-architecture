using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    [CreateAssetMenu(
        fileName = "PrivacyConfiguration",
        menuName = "Unity Architect/Privacy/Configuration")]
    public sealed class PrivacyConfiguration : ScriptableObject
    {
        [Tooltip(
            "When disabled, no consent provider UI is initialized. " +
            "Privacy resolves every catalog purpose as NotRequired so " +
            "dependent systems can continue initialization.")]
        [SerializeField]
        private bool consentFlowEnabled = true;

        [SerializeField]
        private PrivacyConsentCatalog catalog;

        [Tooltip(
            "The provider or composite provider that owns consent while " +
            "the flow is enabled. Its settings are preserved when disabled.")]
        [SerializeField]
        private UnityPrivacyConsentProviderFactoryAsset providerFactory;

        [Header("iOS tracking permission (ATT)")]
        [Tooltip("Ask the player for Apple's tracking permission before ads and analytics start. Leave it off when " +
            "an ads SDK asks by itself, such as with the AppLovin MAX consent flow on.")]
        [SerializeField]
        private bool askTrackingPermission;

        [Tooltip("Why the app asks, shown in Apple's prompt. An iOS build stops when the prompt is on without it.")]
        [SerializeField, TextArea(2, 4)]
        private string trackingUsageDescription = string.Empty;

        [Tooltip("The longest ads and analytics wait for the player's answer.")]
        [SerializeField, Min(1)]
        private int trackingPermissionTimeoutSeconds = 60;

        public bool ConsentFlowEnabled => consentFlowEnabled;

        public PrivacyConsentCatalog Catalog => catalog;

        public UnityPrivacyConsentProviderFactoryAsset ProviderFactory =>
            providerFactory;

        public bool AskTrackingPermission => askTrackingPermission;

        public string TrackingUsageDescription => trackingUsageDescription;

        public int TrackingPermissionTimeoutSeconds => trackingPermissionTimeoutSeconds;

        public void Validate()
        {
            if (catalog == null)
            {
                throw new InvalidOperationException(
                    $"Privacy configuration '{name}' requires a consent " +
                    "catalog.");
            }

            catalog.Validate();

            if (!consentFlowEnabled)
            {
                return;
            }

            if (providerFactory == null)
            {
                throw new InvalidOperationException(
                    $"Privacy configuration '{name}' requires a provider " +
                    "while Consent Flow is enabled.");
            }

            providerFactory.Validate(catalog);
            PrivacyConsentProviderFactoryValidation.ValidateCoverage(providerFactory, catalog);
        }
    }
}
