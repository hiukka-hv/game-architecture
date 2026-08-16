using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    [AdvertisingProviderAd(typeof(AdMobAdvertisingProviderFactoryAsset))]
    public sealed class AdMobNativeAdAsset :
        NativeAdAsset,
        IAdMobAdvertisingPlacement
    {
        [SerializeField] private AdMobNativeTemplate template =
            AdMobNativeTemplate.Small;
        [SerializeField] private Color backgroundColor = Color.white;
        [SerializeField] private AdMobAdvertisingRetrySettings retry = new();

        public AdMobAdvertisingPlacementOptions CreateOptions() =>
            AdMobAdvertisingPlacementOptions.Create(
                retry,
                PlacementKey,
                nativeTemplate: template,
                nativeBackgroundColor: backgroundColor);
    }
}
