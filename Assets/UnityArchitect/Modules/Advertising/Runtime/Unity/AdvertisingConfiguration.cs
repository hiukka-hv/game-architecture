using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [CreateAssetMenu(
        fileName = "AdvertisingConfiguration",
        menuName = "Unity Architect/Advertising/Configuration")]
    public sealed class AdvertisingConfiguration : ScriptableObject
    {
        [SerializeField]
        private AdvertisingCatalog catalog;

        [SerializeField]
        private bool consentEnabled;

        [SerializeField]
        private UnityAdvertisingProviderFactoryAsset primaryConsentProvider;

        [SerializeField]
        private UnityAdvertisingAccessPolicyFactoryAsset accessPolicyFactory;

        public AdvertisingCatalog Catalog => catalog;
        public bool ConsentEnabled => consentEnabled;

        public UnityAdvertisingProviderFactoryAsset PrimaryConsentProvider =>
            primaryConsentProvider;

        public UnityAdvertisingAccessPolicyFactoryAsset AccessPolicyFactory =>
            accessPolicyFactory;

        public void Validate()
        {
            if (catalog == null)
            {
                throw new InvalidOperationException(
                    $"Advertising configuration '{name}' requires a catalog.");
            }

            catalog.Validate();
            accessPolicyFactory?.Validate(catalog);

            if (!consentEnabled)
            {
                return;
            }

            if (primaryConsentProvider == null)
            {
                throw new InvalidOperationException(
                    $"Advertising configuration '{name}' has consent enabled but no Primary Consent Provider.");
            }

            bool belongsToCatalog = false;

            for (int index = 0; index < catalog.Providers.Count; index++)
            {
                if (ReferenceEquals(
                        catalog.Providers[index],
                        primaryConsentProvider))
                {
                    belongsToCatalog = true;
                    break;
                }
            }

            if (!belongsToCatalog)
            {
                throw new InvalidOperationException(
                    $"Primary Consent Provider '{primaryConsentProvider.name}' is not registered in Advertising catalog '{catalog.name}'.");
            }

            if (!primaryConsentProvider.SupportsAdvertisingConsent)
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{primaryConsentProvider.name}' does not implement an Advertising consent service.");
            }
        }
    }
}
