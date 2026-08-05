using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    public interface IIAPPurchaseProcessor
    {
        Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default);
    }
}
