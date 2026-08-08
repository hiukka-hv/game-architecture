using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [CreateAssetMenu(
        fileName = "AdvertisingRemovalPackage",
        menuName = "Unity Architect/Advertising/Removal Package")]
    public sealed class AdvertisingRemovalPackageAsset : ScriptableObject
    {
        [Tooltip(
            "Stable ownership key interpreted by the configured access " +
            "policy. The Entitlement policy treats this as an entitlement ID.")]
        [SerializeField]
        private string entitlementId;

        [SerializeField]
        private AdvertisingPlacementAsset[] removedPlacements =
            Array.Empty<AdvertisingPlacementAsset>();

        public string EntitlementId => entitlementId;

        public IReadOnlyList<AdvertisingPlacementAsset> RemovedPlacements =>
            removedPlacements ?? Array.Empty<AdvertisingPlacementAsset>();

        public void Validate()
        {
            RequireEntitlementId(entitlementId);

            if (removedPlacements == null || removedPlacements.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Advertising removal package '{name}' requires at least one placement.");
            }

            var placements = new HashSet<AdvertisingPlacementAsset>();

            for (int index = 0; index < removedPlacements.Length; index++)
            {
                AdvertisingPlacementAsset placement = removedPlacements[index]
                    ?? throw new InvalidOperationException(
                        $"Advertising removal package '{name}' placement at index {index} is missing.");

                placement.Validate();

                if (!placement.IsRemovable)
                {
                    throw new InvalidOperationException(
                        $"Advertising removal package '{name}' references non-removable placement '{placement.Id}'.");
                }

                if (!placements.Add(placement))
                {
                    throw new InvalidOperationException(
                        $"Advertising removal package '{name}' contains placement '{placement.Id}' more than once.");
                }
            }
        }

        internal static string RequireEntitlementId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    "Advertising removal package entitlement id cannot be empty.");
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new InvalidOperationException(
                        "Advertising removal package entitlement id cannot contain whitespace.");
                }
            }

            return normalized;
        }
    }
}
