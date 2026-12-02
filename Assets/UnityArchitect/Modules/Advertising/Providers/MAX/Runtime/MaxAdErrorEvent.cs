
namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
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
}
