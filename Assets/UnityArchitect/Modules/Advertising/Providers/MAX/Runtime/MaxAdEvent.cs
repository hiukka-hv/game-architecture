
namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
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
}
