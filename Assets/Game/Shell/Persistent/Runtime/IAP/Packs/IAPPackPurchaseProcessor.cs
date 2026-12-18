using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Rewards;
using UnityArchitect.Systems.IAP;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Fulfills an order by granting its pack's rewards through the <see cref="RewardService"/>. The grant id is
    /// <c>iap_&lt;order id&gt;</c>, so a replayed order pays nothing again but is still confirmed. A failed save
    /// defers the order: the store keeps it pending and it is retried. A restored non-consumable this save has not
    /// paid is not granted: it waits in <see cref="IAPPackClaims"/> for the player to claim it. Safe to call
    /// concurrently.
    /// </summary>
    internal sealed class IAPPackPurchaseProcessor : IIAPPurchaseProcessor
    {
        public const string GrantPrefix = "iap_";

        private readonly IAPPackCatalog _catalog;
        private readonly RewardService _rewards;
        private readonly Func<string, string> _placementOf;
        private readonly IAPPackClaims _claims;
        private readonly Func<string, IAPProductType?> _productTypeOf;
        private readonly IAPPackFulfillments _fulfillments;

        /// <param name="placementOf">The tracking placement a product was bought from, for its resource_earn.</param>
        /// <param name="claims">Holds restored non-consumables until claimed; null grants them at once.</param>
        /// <param name="productTypeOf">The store type of a product; null when unknown.</param>
        public IAPPackPurchaseProcessor(IAPPackCatalog catalog, RewardService rewards,
            Func<string, string> placementOf = null, IAPPackClaims claims = null,
            Func<string, IAPProductType?> productTypeOf = null, IAPPackFulfillments fulfillments = null)
        {
            _fulfillments = fulfillments;
            _claims = claims;
            _productTypeOf = productTypeOf;
            _placementOf = placementOf;
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
        }

        public async Task<IAPPurchaseProcessingResult> ProcessAsync(IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            if (order.ProductIds.Count != 1)
            {
                return IAPPurchaseProcessingResult.Rejected("An IAP pack order holds exactly one product.");
            }

            string productId = order.ProductIds[0];
            IAPPack pack = _catalog.FindByProduct(productId);
            if (pack == null)
            {
                return IAPPurchaseProcessingResult.Rejected($"No IAP pack sells '{productId}'.");
            }

            if (WaitsForClaim(order, productId))
            {
                return IAPPurchaseProcessingResult.Fulfilled("Restored; waits for the player to claim it.");
            }

            var grant = new RewardGrant(GrantPrefix + order.OrderId, RewardSource.Purchase, pack.ToItems(),
                _placementOf?.Invoke(productId));
            try
            {
                bool granted = await _rewards.GrantAsync(grant, cancellationToken);
                if (granted && !order.IsRestored)
                {
                    _fulfillments?.Raise(new IAPPurchaseResult(IAPPurchaseStatus.Succeeded, productId,
                        IAPStoreOrderIds.TrackingIdOf(order), order.TransactionId));
                }

                return IAPPurchaseProcessingResult.Fulfilled(granted ? null : "The order was already granted.");
            }
            catch (OperationCanceledException)
            {
                return IAPPurchaseProcessingResult.Deferred("The grant was cancelled; the order stays pending.");
            }
            catch (Exception exception)
            {
                return IAPPurchaseProcessingResult.Deferred($"Granting pack '{pack.Id}' failed: {exception.Message}");
            }
        }

        // A restored non-consumable this save has not paid is kept for the player to claim instead of paid now.
        private bool WaitsForClaim(IAPPurchaseOrder order, string productId)
        {
            if (!order.IsRestored || _claims == null ||
                _productTypeOf?.Invoke(productId) != IAPProductType.NonConsumable)
            {
                return false;
            }

            if (!_rewards.WasGranted(GrantPrefix + order.OrderId))
            {
                _claims.Add(productId, order.OrderId);
            }

            return true;
        }
    }
}
