

namespace UnityArchitect.Systems.Advertising
{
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
