using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.AppLovinMAX
{
    [CreateAssetMenu(
        fileName = "AppLovinMaxPrivacyProvider",
        menuName = "Unity Architect/Privacy/Providers/AppLovin MAX")]
    public sealed class AppLovinMaxPrivacyConsentProviderFactoryAsset :
        UnityPrivacyConsentProviderFactoryAsset
    {
        public const string DefaultPurposeId = "ads_personalization";

        [Tooltip(
            "Catalog purpose governed by MAX's GDPR consent state. " +
            "This provider intentionally does not claim Analytics consent.")]
        [SerializeField]
        private string purposeId = DefaultPurposeId;

        public override IPrivacyConsentProvider CreateProvider(
            IServiceProvider services)
        {
            return new AppLovinMaxPrivacyConsentProvider(
                PrivacyPurposeId.Require(purposeId, nameof(purposeId)));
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

            if (catalog.Purposes.Count != 1 ||
                !string.Equals(
                    catalog.Purposes[0].Id,
                    normalized,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"AppLovin MAX Privacy provider requires a catalog " +
                    $"containing only purpose '{normalized}'. MAX CMP " +
                    "must not be used as proof of Analytics consent.");
            }
        }
    }
}
