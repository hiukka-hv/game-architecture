using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AdvertisingFormat(
        "rewarded",
        "Rewarded",
        AdvertisingBehavior.Rewarded)]
    public abstract class RewardedAdAsset : AdvertisingPlacementAsset
    {
        public sealed override string FormatKey => "rewarded";
        public sealed override AdvertisingBehavior Behavior =>
            AdvertisingBehavior.Rewarded;
    }
}
