using System;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Raised once for every new purchase whose pack was just paid, as soon as the rewards are saved and before
    /// the store confirms the order, so purchase tracking follows what the player received. Restored orders,
    /// claims and replays of an order already paid raise nothing. <see cref="Fulfilled"/> is raised on the main
    /// thread. Singleton of the IAP services.
    /// </summary>
    public sealed class IAPPackFulfillments
    {
        private readonly IMainThreadDispatcher _dispatcher;

        /// <param name="dispatcher">Raises on the main thread; null raises on the caller.</param>
        public IAPPackFulfillments(IMainThreadDispatcher dispatcher = null)
        {
            _dispatcher = dispatcher;
        }

        /// <summary>
        /// A new purchase was paid; the result carries its product id and its tracking order id
        /// (<see cref="IAPStoreOrderIds.TrackingIdOf"/>).
        /// </summary>
        public event Action<IAPPurchaseResult> Fulfilled;

        internal void Raise(IAPPurchaseResult result)
        {
            bool posted = _dispatcher != null && !_dispatcher.IsMainThread &&
                _dispatcher.TryPost(() => Fulfilled?.Invoke(result));
            if (!posted)
            {
                Fulfilled?.Invoke(result);
            }
        }
    }
}
