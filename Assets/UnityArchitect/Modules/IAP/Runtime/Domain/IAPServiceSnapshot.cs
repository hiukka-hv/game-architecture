using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.IAP
{
    public sealed class IAPServiceSnapshot
    {
        private readonly IReadOnlyList<IAPProductSnapshot> _products;
        private readonly IReadOnlyList<string> _activePurchaseProductIds;

        public IAPServiceState State { get; }
        public IReadOnlyList<IAPProductSnapshot> Products => _products;
        public IReadOnlyList<string> ActivePurchaseProductIds => _activePurchaseProductIds;
        public int PendingOrderCount { get; }
        public string LastError { get; }
        public bool CanPurchase { get; }

        public IAPServiceSnapshot(
            IAPServiceState state,
            IReadOnlyList<IAPProductSnapshot> products,
            bool canPurchase,
            int pendingOrderCount,
            string lastError)
            : this(state, products, canPurchase, pendingOrderCount, lastError, null)
        {
        }

        public IAPServiceSnapshot(
            IAPServiceState state, IReadOnlyList<IAPProductSnapshot> products, bool canPurchase,
            int pendingOrderCount, string lastError, IEnumerable<string> activePurchaseProductIds)
        {
            if (!Enum.IsDefined(typeof(IAPServiceState), state))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(state),
                    state,
                    "Unsupported IAP service state.");
            }

            if (pendingOrderCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pendingOrderCount),
                    "Pending IAP order count cannot be negative.");
            }

            State = state;
            _products = CopyProducts(products);
            _activePurchaseProductIds = CopyActivePurchaseProductIds(activePurchaseProductIds);
            CanPurchase = canPurchase;
            PendingOrderCount = pendingOrderCount;
            LastError = lastError ?? string.Empty;
        }

        public IAPServiceSnapshot(
            IAPServiceState state,
            IReadOnlyList<IAPProductSnapshot> products,
            int pendingOrderCount,
            string lastError)
            : this(
                state,
                products,
                state == IAPServiceState.Ready,
                pendingOrderCount,
                lastError)
        {
        }

        public bool HasActivePurchase(string productId)
        {
            string normalized = IAPProductId.Require(productId);
            for (int index = 0; index < _activePurchaseProductIds.Count; index++)
            {
                if (string.Equals(_activePurchaseProductIds[index], normalized, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryGetProduct(
            string productId,
            out IAPProductSnapshot product)
        {
            string normalized = IAPProductId.Require(productId);

            for (int index = 0; index < _products.Count; index++)
            {
                IAPProductSnapshot candidate = _products[index];

                if (string.Equals(
                        candidate.Id,
                        normalized,
                        StringComparison.Ordinal))
                {
                    product = candidate;
                    return true;
                }
            }

            product = null;
            return false;
        }

        private static IReadOnlyList<string> CopyActivePurchaseProductIds(IEnumerable<string> productIds)
        {
            if (productIds == null)
            {
                return Array.Empty<string>();
            }

            var uniqueIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string productId in productIds)
            {
                uniqueIds.Add(IAPProductId.Require(productId));
            }

            if (uniqueIds.Count == 0)
            {
                return Array.Empty<string>();
            }

            var copy = new string[uniqueIds.Count];
            uniqueIds.CopyTo(copy);
            Array.Sort(copy, StringComparer.Ordinal);
            return Array.AsReadOnly(copy);
        }

        private static IReadOnlyList<IAPProductSnapshot> CopyProducts(
            IReadOnlyList<IAPProductSnapshot> products)
        {
            if (products == null || products.Count == 0)
            {
                return Array.Empty<IAPProductSnapshot>();
            }

            IAPProductSnapshot[] copy =
                new IAPProductSnapshot[products.Count];

            for (int index = 0; index < products.Count; index++)
            {
                copy[index] = products[index]
                    ?? throw new ArgumentException(
                        $"IAP product at index {index} is null.",
                        nameof(products));
            }

            return Array.AsReadOnly(copy);
        }
    }
}
