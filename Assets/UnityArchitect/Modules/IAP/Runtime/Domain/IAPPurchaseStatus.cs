

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Outcome of a purchase request.
    /// </summary>
    public enum IAPPurchaseStatus
    {
        /// <summary>The order was fulfilled and confirmed.</summary>
        Succeeded = 0,
        /// <summary>The order is still pending and will be retried.</summary>
        Deferred = 1,
        /// <summary>The user or the app cancelled the purchase.</summary>
        Cancelled = 2,
        /// <summary>The purchase failed or was rejected.</summary>
        Failed = 3,
        /// <summary>The store or product is not available.</summary>
        Unavailable = 4
    }
}
