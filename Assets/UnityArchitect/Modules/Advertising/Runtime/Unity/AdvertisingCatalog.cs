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
        private AdvertisingRemovalPackageAsset[] removalPackages =
            Array.Empty<AdvertisingRemovalPackageAsset>();

        private IReadOnlyList<AdvertisingPlacementDefinition>
            _cachedDefinitions;

        public IReadOnlyList<AdvertisingPlacementAsset> Placements =>
            placements ?? Array.Empty<AdvertisingPlacementAsset>();

        public IReadOnlyList<AdvertisingRemovalPackageAsset> RemovalPackages =>
            removalPackages ?? Array.Empty<AdvertisingRemovalPackageAsset>();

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
                new AdvertisingPlacementDefinition[placements.Length];

            for (int index = 0; index < placements.Length; index++)
            {
                definitions[index] = placements[index].CreateDefinition();
            }

            _cachedDefinitions = Array.AsReadOnly(definitions);
            return _cachedDefinitions;
        }

        public bool Contains(string placementId)
        {
            if (string.IsNullOrWhiteSpace(placementId) || placements == null)
            {
                return false;
            }

            string normalized = placementId.Trim();

            for (int index = 0; index < placements.Length; index++)
            {
                AdvertisingPlacementAsset placement = placements[index];

                if (placement != null &&
                    string.Equals(
                        placement.Id,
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
            if (placement == null || placements == null)
            {
                return false;
            }

            for (int index = 0; index < placements.Length; index++)
            {
                if (ReferenceEquals(placements[index], placement))
                {
                    return true;
                }
            }

            return false;
        }

        public void Validate()
        {
            if (placements == null || placements.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Advertising catalog '{name}' requires at least one placement asset.");
            }

            var assets = new HashSet<AdvertisingPlacementAsset>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var providerPlacements =
                new Dictionary<UnityAdvertisingProviderFactoryAsset,
                    List<AdvertisingPlacementAsset>>();

            for (int index = 0; index < placements.Length; index++)
            {
                AdvertisingPlacementAsset placement = placements[index]
                    ?? throw new InvalidOperationException(
                        $"Advertising catalog '{name}' placement at index {index} is missing.");

                placement.Validate();

                if (!assets.Add(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' references placement asset '{placement.name}' more than once.");
                }

                if (!ids.Add(placement.Id))
                {
                    throw new InvalidOperationException(
                        $"Advertising catalog '{name}' contains duplicate placement id '{placement.Id}'.");
                }

                if (!providerPlacements.TryGetValue(
                        placement.ProviderFactory,
                        out List<AdvertisingPlacementAsset> group))
                {
                    group = new List<AdvertisingPlacementAsset>();
                    providerPlacements.Add(placement.ProviderFactory, group);
                }

                group.Add(placement);
            }

            foreach (KeyValuePair<UnityAdvertisingProviderFactoryAsset,
                         List<AdvertisingPlacementAsset>> pair
                     in providerPlacements)
            {
                pair.Key.Validate(pair.Value);
            }

            ValidateRemovalPackages(assets);
        }

        private void ValidateRemovalPackages(
            HashSet<AdvertisingPlacementAsset> catalogPlacements)
        {
            var packages = new HashSet<AdvertisingRemovalPackageAsset>();
            var entitlementIds = new HashSet<string>(StringComparer.Ordinal);
            var removablePlacements = new HashSet<AdvertisingPlacementAsset>();

            if (removalPackages != null)
            {
                for (int packageIndex = 0;
                     packageIndex < removalPackages.Length;
                     packageIndex++)
                {
                    AdvertisingRemovalPackageAsset package =
                        removalPackages[packageIndex]
                        ?? throw new InvalidOperationException(
                            $"Advertising catalog '{name}' removal package at index {packageIndex} is missing.");

                    package.Validate();

                    if (!packages.Add(package))
                    {
                        throw new InvalidOperationException(
                            $"Advertising catalog '{name}' references removal package '{package.name}' more than once.");
                    }

                    string entitlementId =
                        AdvertisingRemovalPackageAsset.RequireEntitlementId(
                            package.EntitlementId);

                    if (!entitlementIds.Add(entitlementId))
                    {
                        throw new InvalidOperationException(
                            $"Advertising catalog '{name}' contains duplicate removal entitlement '{entitlementId}'.");
                    }

                    for (int placementIndex = 0;
                         placementIndex < package.RemovedPlacements.Count;
                         placementIndex++)
                    {
                        AdvertisingPlacementAsset placement =
                            package.RemovedPlacements[placementIndex];

                        if (!catalogPlacements.Contains(placement))
                        {
                            throw new InvalidOperationException(
                                $"Advertising removal package '{package.name}' references placement '{placement.name}' outside catalog '{name}'.");
                        }

                        removablePlacements.Add(placement);
                    }
                }
            }

            foreach (AdvertisingPlacementAsset placement in catalogPlacements)
            {
                if (placement.IsRemovable &&
                    !removablePlacements.Contains(placement))
                {
                    throw new InvalidOperationException(
                        $"Removable advertising placement '{placement.Id}' is not assigned to a removal package.");
                }
            }
        }

        private void OnValidate()
        {
            _cachedDefinitions = null;
        }
    }
}
