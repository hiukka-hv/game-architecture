using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// A store order with the products it contains and its proof of purchase.
    /// </summary>
    public sealed class IAPPurchaseOrder
    {
        private readonly IReadOnlyList<string> _productIds;

        public string OrderId { get; }
        public string TransactionId { get; }
        public IReadOnlyList<string> ProductIds => _productIds;
        public string Platform { get; }
        public string Receipt { get; }
        public string AppleJwsRepresentation { get; }
        public bool IsRestored { get; }
        public bool RequiresConfirmation { get; }

        public IAPPurchaseOrder(
            string orderId,
            string transactionId,
            IReadOnlyList<string> productIds,
            string platform,
            string receipt,
            string appleJwsRepresentation,
            bool isRestored,
            bool requiresConfirmation)
        {
            OrderId = RequireOrderId(orderId);
            TransactionId = transactionId ?? string.Empty;
            _productIds = CopyProductIds(productIds);
            Platform = platform ?? string.Empty;
            Receipt = receipt ?? string.Empty;
            AppleJwsRepresentation =
                appleJwsRepresentation ?? string.Empty;
            IsRestored = isRestored;
            RequiresConfirmation = requiresConfirmation;
        }

        private static string RequireOrderId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("IAP order id cannot be empty.", nameof(value));
            }

            return value.Trim();
        }

        private static IReadOnlyList<string> CopyProductIds(IReadOnlyList<string> productIds)
        {
            if (productIds == null || productIds.Count == 0)
            {
                throw new ArgumentException("IAP order must contain at least one product.", nameof(productIds));
            }

            string[] copy = new string[productIds.Count];
            HashSet<string> unique =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < productIds.Count; index++)
            {
                string productId = IAPProductId.Require(productIds[index], nameof(productIds));

                if (!unique.Add(productId))
                {
                    throw new ArgumentException(
                        $"IAP order contains duplicate product id '{productId}'.",
                        nameof(productIds));
                }

                copy[index] = productId;
            }

            return Array.AsReadOnly(copy);
        }
    }
}
