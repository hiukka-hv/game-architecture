using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingFormat(
        "app_open",
        "App Open",
        AdvertisingBehavior.Fullscreen)]
    public abstract class AppOpenAdAsset : AdvertisingPlacementAsset
    {
        public sealed override string FormatKey => "app_open";
        public sealed override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Fullscreen;
    }
}
