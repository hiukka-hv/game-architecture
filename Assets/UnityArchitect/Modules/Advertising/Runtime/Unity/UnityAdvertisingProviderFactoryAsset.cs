using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class UnityAdvertisingProviderFactoryAsset :
        ScriptableObject
    {
        [SerializeField]
        private UnityAdvertisingProviderBinding[] bindings =
            Array.Empty<UnityAdvertisingProviderBinding>();

        public IReadOnlyList<UnityAdvertisingProviderBinding> Bindings =>
            bindings ?? Array.Empty<UnityAdvertisingProviderBinding>();

        public virtual Type AdAssetContractType =>
            typeof(AdvertisingPlacementAsset);

        protected virtual bool RequiresAdUnitId => true;

        public bool RequiresPlatformAdUnitId => RequiresAdUnitId;

        public virtual bool SupportsAdvertisingConsent => false;

        public abstract IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements);

        public virtual IAdvertisingConsentService CreateConsentService(
            IServiceProvider services)
        {
            throw new InvalidOperationException(
                $"Advertising provider '{name}' does not support Advertising consent.");
        }

        public virtual bool SupportsAdAssetType(Type adAssetType)
        {
            if (adAssetType == typeof(AdvertisingPlacementAsset) ||
                AdvertisingAdMetadata.GetFormat(adAssetType) == null)
            {
                return true;
            }

            AdvertisingProviderAdAttribute providerAd =
                AdvertisingAdMetadata.GetProviderAd(adAssetType);
            return providerAd != null &&
                   providerAd.ProviderType == GetType() &&
                   AdAssetContractType.IsAssignableFrom(adAssetType);
        }

        public virtual void Validate(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            if (placements == null || placements.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{name}' requires at least one placement.");
            }

            if (Bindings.Count != placements.Count)
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{name}' binding count does not match its routed placements.");
            }

            var expected = new HashSet<AdvertisingPlacementAsset>(placements);
            var seen = new HashSet<AdvertisingPlacementAsset>();
            var androidIds = new HashSet<string>(StringComparer.Ordinal);
            var appleIds = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < Bindings.Count; index++)
            {
                UnityAdvertisingProviderBinding binding = Bindings[index]
                    ?? throw new InvalidOperationException(
                        $"Advertising provider '{name}' binding at index {index} is missing.");
                binding.Validate(RequiresAdUnitId, name);
                AdvertisingPlacementAsset placement = binding.Placement;

                if (!expected.Contains(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising provider '{name}' binds placement '{placement.PlacementKey}' outside its route.");
                }

                if (!seen.Add(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising provider '{name}' binds placement '{placement.PlacementKey}' more than once.");
                }

                Type placementType = placement.GetType();

                if (!SupportsAdAssetType(placementType))
                {
                    throw new InvalidOperationException(
                        $"Advertising provider '{name}' does not support ad asset type '{placementType.Name}'.");
                }

                AdvertisingFormatAttribute format =
                    AdvertisingAdMetadata.GetFormat(placementType);

                if (format != null &&
                    (!string.Equals(
                        format.Key,
                        placement.FormatKey,
                        StringComparison.Ordinal) ||
                     format.Behavior != placement.Behavior))
                {
                    throw new InvalidOperationException(
                        $"Advertising placement '{placement.PlacementKey}' does not match its inherited format metadata '{format.DisplayName}'.");
                }

                AddUniqueId(
                    androidIds,
                    binding.AndroidAdUnitId,
                    "Android",
                    placement.PlacementKey);
                AddUniqueId(
                    appleIds,
                    binding.AppleAdUnitId,
                    "Apple",
                    placement.PlacementKey);
            }
        }

        protected UnityAdvertisingProviderBinding RequireBinding(
            AdvertisingPlacementAsset placement)
        {
            for (int index = 0; index < Bindings.Count; index++)
            {
                UnityAdvertisingProviderBinding binding = Bindings[index];

                if (binding != null &&
                    ReferenceEquals(binding.Placement, placement))
                {
                    return binding;
                }
            }

            throw new InvalidOperationException(
                $"Advertising provider '{name}' has no binding for placement '{placement?.PlacementKey}'.");
        }

        private static void AddUniqueId(
            HashSet<string> ids,
            string value,
            string platform,
            string placementKey)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();

            if (!ids.Add(normalized))
            {
                throw new InvalidOperationException(
                    $"Advertising placement '{placementKey}' reuses {platform} Ad Unit ID '{normalized}'.");
            }
        }
    }
}
