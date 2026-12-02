
namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public sealed class MaxAdRevenueEvent : MaxAdEvent
    {
        public double Revenue { get; }
        public string RevenuePrecision { get; }

        internal MaxAdRevenueEvent(MaxAdEvent source, double revenue, string revenuePrecision)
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
}
