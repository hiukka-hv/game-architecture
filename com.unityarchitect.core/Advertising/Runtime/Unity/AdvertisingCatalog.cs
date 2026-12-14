using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [CreateAssetMenu(
        fileName = "AdvertisingCatalog",
        menuName = "Unity Architect/Advertising/Catalog")]
    public sealed class AdvertisingCatalog :
        ScriptableObject,
        IAdvertisingCatalog
    {
        [SerializeField]
        private AdvertisingPlacementAsset[] placements =
            Array.Empty<AdvertisingPlacementAsset>();

        [SerializeField]
        private UnityAdvertisingProviderFactoryAsset[] providers =
            Array.Empty<UnityAdvertisingProviderFactoryAsset>();

        private IReadOnlyList<AdvertisingPlacementDefinition>
            _cachedDefinitions;

        public IReadOnlyList<AdvertisingPlacementAsset> Placements =>
            placements ?? Array.Empty<AdvertisingPlacementAsset>();

        public IReadOnlyList<UnityAdvertisingProviderFactoryAsset> Providers =>
            providers ?? Array.Empty<UnityAdvertisingProviderFactoryAsset>();

        IReadOnlyList<AdvertisingPlacementDefinition>
            IAdvertisingCatalog.Placements => GetPlacements();

        public IReadOnlyList<AdvertisingPlacementDefinition> GetPlacements()
        {
            Validate();

            if (_cachedDefinitions != null)
            {
                return _cachedDefinitions;
            }

            var definitions =
                new AdvertisingPlacementDefinition[Placements.Count];

            for (int index = 0; index < Placements.Count; index++)
            {
                definitions[index] = Placements[index].CreateDefinition();
            }

            _cachedDefinitions = Array.AsReadOnly(definitions);
            return _cachedDefinitions;
        }

        public bool Contains(string placementKey)
        {
            if (string.IsNullOrWhiteSpace(placementKey))
            {
                return false;
            }

            string normalized = placementKey.Trim();

            for (int index = 0; index < Placements.Count; index++)
            {
                AdvertisingPlacementAsset placement = Placements[index];

                if (placement != null &&
                    string.Equals(
                        placement.PlacementKey,
                        normalized,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public bool Contains(AdvertisingPlacementAsset placement)
        {
            if (placement == null)
            {
                return false;
            }

            for (int index = 0; index < Placements.Count; index++)
            {
                if (ReferenceEquals(Placements[index], placement))
                {
                    return true;
                }
            }

            return false;
        }

        public void Validate()
        {
            if (Placements.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Advertising catalog '{name}' requires at least one placement asset.");
            }

            if (Providers.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Advertising catalog '{name}' requires at least one provider asset.");
            }

            HashSet<AdvertisingPlacementAsset> placementAssets = ValidatePlacementAssets();
            var bindingOwners = new Dictionary<AdvertisingPlacementAsset, UnityAdvertisingProviderFactoryAsset>();
            ValidateProviders(placementAssets, bindingOwners);

            foreach (AdvertisingPlacementAsset placement in placementAssets)
            {
                if (!bindingOwners.ContainsKey(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising placement '{placement.PlacementKey}' has no provider binding.");
                }
            }
        }

        private HashSet<AdvertisingPlacementAsset> ValidatePlacementAssets()
        {
            var placementAssets = new HashSet<AdvertisingPlacementAsset>();
            var placementKeys = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < Placements.Count; index++)
            {
                AdvertisingPlacementAsset placement = Placements[index]
                    ?? throw new InvalidOperationException(
                        $"Advertising catalog '{name}' placement at index {index} is missing.");
                placement.Validate();

                if (!placementAssets.Add(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' references placement '{placement.name}' more than once.");
                }

                if (!placementKeys.Add(placement.PlacementKey))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' contains duplicate placement key '{placement.PlacementKey}'.");
                }
            }

            return placementAssets;
        }

        private void ValidateProviders(
            HashSet<AdvertisingPlacementAsset> placementAssets,
            Dictionary<AdvertisingPlacementAsset, UnityAdvertisingProviderFactoryAsset> bindingOwners)
        {
            var providerAssets = new HashSet<UnityAdvertisingProviderFactoryAsset>();
            var providerTypes = new HashSet<Type>();

            for (int providerIndex = 0; providerIndex < Providers.Count; providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset provider = Providers[providerIndex]
                    ?? throw new InvalidOperationException(
                        $"Advertising catalog '{name}' provider at index {providerIndex} is missing.");

                if (!providerAssets.Add(provider))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' references provider '{provider.name}' more than once.");
                }

                if (!providerTypes.Add(provider.GetType()))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' contains more than one provider of type " +
                        $"'{provider.GetType().Name}'. Keep one provider asset per concrete provider type.");
                }

                provider.Validate(CollectBindings(provider, placementAssets, bindingOwners));
            }
        }

        private List<AdvertisingPlacementAsset> CollectBindings(
            UnityAdvertisingProviderFactoryAsset provider,
            HashSet<AdvertisingPlacementAsset> placementAssets,
            Dictionary<AdvertisingPlacementAsset, UnityAdvertisingProviderFactoryAsset> bindingOwners)
        {
            var routed = new List<AdvertisingPlacementAsset>();

            for (int bindingIndex = 0; bindingIndex < provider.Bindings.Count; bindingIndex++)
            {
                UnityAdvertisingProviderBinding binding = provider.Bindings[bindingIndex]
                    ?? throw new InvalidOperationException(
                        $"Advertising provider '{provider.name}' binding at index {bindingIndex} is missing.");
                AdvertisingPlacementAsset placement = binding.Placement;

                if (!placementAssets.Contains(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising provider '{provider.name}' binds a placement outside catalog '{name}'.");
                }

                if (bindingOwners.TryGetValue(placement, out UnityAdvertisingProviderFactoryAsset owner))
                {
                    throw new InvalidOperationException(
                        $"Advertising placement '{placement.PlacementKey}' is bound by both " +
                        $"'{owner.name}' and '{provider.name}'.");
                }

                bindingOwners.Add(placement, provider);
                routed.Add(placement);
            }

            return routed;
        }

        private void OnValidate()
        {
            _cachedDefinitions = null;
        }
    }
}
