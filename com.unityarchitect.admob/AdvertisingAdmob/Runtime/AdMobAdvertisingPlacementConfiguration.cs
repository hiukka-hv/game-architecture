using System;
using GoogleMobileAds.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed class AdMobAdvertisingPlacementConfiguration
    {
        public string AndroidAdUnitId { get; }
        public string AppleAdUnitId { get; }
        public AdMobAdvertisingPlacementOptions Options { get; }

        public AdMobAdvertisingPlacementConfiguration(
            string androidAdUnitId,
            string appleAdUnitId,
            AdMobAdvertisingPlacementOptions options)
        {
            AndroidAdUnitId = androidAdUnitId ?? string.Empty;
            AppleAdUnitId = appleAdUnitId ?? string.Empty;
            Options = options ?? throw new ArgumentNullException(nameof(options));
        }
    }
}
