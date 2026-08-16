using System;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public interface IMaxAdvertisingEventSource
    {
        event Action<MaxAdEvent> AdLoaded;
        event Action<MaxAdErrorEvent> AdLoadFailed;
        event Action<MaxAdEvent> AdDisplayed;
        event Action<MaxAdErrorEvent> AdDisplayFailed;
        event Action<MaxAdEvent> AdHidden;
        event Action<MaxAdEvent> AdClicked;
        event Action<MaxAdRevenueEvent> AdRevenuePaid;
        event Action<MaxAdRewardEvent> AdReceivedReward;
        event Action<MaxAdEvent> AdExpanded;
        event Action<MaxAdEvent> AdCollapsed;
    }

    public class MaxAdEvent
    {
        public string PlacementId { get; }
        public string FormatKey { get; }
        public string AdUnitId { get; }
        public string NetworkName { get; }
        public string NetworkPlacement { get; }
        public string CreativeIdentifier { get; }
        public string SdkPlacement { get; }
        public string DspName { get; }
        public long LatencyMilliseconds { get; }

        internal MaxAdEvent(
            string placementId,
            string formatKey,
            string adUnitId,
            string networkName,
            string networkPlacement,
            string creativeIdentifier,
            string sdkPlacement,
            string dspName,
            long latencyMilliseconds)
        {
            PlacementId = placementId ?? string.Empty;
            FormatKey = formatKey ?? string.Empty;
            AdUnitId = adUnitId ?? string.Empty;
            NetworkName = networkName ?? string.Empty;
            NetworkPlacement = networkPlacement ?? string.Empty;
            CreativeIdentifier = creativeIdentifier ?? string.Empty;
            SdkPlacement = sdkPlacement ?? string.Empty;
            DspName = dspName ?? string.Empty;
            LatencyMilliseconds = latencyMilliseconds;
        }
    }

    public sealed class MaxAdErrorEvent : MaxAdEvent
    {
        public string ErrorCode { get; }
        public string Message { get; }
        public int MediatedNetworkErrorCode { get; }
        public string MediatedNetworkErrorMessage { get; }

        internal MaxAdErrorEvent(
            MaxAdEvent source,
            string errorCode,
            string message,
            int mediatedNetworkErrorCode,
            string mediatedNetworkErrorMessage)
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
            ErrorCode = errorCode ?? string.Empty;
            Message = message ?? string.Empty;
            MediatedNetworkErrorCode = mediatedNetworkErrorCode;
            MediatedNetworkErrorMessage =
                mediatedNetworkErrorMessage ?? string.Empty;
        }
    }

    public sealed class MaxAdRevenueEvent : MaxAdEvent
    {
        public double Revenue { get; }
        public string RevenuePrecision { get; }

        internal MaxAdRevenueEvent(
            MaxAdEvent source,
            double revenue,
            string revenuePrecision)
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
            Revenue = revenue;
            RevenuePrecision = revenuePrecision ?? string.Empty;
        }
    }

    public sealed class MaxAdRewardEvent : MaxAdEvent
    {
        public string RewardLabel { get; }
        public int RewardAmount { get; }

        internal MaxAdRewardEvent(
            MaxAdEvent source,
            string rewardLabel,
            int rewardAmount)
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
