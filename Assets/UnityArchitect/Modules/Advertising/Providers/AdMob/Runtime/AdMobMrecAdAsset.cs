using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    [AdvertisingProviderAd(typeof(AdMobAdvertisingProviderFactoryAsset))]
    public sealed class AdMobMrecAdAsset :
        MrecAdAsset,
        IAdMobAdvertisingPlacement
    {
        [SerializeField] private AdMobAdvertisingAdViewPosition position =
            AdMobAdvertisingAdViewPosition.Bottom;
        [SerializeField] private AdMobAdvertisingRetrySettings retry = new();

        public AdMobAdvertisingPlacementOptions CreateOptions() =>
            AdMobAdvertisingPlacementOptions.Create(
                retry,
                PlacementKey,
                position,
                false);
    }
}
