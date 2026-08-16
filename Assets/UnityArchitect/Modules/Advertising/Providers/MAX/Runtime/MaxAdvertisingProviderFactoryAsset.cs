using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [AdvertisingProvider("applovin_max", "AppLovin MAX")]
    [CreateAssetMenu(
        fileName = "MAXAdvertisingProvider",
        menuName = "Unity Architect/Advertising/Providers/MAX")]
    public sealed class MaxAdvertisingProviderFactoryAsset :
        UnityAdvertisingProviderFactoryAsset
    {
        [Header("Advertising Consent")]
        [Tooltip(
            "HTTPS Privacy Policy URL copied to MAX ProjectSettings before build.")]
        [SerializeField]
        private string privacyPolicyUrl = string.Empty;

        [Tooltip(
            "Optional HTTPS Terms of Service URL copied to MAX ProjectSettings before build.")]
        [SerializeField]
        private string termsOfServiceUrl = string.Empty;

        [SerializeField]
        private bool showTermsAndPrivacyPolicyAlertInGdpr;

        [Tooltip("MAX consent geography override used only for testing.")]
        [SerializeField]
        private MaxSdkBase.ConsentFlowUserGeography debugGeography;

        public string PrivacyPolicyUrl => privacyPolicyUrl?.Trim() ??
                                          string.Empty;

        public string TermsOfServiceUrl => termsOfServiceUrl?.Trim() ??
                                           string.Empty;

        public bool ShowTermsAndPrivacyPolicyAlertInGdpr =>
            showTermsAndPrivacyPolicyAlertInGdpr;

        public MaxSdkBase.ConsentFlowUserGeography DebugGeography =>
            debugGeography;

        public override bool SupportsAdvertisingConsent => true;

        public override System.Type AdAssetContractType =>
            typeof(IMaxAdvertisingPlacement);

        public override IAdvertisingConsentService CreateConsentService(
            IServiceProvider services)
        {
            return new MaxAdvertisingConsentService();
        }

        public override IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            Validate(placements);
            var configurations =
                new Dictionary<string, MaxAdvertisingPlacementConfiguration>(
                    StringComparer.Ordinal);

            for (int index = 0; index < placements.Count; index++)
            {
                AdvertisingPlacementAsset placement = placements[index];
                UnityAdvertisingProviderBinding binding =
                    RequireBinding(placement);
                MaxAdvertisingPlacementOptions options =
                    placement is IMaxAdvertisingPlacement configured
                        ? configured.CreateOptions()
                        : MaxAdvertisingPlacementOptions.Default();
                configurations.Add(
                    placement.PlacementKey,
                    new MaxAdvertisingPlacementConfiguration(
                        binding.AndroidAdUnitId,
                        binding.AppleAdUnitId,
                        options));
            }

            return new MaxAdvertisingGateway(configurations);
        }
    }
}
