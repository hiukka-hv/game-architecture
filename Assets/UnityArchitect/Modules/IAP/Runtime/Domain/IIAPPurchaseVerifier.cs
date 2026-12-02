using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Checks an order's proof of purchase, usually against a server.
    /// </summary>
    public interface IIAPPurchaseVerifier
    {
        /// <summary>Returns whether the order is genuine.</summary>
        Task<IAPPurchaseVerificationResult> VerifyAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default);
    }
}
