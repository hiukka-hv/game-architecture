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

    public enum AdvertisingBehavior
    {
        Display = 0,
        Fullscreen = 1,
        Rewarded = 2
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

    public enum AdvertisingRevenuePrecision
    {
        Unknown = 0,
        Estimated = 1,
        PublisherDefined = 2,
        Exact = 3
    }

    public enum AdvertisingFailureStage
    {
        Initialization = 0,
        Load = 1,
        Show = 2,
        Refresh = 3,
        Visibility = 4
    }

    public enum AdvertisingUnavailableReason
    {
        None = 0,
        Removed = 1,
        NotInitialized = 2,
        ConsentBlocked = 3,
        ProviderUnavailable = 4,
        NotLoaded = 5,
        Cooldown = 6,
        SessionLimit = 7,
        AlreadyShowing = 8,
        AccessPolicyBlocked = 9
    }
}
