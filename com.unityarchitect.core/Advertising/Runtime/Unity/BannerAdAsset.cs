using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingFormat(
        "banner",
        "Banner",
        AdvertisingBehavior.Display)]
    public abstract class BannerAdAsset : AdvertisingPlacementAsset
    {
        public sealed override string FormatKey => "banner";
        public sealed override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Display;
    }
}
