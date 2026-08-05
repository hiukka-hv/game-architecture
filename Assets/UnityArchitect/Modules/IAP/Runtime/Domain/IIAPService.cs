using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    public interface IIAPService
    {
        IAPServiceSnapshot Current { get; }

        event Action<IAPServiceSnapshot> Changed;
        event Action<IAPPurchaseResult> PurchaseCompleted;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        Task<IAPPurchaseResult> PurchaseAsync(
            string productId,
            CancellationToken cancellationToken = default);

        Task<IAPRestoreResult> RestoreAsync(
            CancellationToken cancellationToken = default);

        Task RetryPendingAsync(
            CancellationToken cancellationToken = default);
    }
}
