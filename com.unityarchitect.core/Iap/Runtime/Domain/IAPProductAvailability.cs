

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Whether the store can sell a product.
    /// </summary>
    public enum IAPProductAvailability
    {
        /// <summary>The store has not reported yet.</summary>
        Unknown = 0,
        /// <summary>The product can be purchased.</summary>
        Available = 1,
        /// <summary>The store does not offer the product.</summary>
        Unavailable = 2
    }
}
