using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.IAP
{
    public sealed class IAPServiceSnapshot
    {
        private readonly IReadOnlyList<IAPProductSnapshot> _products;

        public IAPServiceState State { get; }
        public IReadOnlyList<IAPProductSnapshot> Products => _products;
        public int PendingOrderCount { get; }
        public string LastError { get; }
        public bool CanPurchase { get; }

        public IAPServiceSnapshot(
            IAPServiceState state,
            IReadOnlyList<IAPProductSnapshot> products,
            bool canPurchase,
            int pendingOrderCount,
            string lastError)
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
