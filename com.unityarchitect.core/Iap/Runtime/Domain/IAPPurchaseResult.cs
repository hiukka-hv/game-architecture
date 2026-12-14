using System;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Final or interim result of a purchase request.
    /// </summary>
    public sealed class IAPPurchaseResult
    {
        public IAPPurchaseStatus Status { get; }
        public string ProductId { get; }
        public string OrderId { get; }
        public string TransactionId { get; }
        public string Message { get; }
        public bool IsRestored { get; }

        public bool Succeeded =>
            Status == IAPPurchaseStatus.Succeeded;

        public IAPPurchaseResult(
            IAPPurchaseStatus status,
            string productId,
            string orderId = null,
            string transactionId = null,
            string message = null,
            bool isRestored = false)
        {
            if (!Enum.IsDefined(typeof(IAPPurchaseStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported IAP purchase status.");
            }

            Status = status;
            ProductId = IAPProductId.Require(productId, nameof(productId));
            OrderId = orderId ?? string.Empty;
            TransactionId = transactionId ?? string.Empty;
            Message = message ?? string.Empty;
            IsRestored = isRestored;
        }
    }
}
