using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Adapter over one store SDK. The service borrows it; the container that created it disposes it.
    /// </summary>
    public interface IIAPStore : IDisposable
    {
        /// <summary>Gets product details as last reported by the store.</summary>
        IReadOnlyList<IAPProductSnapshot> Products { get; }
        /// <summary>Gets whether the store accepts purchases right now.</summary>
        bool CanPurchase { get; }
        /// <summary>Gets whether the store reported a recoverable problem.</summary>
        bool IsDegraded { get; }
        /// <summary>Gets the latest store problem, or an empty string.</summary>
        string LastError { get; }

        /// <summary>Raised when product details change.</summary>
        event Action<IReadOnlyList<IAPProductSnapshot>> ProductsChanged;
        /// <summary>Raised for every new or replayed order.</summary>
        event Action<IAPStoreOrder> OrderDiscovered;
        /// <summary>Raised when the store reports a failed or cancelled purchase.</summary>
        event Action<IAPStorePurchaseFailure> PurchaseFailed;
        /// <summary>Raised when the store connection is lost.</summary>
        event Action<string> Disconnected;

        /// <summary>Connects and fetches the given products.</summary>
        Task InitializeAsync(
            IReadOnlyList<IAPProductDefinition> products,
            CancellationToken cancellationToken = default);

        /// <summary>Starts the store purchase flow for the product.</summary>
        Task PurchaseAsync(string productId, CancellationToken cancellationToken = default);

        /// <summary>Replays previous purchases.</summary>
        Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default);

        /// <summary>Tells the store the order was fulfilled so it is not offered again.</summary>
        Task ConfirmAsync(string orderToken, CancellationToken cancellationToken = default);
    }
}
