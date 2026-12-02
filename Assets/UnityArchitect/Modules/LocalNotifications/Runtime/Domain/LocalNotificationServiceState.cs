namespace UnityArchitect.Systems.LocalNotifications
{
    /// <summary>Lifecycle state of the local notification service.</summary>
    public enum LocalNotificationServiceState
    {
        /// <summary>Nothing has been requested yet.</summary>
        Uninitialized = 0,

        /// <summary>The provider and registry are loading.</summary>
        Initializing = 1,

        /// <summary>The service is fully usable.</summary>
        Ready = 2,

        /// <summary>The service works but a non-fatal problem was recorded.</summary>
        Degraded = 3,

        /// <summary>Initialization failed.</summary>
        Failed = 4,

        /// <summary>The service was disposed.</summary>
        Disposed = 5
    }
}
