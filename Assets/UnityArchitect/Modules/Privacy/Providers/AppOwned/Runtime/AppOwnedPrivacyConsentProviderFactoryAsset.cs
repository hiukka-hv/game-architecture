using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.AppOwned
{
    [CreateAssetMenu(
        fileName = "AppOwnedPrivacyProvider",
        menuName = "Unity Architect/Privacy/Providers/App Owned")]
    public sealed class AppOwnedPrivacyConsentProviderFactoryAsset :
        UnityPrivacyConsentProviderFactoryAsset
    {
        public const string DefaultPurposeId = "analytics";
        public const string DefaultStoragePrefix =
            "unityarchitect.privacy";

        [PrivacyPurposeIdAttribute]
        [SerializeField]
        private string purposeId = DefaultPurposeId;

        [Tooltip(
            "Changing this value invalidates the stored decision and makes " +
            "the purpose Unknown until the app records a new decision.")]
        [Min(1)]
        [SerializeField]
        private int policyVersion = 1;

        [Tooltip(
            "PlayerPrefs prefix used only for durable consent state. " +
            "Do not store personal data in this key.")]
        [SerializeField]
        private string storageKeyPrefix = DefaultStoragePrefix;

        public override IReadOnlyList<string> PurposeIds =>
            new[]
            {
                PrivacyPurposeId.Require(purposeId, nameof(purposeId))
            };

        public override PrivacyConsentInteractionMode InteractionMode =>
            PrivacyConsentInteractionMode.Passive;

        public override IPrivacyConsentProvider CreateProvider(
            IServiceProvider services,
            PrivacyConsentCatalog catalog)
        {
            Validate(catalog);
            return new AppOwnedPrivacyConsentProvider(
                purposeId,
                policyVersion,
                storageKeyPrefix);
        }

        public override void Validate(PrivacyConsentCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            catalog.Validate();
            string normalized = PrivacyPurposeId.Require(
                purposeId,
                nameof(purposeId));

            if (!catalog.Contains(normalized))
            {
                throw new InvalidOperationException(
                    $"App-owned Privacy purpose '{normalized}' is missing " +
                    $"from catalog '{catalog.name}'.");
            }

            if (policyVersion <= 0)
            {
                throw new InvalidOperationException(
                    "App-owned Privacy policy version must be positive.");
            }

            if (string.IsNullOrWhiteSpace(storageKeyPrefix))
            {
                throw new InvalidOperationException(
                    "App-owned Privacy storage key prefix cannot be empty.");
            }
        }
    }
}
