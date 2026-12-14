namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Lifecycle state of the analytics service.
    /// </summary>
    public enum AnalyticsServiceState
    {
        /// <summary>Nothing has been requested yet.</summary>
        Uninitialized = 0,
        /// <summary>The provider is starting.</summary>
        Initializing = 1,
        /// <summary>The service is fully operational.</summary>
        Ready = 2,
        /// <summary>The service works but a non-fatal problem was recorded.</summary>
        Degraded = 3,
        /// <summary>Initialization failed.</summary>
        Failed = 4,
        /// <summary>The service was disposed.</summary>
        Disposed = 5
    }
}
