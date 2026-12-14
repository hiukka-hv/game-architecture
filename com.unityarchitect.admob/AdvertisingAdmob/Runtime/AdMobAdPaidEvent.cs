
namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public sealed class AdMobAdPaidEvent : AdMobAdEvent
    {
        public long ValueMicros { get; }
        public string CurrencyCode { get; }
        public string Precision { get; }

        internal AdMobAdPaidEvent(AdMobAdEvent source, long valueMicros, string currencyCode, string precision)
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
}
