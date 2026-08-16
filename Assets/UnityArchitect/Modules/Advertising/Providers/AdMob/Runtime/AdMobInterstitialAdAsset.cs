using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    [AdvertisingProviderAd(typeof(AdMobAdvertisingProviderFactoryAsset))]
    public sealed class AdMobInterstitialAdAsset :
        InterstitialAdAsset,
        IAdMobAdvertisingPlacement
    {
        [SerializeField] private AdMobAdvertisingRetrySettings retry = new();

        public AdMobAdvertisingPlacementOptions CreateOptions() =>
            AdMobAdvertisingPlacementOptions.Create(retry, PlacementKey);
    }
}
