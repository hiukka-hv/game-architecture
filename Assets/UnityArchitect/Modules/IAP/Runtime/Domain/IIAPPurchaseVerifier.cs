using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    public interface IIAPPurchaseVerifier
    {
        Task<IAPPurchaseVerificationResult> VerifyAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default);
    }
}
