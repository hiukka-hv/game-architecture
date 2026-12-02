using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed class MaxAdvertisingPlacementConfiguration
    {
        public string AndroidAdUnitId { get; }
        public string AppleAdUnitId { get; }
        public MaxAdvertisingPlacementOptions Options { get; }

        public MaxAdvertisingPlacementConfiguration(
            string androidAdUnitId,
            string appleAdUnitId,
            MaxAdvertisingPlacementOptions options)
        {
            AndroidAdUnitId = androidAdUnitId ?? string.Empty;
            AppleAdUnitId = appleAdUnitId ?? string.Empty;
            Options = options
                ?? throw new ArgumentNullException(nameof(options));
        }
    }
}
