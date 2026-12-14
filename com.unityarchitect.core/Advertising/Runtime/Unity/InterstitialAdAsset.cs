using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingFormat(
        "interstitial",
        "Interstitial",
        AdvertisingBehavior.Fullscreen)]
    public abstract class InterstitialAdAsset : AdvertisingPlacementAsset
    {
        public sealed override string FormatKey => "interstitial";
        public sealed override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Fullscreen;
    }
}
