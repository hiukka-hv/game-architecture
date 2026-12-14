using System;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// A purchase failure or cancellation reported by the store.
    /// </summary>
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

            ProductId = IAPProductId.Require(productId, nameof(productId));
            Status = status;
            Message = message ?? string.Empty;
            OrderToken = orderToken?.Trim() ?? string.Empty;
            IsHistorical = isHistorical;
            IsSingleProductOrder = isSingleProductOrder;
        }
    }
}
