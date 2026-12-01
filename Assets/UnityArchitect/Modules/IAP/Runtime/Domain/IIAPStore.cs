using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    public interface IIAPStore : IDisposable
    {
        IReadOnlyList<IAPProductSnapshot> Products { get; }
        bool CanPurchase { get; }
        bool IsDegraded { get; }
        string LastError { get; }

        event Action<IReadOnlyList<IAPProductSnapshot>> ProductsChanged;
        event Action<IAPStoreOrder> OrderDiscovered;
        event Action<IAPStorePurchaseFailure> PurchaseFailed;
        event Action<string> Disconnected;

        Task InitializeAsync(
            IReadOnlyList<IAPProductDefinition> products,
            CancellationToken cancellationToken = default);

        Task PurchaseAsync(
            string productId,
            CancellationToken cancellationToken = default);

        Task<IAPRestoreResult> RestoreAsync(
            CancellationToken cancellationToken = default);

        Task ConfirmAsync(
            string orderToken,
            CancellationToken cancellationToken = default);
    }

    public sealed class IAPStoreOrder
    {
        public string Token { get; }
        public IAPPurchaseOrder Order { get; }

        public IAPStoreOrder(
            string token,
            IAPPurchaseOrder order)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new ArgumentException(
                    "IAP store order token cannot be empty.",
                    nameof(token));
            }

            Token = token.Trim();
            Order = order
                ?? throw new ArgumentNullException(nameof(order));
        }
    }

    public sealed class IAPStorePurchaseFailure
    {
        public string ProductId { get; }
        public IAPPurchaseStatus Status { get; }
        public string Message { get; }
        public string OrderToken { get; }
        public bool IsHistorical { get; }
        public bool IsSingleProductOrder { get; }

        public IAPStorePurchaseFailure(string productId, IAPPurchaseStatus status, string message = null)
            : this(productId, status, message, null, false, true)
        {
        }

        public IAPStorePurchaseFailure(
            string productId, IAPPurchaseStatus status, string message, string orderToken, bool isHistorical, bool isSingleProductOrder)
        {
            if (!Enum.IsDefined(typeof(IAPPurchaseStatus), status) ||
                status == IAPPurchaseStatus.Succeeded)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    status,
                    "A store failure requires a non-success purchase status.");
            }

            ProductId = IAPProductId.Require(
                productId,
                nameof(productId));
            Status = status;
            Message = message ?? string.Empty;
            OrderToken = orderToken?.Trim() ?? string.Empty;
            IsHistorical = isHistorical;
            IsSingleProductOrder = isSingleProductOrder;
        }
    }
}
