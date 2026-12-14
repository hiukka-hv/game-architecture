using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    [AdvertisingProviderAd(typeof(AdMobAdvertisingProviderFactoryAsset))]
    public sealed class AdMobRewardedAdAsset :
        RewardedAdAsset,
        IAdMobAdvertisingPlacement
    {
        [SerializeField] private AdMobAdvertisingRetrySettings retry = new();

        public AdMobAdvertisingPlacementOptions CreateOptions() =>
            AdMobAdvertisingPlacementOptions.Create(retry, PlacementKey);
    }
}
