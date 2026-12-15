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
    /// defers the order: the store keeps it pending and it is retried. Stateless; safe to call concurrently.
    /// </summary>
    internal sealed class IAPPackPurchaseProcessor : IIAPPurchaseProcessor
    {
        public const string GrantPrefix = "iap_";

        private readonly IAPPackCatalog _catalog;
        private readonly RewardService _rewards;
        private readonly Func<string, string> _placementOf;

        /// <param name="placementOf">The tracking placement a product was bought from, for its resource_earn.</param>
        public IAPPackPurchaseProcessor(IAPPackCatalog catalog, RewardService rewards,
            Func<string, string> placementOf = null)
        {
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

            var grant = new RewardGrant(GrantPrefix + order.OrderId, RewardSource.Purchase, pack.ToItems(),
                _placementOf?.Invoke(productId));
            try
            {
                bool granted = await _rewards.GrantAsync(grant, cancellationToken);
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
    }
}
