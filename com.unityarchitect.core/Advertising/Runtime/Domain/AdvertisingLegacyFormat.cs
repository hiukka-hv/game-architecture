
namespace UnityArchitect.Systems.Advertising
{
    internal static class AdvertisingLegacyFormat
    {
        public static AdvertisingFormat Resolve(string formatKey)
        {
            switch (formatKey)
            {
                case "banner":
                    return AdvertisingFormat.Banner;
                case "mrec":
                    return AdvertisingFormat.MediumRectangle;
                case "interstitial":
                    return AdvertisingFormat.Interstitial;
                case "rewarded":
                    return AdvertisingFormat.Rewarded;
                case "app_open":
                    return AdvertisingFormat.AppOpen;
                default:
                    return AdvertisingFormat.Custom;
            }
        }

        public static string Key(AdvertisingFormat format)
        {
            switch (format)
            {
                case AdvertisingFormat.Banner:
                    return "banner";
                case AdvertisingFormat.MediumRectangle:
                    return "mrec";
                case AdvertisingFormat.Interstitial:
                    return "interstitial";
                case AdvertisingFormat.Rewarded:
                    return "rewarded";
                case AdvertisingFormat.AppOpen:
                    return "app_open";
                default:
                    return "custom";
            }
        }

        public static AdvertisingBehavior Behavior(AdvertisingFormat format)
        {
            switch (format)
            {
                case AdvertisingFormat.Banner:
                case AdvertisingFormat.MediumRectangle:
                    return AdvertisingBehavior.Display;
                case AdvertisingFormat.Rewarded:
                    return AdvertisingBehavior.Rewarded;
                default:
                    return AdvertisingBehavior.Fullscreen;
            }
        }
    }
}
