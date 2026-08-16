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

        public bool ConsentFlowEnabled => consentFlowEnabled;

        public PrivacyConsentCatalog Catalog => catalog;

        public UnityPrivacyConsentProviderFactoryAsset ProviderFactory =>
            providerFactory;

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
            PrivacyConsentProviderFactoryValidation.ValidateCoverage(
                providerFactory,
                catalog);
        }
    }
}
