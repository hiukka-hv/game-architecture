using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public enum MaxAdvertisingAdViewPosition
    {
        TopLeft = 0,
        TopCenter = 1,
        TopRight = 2,
        Centered = 3,
        CenterLeft = 4,
        CenterRight = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8
    }

    [CreateAssetMenu(
        fileName = "MAXAdvertisingProvider",
        menuName = "Unity Architect/Advertising/Providers/MAX")]
    public sealed class MaxAdvertisingProviderFactoryAsset :
        UnityAdvertisingProviderFactoryAsset
    {
        public override Type PlacementAssetType =>
            typeof(MaxAdvertisingPlacementAsset);

        public override IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            Validate(placements);
            var options =
                new Dictionary<string, MaxAdvertisingPlacementOptions>(
                    StringComparer.Ordinal);

            for (int index = 0; index < placements.Count; index++)
            {
                var placement = (MaxAdvertisingPlacementAsset)placements[index];
                options.Add(placement.Id, placement.CreateOptions());
            }

            return new MaxAdvertisingGateway(options);
        }

        public override void Validate(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            base.Validate(placements);
            var androidIds = new HashSet<string>(StringComparer.Ordinal);
            var appleIds = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < placements.Count; index++)
            {
                if (!(placements[index] is MaxAdvertisingPlacementAsset placement))
                {
                    throw new InvalidOperationException(
                        $"MAX provider '{name}' received unsupported placement asset '{placements[index]?.name}'.");
                }

                placement.Validate();

                if (!ReferenceEquals(placement.ProviderFactory, this))
                {
                    throw new InvalidOperationException(
                        $"MAX placement '{placement.Id}' references another provider asset.");
                }

                if (placement.Enabled &&
                    string.IsNullOrEmpty(
                        MaxAdvertisingPlacement.SelectAdUnitId(placement)))
                {
                    throw new InvalidOperationException(
                        $"MAX placement '{placement.Id}' has no ad unit ID for the active build platform.");
                }

                AddUniqueId(
                    androidIds,
                    placement.AndroidAdUnitId,
                    "Android",
                    placement.Id);
                AddUniqueId(
                    appleIds,
                    placement.AppleAdUnitId,
                    "Apple",
                    placement.Id);
            }
        }

        private static void AddUniqueId(
            HashSet<string> ids,
            string value,
            string platform,
            string placementId)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();

            if (!ids.Add(normalized))
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementId}' reuses {platform} ad unit id '{normalized}'.");
            }
        }
    }
}
