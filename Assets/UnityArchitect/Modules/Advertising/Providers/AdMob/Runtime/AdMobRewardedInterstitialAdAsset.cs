using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    [AdvertisingFormat(
        "rewarded_interstitial",
        "Rewarded Interstitial",
        AdvertisingBehavior.Rewarded)]
    [AdvertisingProviderAd(typeof(AdMobAdvertisingProviderFactoryAsset))]
    public sealed class AdMobRewardedInterstitialAdAsset :
        AdvertisingPlacementAsset,
        IAdMobAdvertisingPlacement
    {
        [SerializeField] private AdMobAdvertisingRetrySettings retry = new();

        public override string FormatKey => "rewarded_interstitial";
        public override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Rewarded;

        public AdMobAdvertisingPlacementOptions CreateOptions() =>
            AdMobAdvertisingPlacementOptions.Create(retry, PlacementKey);
    }
}
