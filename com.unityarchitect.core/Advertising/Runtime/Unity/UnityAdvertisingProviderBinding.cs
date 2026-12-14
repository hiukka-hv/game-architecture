using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [Serializable]
    public sealed class UnityAdvertisingProviderBinding
    {
        [SerializeField]
        private AdvertisingPlacementAsset placement;

        [SerializeField]
        private string androidAdUnitId;

        [SerializeField]
        private string appleAdUnitId;

        public AdvertisingPlacementAsset Placement => placement;
        public string AndroidAdUnitId => androidAdUnitId ?? string.Empty;
        public string AppleAdUnitId => appleAdUnitId ?? string.Empty;

        internal void Validate(bool requireAdUnitId, string providerName)
        {
            if (placement == null)
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{providerName}' contains a binding without a placement.");
            }

            placement.Validate();
            ValidateAdUnitId(AndroidAdUnitId, "Android");
            ValidateAdUnitId(AppleAdUnitId, "Apple");

            if (requireAdUnitId &&
                string.IsNullOrWhiteSpace(AndroidAdUnitId) &&
                string.IsNullOrWhiteSpace(AppleAdUnitId))
            {
                throw new InvalidOperationException(
                    $"Advertising provider '{providerName}' placement '{placement.PlacementKey}' requires an Android or Apple Ad Unit ID.");
            }
        }

        private static void ValidateAdUnitId(string value, string platform)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new InvalidOperationException(
                        $"Advertising {platform} Ad Unit ID cannot contain whitespace.");
                }
            }
        }
    }
}
