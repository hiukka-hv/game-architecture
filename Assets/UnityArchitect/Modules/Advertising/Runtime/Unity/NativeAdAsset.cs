using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingFormat(
        "native",
        "Native",
        AdvertisingBehavior.Display)]
    public abstract class NativeAdAsset : AdvertisingPlacementAsset
    {
        public sealed override string FormatKey => "native";
        public sealed override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Display;
    }
}
