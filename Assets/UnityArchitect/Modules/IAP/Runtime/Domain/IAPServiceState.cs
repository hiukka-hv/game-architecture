

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Lifecycle state of the IAP service.
    /// </summary>
    public enum IAPServiceState
    {
        /// <summary>Nothing has been requested yet.</summary>
        Uninitialized = 0,
        /// <summary>The store is connecting.</summary>
        Initializing = 1,
        /// <summary>Purchases are possible.</summary>
        Ready = 2,
        /// <summary>The service works but the store reported a problem.</summary>
        Degraded = 3,
        /// <summary>Initialization failed.</summary>
        Failed = 4,
        /// <summary>The service was disposed.</summary>
        Disposed = 5
    }
}
