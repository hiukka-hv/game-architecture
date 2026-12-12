using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

namespace Game.Persistent.IAP
{
    internal sealed class GameIAPPurchaseProcessor : IIAPPurchaseProcessor
    {
        private readonly string _entitlementProductId;
        private readonly GameIAPEntitlementRepository _repository;

        public GameIAPPurchaseProcessor(
            string entitlementProductId,
            GameIAPEntitlementRepository repository)
        {
            _entitlementProductId = IAPProductId.Require(
                entitlementProductId,
                nameof(entitlementProductId));
            _repository = repository
                ?? throw new ArgumentNullException(nameof(repository));
        }

        public async Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            if (order.ProductIds.Count != 1 ||
                !string.Equals(
                    order.ProductIds[0],
                    _entitlementProductId,
                    StringComparison.Ordinal))
            {
                return IAPPurchaseProcessingResult.Rejected(
                    "The order does not match the configured entitlement product.");
            }

            try
            {
                await _repository.GrantAsync(
                    order.OrderId,
                    cancellationToken);
                return IAPPurchaseProcessingResult.Fulfilled();
            }
            catch (OperationCanceledException)
            {
                return IAPPurchaseProcessingResult.Deferred(
                    "Entitlement persistence was cancelled and remains pending.");
            }
            catch (Exception exception)
            {
                return IAPPurchaseProcessingResult.Deferred(exception.Message);
            }
        }
    }
}
