
namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public sealed class MaxAdRewardEvent : MaxAdEvent
    {
        public string RewardLabel { get; }
        public int RewardAmount { get; }

        internal MaxAdRewardEvent(MaxAdEvent source, string rewardLabel, int rewardAmount)
            : base(
                source.PlacementId,
                source.FormatKey,
                source.AdUnitId,
                source.NetworkName,
                source.NetworkPlacement,
                source.CreativeIdentifier,
                source.SdkPlacement,
                source.DspName,
                source.LatencyMilliseconds)
        {
            RewardLabel = rewardLabel ?? string.Empty;
            RewardAmount = rewardAmount;
        }
    }
}
