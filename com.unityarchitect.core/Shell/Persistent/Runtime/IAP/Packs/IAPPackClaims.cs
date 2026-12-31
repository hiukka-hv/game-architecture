using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// The non-consumable products the store says the player owns but this save has not paid yet, such as after a
    /// reinstall or on a new device (Android and iOS alike). Each waits for the player to claim it; the claim pays the
    /// pack with the order's grant id. Kept in memory: the store reports owned products again on every start.
    /// Thread-safe; <see cref="Changed"/> is raised on the main thread.
    /// </summary>
    public sealed class IAPPackClaims
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, string> _orders = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly IMainThreadDispatcher _dispatcher;

        /// <param name="dispatcher">Raises <see cref="Changed"/> on the main thread; null raises it on the caller.</param>
        public IAPPackClaims(IMainThreadDispatcher dispatcher = null)
        {
            _dispatcher = dispatcher;
        }

        /// <summary>A product became claimable or was claimed; the argument is its product id.</summary>
        public event Action<string> Changed;

        public bool HasAny
        {
            get
            {
                lock (_sync)
                {
                    return _orders.Count > 0;
                }
            }
        }

        public bool IsClaimable(string productId)
        {
            lock (_sync)
            {
                return productId != null && _orders.ContainsKey(productId);
            }
        }

        /// <summary>The store order a claim of <paramref name="productId"/> pays; false when none waits.</summary>
        public bool TryGetOrder(string productId, out string orderId)
        {
            lock (_sync)
            {
                orderId = null;
                return productId != null && _orders.TryGetValue(productId, out orderId);
            }
        }

        /// <summary>The waiting claim of either product of <paramref name="pack"/>, its full or its sale product.</summary>
        public bool TryGetClaim(IAPPack pack, out string productId, out string orderId)
        {
            productId = null;
            orderId = null;
            if (pack == null)
            {
                return false;
            }

            foreach (string candidate in new[] { pack.ProductId, pack.SaleProductId })
            {
                if (candidate != null && TryGetOrder(candidate, out orderId))
                {
                    productId = candidate;
                    return true;
                }
            }

            return false;
        }

        internal void Add(string productId, string orderId)
        {
            lock (_sync)
            {
                if (_orders.TryGetValue(productId, out string known) && known == orderId)
                {
                    return;
                }

                _orders[productId] = orderId;
            }

            Raise(productId);
        }

        internal void Remove(string productId)
        {
            lock (_sync)
            {
                if (!_orders.Remove(productId))
                {
                    return;
                }
            }

            Raise(productId);
        }

        private void Raise(string productId)
        {
            bool posted = _dispatcher != null && !_dispatcher.IsMainThread &&
                _dispatcher.TryPost(() => Changed?.Invoke(productId));
            if (!posted)
            {
                Changed?.Invoke(productId);
            }
        }
    }
}
