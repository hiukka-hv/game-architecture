namespace UnityArchitect.Systems.Advertising
{
    // Compatibility values for existing provider adapters. New formats are
    // identified by AdvertisingFormatDescriptor.Key instead of this enum.
    public enum AdvertisingFormat
    {
        Banner = 0,
        MediumRectangle = 1,
        Interstitial = 2,
        Rewarded = 3,
        AppOpen = 4,
        Custom = 1000
    }
}
