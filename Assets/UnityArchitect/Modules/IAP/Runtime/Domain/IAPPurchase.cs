using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.IAP
{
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
                throw new ArgumentException(
                    "IAP order id cannot be empty.",
                    nameof(value));
            }

            return value.Trim();
        }

        private static IReadOnlyList<string> CopyProductIds(
            IReadOnlyList<string> productIds)
        {
            if (productIds == null || productIds.Count == 0)
            {
                throw new ArgumentException(
                    "IAP order must contain at least one product.",
                    nameof(productIds));
            }

            string[] copy = new string[productIds.Count];
            HashSet<string> unique =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < productIds.Count; index++)
            {
                string productId = IAPProductId.Require(
                    productIds[index],
                    nameof(productIds));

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

    public sealed class IAPPurchaseProcessingResult
    {
        public IAPPurchaseProcessingDecision Decision { get; }
        public string Message { get; }

        public IAPPurchaseProcessingResult(
            IAPPurchaseProcessingDecision decision,
            string message = null)
        {
            if (!Enum.IsDefined(
                    typeof(IAPPurchaseProcessingDecision),
                    decision))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(decision),
                    decision,
                    "Unsupported IAP processing decision.");
            }

            Decision = decision;
            Message = message ?? string.Empty;
        }

        public static IAPPurchaseProcessingResult Fulfilled(
            string message = null)
        {
            return new IAPPurchaseProcessingResult(
                IAPPurchaseProcessingDecision.Fulfilled,
                message);
        }

        public static IAPPurchaseProcessingResult Deferred(
            string message = null)
        {
            return new IAPPurchaseProcessingResult(
                IAPPurchaseProcessingDecision.Deferred,
                message);
        }

        public static IAPPurchaseProcessingResult Rejected(
            string message = null)
        {
            return new IAPPurchaseProcessingResult(
                IAPPurchaseProcessingDecision.Rejected,
                message);
        }
    }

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
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    status,
                    "Unsupported IAP purchase status.");
            }

            Status = status;
            ProductId = IAPProductId.Require(
                productId,
                nameof(productId));
            OrderId = orderId ?? string.Empty;
            TransactionId = transactionId ?? string.Empty;
            Message = message ?? string.Empty;
            IsRestored = isRestored;
        }
    }

    public sealed class IAPRestoreResult
    {
        public bool RequestSucceeded { get; }
        public string Message { get; }

        public IAPRestoreResult(
            bool requestSucceeded,
            string message = null)
        {
            RequestSucceeded = requestSucceeded;
            Message = message ?? string.Empty;
        }
    }
}
