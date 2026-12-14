
namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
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
}
