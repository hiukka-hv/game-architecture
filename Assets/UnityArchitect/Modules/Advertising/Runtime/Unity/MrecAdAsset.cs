using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingFormat(
        "mrec",
        "MREC",
        AdvertisingBehavior.Display)]
    public abstract class MrecAdAsset : AdvertisingPlacementAsset
    {
        public sealed override string FormatKey => "mrec";
        public sealed override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Display;
    }
}
