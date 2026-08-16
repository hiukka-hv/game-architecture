using System;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public interface IAdMobAdvertisingEventSource
    {
        event Action<AdMobAdEvent> AdLoaded;
        event Action<AdMobAdErrorEvent> AdLoadFailed;
        event Action<AdMobAdPaidEvent> AdPaid;
        event Action<AdMobAdEvent> AdImpressionRecorded;
        event Action<AdMobAdEvent> AdClicked;
        event Action<AdMobAdEvent> AdFullScreenContentOpened;
        event Action<AdMobAdEvent> AdFullScreenContentClosed;
        event Action<AdMobAdErrorEvent> AdFullScreenContentFailed;
        event Action<AdMobRewardEvent> UserEarnedReward;
    }

    public class AdMobAdEvent
    {
        public string PlacementId { get; }
        public string FormatKey { get; }
        public string AdUnitId { get; }
        public string ResponseId { get; }
        public string MediationAdapterClassName { get; }

        internal AdMobAdEvent(
            string placementId,
            string formatKey,
            string adUnitId,
            string responseId,
            string mediationAdapterClassName)
        {
            PlacementId = placementId ?? string.Empty;
            FormatKey = formatKey ?? string.Empty;
            AdUnitId = adUnitId ?? string.Empty;
            ResponseId = responseId ?? string.Empty;
            MediationAdapterClassName = mediationAdapterClassName ??
                                        string.Empty;
        }
    }

    public sealed class AdMobAdErrorEvent : AdMobAdEvent
    {
        public int ErrorCode { get; }
        public string ErrorDomain { get; }
        public string Message { get; }

        internal AdMobAdErrorEvent(
            AdMobAdEvent source,
            int errorCode,
            string errorDomain,
            string message)
            : base(
                source.PlacementId,
                source.FormatKey,
                source.AdUnitId,
                source.ResponseId,
                source.MediationAdapterClassName)
        {
            ErrorCode = errorCode;
            ErrorDomain = errorDomain ?? string.Empty;
            Message = message ?? string.Empty;
        }
    }

    public sealed class AdMobAdPaidEvent : AdMobAdEvent
    {
        public long ValueMicros { get; }
        public string CurrencyCode { get; }
        public string Precision { get; }

        internal AdMobAdPaidEvent(
            AdMobAdEvent source,
            long valueMicros,
            string currencyCode,
            string precision)
            : base(
                source.PlacementId,
                source.FormatKey,
                source.AdUnitId,
                source.ResponseId,
                source.MediationAdapterClassName)
        {
            ValueMicros = valueMicros;
            CurrencyCode = currencyCode ?? string.Empty;
            Precision = precision ?? string.Empty;
        }
    }

    public sealed class AdMobRewardEvent : AdMobAdEvent
    {
        public string RewardType { get; }
        public double RewardAmount { get; }

        internal AdMobRewardEvent(
            AdMobAdEvent source,
            string rewardType,
            double rewardAmount)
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
