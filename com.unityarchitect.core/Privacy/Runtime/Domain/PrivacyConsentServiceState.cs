
namespace UnityArchitect.Systems.Privacy
{
    /// <summary>Lifecycle state of the consent service.</summary>
    public enum PrivacyConsentServiceState
    {
        /// <summary>Nothing has been requested yet; consent is never granted.</summary>
        Uninitialized = 0,

        /// <summary>The provider is starting; consent is never granted.</summary>
        Initializing = 1,

        /// <summary>The provider reported consent; <c>CanCollect</c> reflects the recorded decisions.</summary>
        Ready = 2,

        /// <summary>The provider is running with a problem; collection stays disabled.</summary>
        Degraded = 3,

        /// <summary>The provider failed; collection stays disabled until a refresh succeeds.</summary>
        Failed = 4,

        /// <summary>The service was disposed.</summary>
        Disposed = 5
    }
}
