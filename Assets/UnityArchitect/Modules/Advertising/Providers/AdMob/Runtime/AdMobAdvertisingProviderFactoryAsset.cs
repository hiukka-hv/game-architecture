using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public enum GoogleUmpDebugGeography
    {
        Disabled = 0,
        Eea = 1,
        RegulatedUsState = 3,
        Other = 4
    }

    [AdvertisingProvider("admob", "Google AdMob")]
    [CreateAssetMenu(
        fileName = "AdMobAdvertisingProvider",
        menuName = "Unity Architect/Advertising/Providers/AdMob")]
    public sealed class AdMobAdvertisingProviderFactoryAsset :
        UnityAdvertisingProviderFactoryAsset
    {
        [Header("Advertising Consent")]
        [Tooltip(
            "Marks the user as under the age of consent for the UMP " +
            "request. This does not configure COPPA ad-request flags.")]
        [SerializeField]
        private bool tagForUnderAgeOfConsent;

        [Tooltip(
            "Debug geography is applied only to the hashed test device IDs below.")]
        [SerializeField]
        private GoogleUmpDebugGeography debugGeography;

        [Tooltip(
            "Hashed device IDs printed by Google UMP. Keep production " +
            "devices out of this list.")]
        [SerializeField]
        private string[] testDeviceHashedIds = Array.Empty<string>();

        public bool TagForUnderAgeOfConsent => tagForUnderAgeOfConsent;

        public GoogleUmpDebugGeography DebugGeography => debugGeography;

        public IReadOnlyList<string> TestDeviceHashedIds =>
            CopyTestDeviceIds();

        public override bool SupportsAdvertisingConsent => true;

        public override Type AdAssetContractType =>
            typeof(IAdMobAdvertisingPlacement);

        public override IAdvertisingConsentService CreateConsentService(
            IServiceProvider services)
        {
            ValidateConsentConfiguration();
            return new GoogleUmpAdvertisingConsentService(
                tagForUnderAgeOfConsent,
                debugGeography,
                CopyTestDeviceIds());
        }

        public override IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            Validate(placements);
            var configurations =
                new Dictionary<string, AdMobAdvertisingPlacementConfiguration>(
                    StringComparer.Ordinal);

            for (int index = 0; index < placements.Count; index++)
            {
                AdvertisingPlacementAsset placement = placements[index];
                UnityAdvertisingProviderBinding binding =
                    RequireBinding(placement);
                IAdMobAdvertisingPlacement configured =
                    placement as IAdMobAdvertisingPlacement ??
                    throw new InvalidOperationException(
                        $"AdMob placement '{placement.PlacementKey}' does not provide AdMob options.");
                configurations.Add(
                    placement.PlacementKey,
                    new AdMobAdvertisingPlacementConfiguration(
                        binding.AndroidAdUnitId,
                        binding.AppleAdUnitId,
                        configured.CreateOptions()));
            }

            return new AdMobAdvertisingGateway(configurations);
        }

        public void ValidateConsentConfiguration()
        {
            if (!Enum.IsDefined(
                    typeof(GoogleUmpDebugGeography),
                    debugGeography))
            {
                throw new InvalidOperationException(
                    "Google UMP debug geography is invalid.");
            }

            if (debugGeography != GoogleUmpDebugGeography.Disabled &&
                CopyTestDeviceIds().Length == 0)
            {
                throw new InvalidOperationException(
                    "Google UMP debug geography requires at least one " +
                    "hashed test device ID.");
            }
        }

        private string[] CopyTestDeviceIds()
        {
            if (testDeviceHashedIds == null ||
                testDeviceHashedIds.Length == 0)
            {
                return Array.Empty<string>();
            }

            var unique = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0;
                 index < testDeviceHashedIds.Length;
                 index++)
            {
                string value = testDeviceHashedIds[index];

                if (!string.IsNullOrWhiteSpace(value))
                {
                    unique.Add(value.Trim());
                }
            }

            var result = new string[unique.Count];
            unique.CopyTo(result);
            Array.Sort(result, StringComparer.Ordinal);
            return result;
        }
    }
}
