

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// What the processor decided for an order.
    /// </summary>
    public enum IAPPurchaseProcessingDecision
    {
        /// <summary>Content was granted; the order can be confirmed.</summary>
        Fulfilled = 0,
        /// <summary>Try again later; the order stays pending.</summary>
        Deferred = 1,
        /// <summary>The order is invalid; no content is granted.</summary>
        Rejected = 2
    }
}
