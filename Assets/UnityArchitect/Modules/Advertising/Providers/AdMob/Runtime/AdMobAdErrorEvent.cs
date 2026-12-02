
namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public sealed class AdMobAdErrorEvent : AdMobAdEvent
    {
        public int ErrorCode { get; }
        public string ErrorDomain { get; }
        public string Message { get; }

        internal AdMobAdErrorEvent(AdMobAdEvent source, int errorCode, string errorDomain, string message)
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
}
