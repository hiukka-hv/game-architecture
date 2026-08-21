using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    [Serializable]
    public struct IAPProductReference
    {
        [IAPProductId]
        [SerializeField]
        private string productId;

        public string ProductId => productId ?? string.Empty;
        public bool IsAssigned =>
            !string.IsNullOrWhiteSpace(productId);

        public IAPProductReference(string productId)
        {
            this.productId = IAPProductId.Require(productId);
        }

        public string RequireProductId()
        {
            return IAPProductId.Require(productId);
        }

        public override string ToString()
        {
            return ProductId;
        }
    }

    public static class IAPServiceProductReferenceExtensions
    {
        public static Task<IAPPurchaseResult> PurchaseAsync(
            this IIAPService service,
            IAPProductReference product,
            CancellationToken cancellationToken = default)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            return service.PurchaseAsync(
                product.RequireProductId(),
                cancellationToken);
        }
    }
}
