using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Grants the purchased content. It must be idempotent: the same order can arrive again.
    /// </summary>
    public interface IIAPPurchaseProcessor
    {
        /// <summary>Fulfills, defers or rejects the order.</summary>
        Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default);
    }
}
