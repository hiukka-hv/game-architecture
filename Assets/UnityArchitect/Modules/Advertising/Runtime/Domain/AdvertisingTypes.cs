namespace UnityArchitect.Systems.Advertising
{
    public enum AdvertisingFormat
    {
        Banner = 0,
        MediumRectangle = 1,
        Interstitial = 2,
        Rewarded = 3,
        AppOpen = 4
    }

    public enum AdvertisingAvailability
    {
        Unknown = 0,
        Loading = 1,
        Ready = 2,
        Showing = 3,
        Unavailable = 4
    }

    public enum AdvertisingServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }

    public enum AdvertisingConsentStatus
    {
        Unknown = 0,
        NotRequired = 1,
        Required = 2,
        Obtained = 3,
        Denied = 4,
        Unavailable = 5
    }

    public enum AdvertisingShowStatus
    {
        Completed = 0,
        RewardEarned = 1,
        Skipped = 2,
        NotReady = 3,
        Failed = 4
    }

    public enum AdvertisingOperationStatus
    {
        Completed = 0,
        Skipped = 1,
        NotReady = 2,
        Failed = 3
    }
}
