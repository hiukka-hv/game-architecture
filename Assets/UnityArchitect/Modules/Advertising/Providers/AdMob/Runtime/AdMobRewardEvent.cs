
namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public sealed class AdMobRewardEvent : AdMobAdEvent
    {
        public string RewardType { get; }
        public double RewardAmount { get; }

        internal AdMobRewardEvent(AdMobAdEvent source, string rewardType, double rewardAmount)
            : base(
                source.PlacementId,
                source.FormatKey,
                source.AdUnitId,
                source.ResponseId,
                source.MediationAdapterClassName)
        {
            RewardType = rewardType ?? string.Empty;
            RewardAmount = rewardAmount;
        }
    }
}
