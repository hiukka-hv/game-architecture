
namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// What the verifier decided for an order.
    /// </summary>
    public enum IAPPurchaseVerificationDecision
    {
        /// <summary>Verification could not finish; try again later.</summary>
        Deferred = 0,
        /// <summary>The proof of purchase is genuine.</summary>
        Verified = 1,
        /// <summary>The proof of purchase is not genuine.</summary>
        Rejected = 2
    }
}
