using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Sells products through a store and fulfills each order exactly once.
    /// Orders that cannot be fulfilled yet stay pending and are retried by <see cref="RetryPendingAsync"/>.
    /// </summary>
    public interface IIAPService
    {
        /// <summary>Gets the latest service snapshot.</summary>
        IAPServiceSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<IAPServiceSnapshot> Changed;
        /// <summary>Raised for every finished purchase, including restored and failed ones.</summary>
        event Action<IAPPurchaseResult> PurchaseCompleted;

        /// <summary>Connects to the store and loads product details.</summary>
        Task InitializeAsync(CancellationToken cancellationToken = default);

        /// <summary>Starts a purchase and waits for its result; one purchase per product at a time.</summary>
        Task<IAPPurchaseResult> PurchaseAsync(string productId, CancellationToken cancellationToken = default);

        /// <summary>Asks the store to replay previous purchases.</summary>
        Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default);

        /// <summary>Processes orders that are still pending after an earlier failure.</summary>
        Task RetryPendingAsync(CancellationToken cancellationToken = default);
    }
}
