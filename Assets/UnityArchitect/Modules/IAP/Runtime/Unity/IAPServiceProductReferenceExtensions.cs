using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Convenience methods that purchase a product by reference.
    /// </summary>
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

            return service.PurchaseAsync(product.RequireProductId(), cancellationToken);
        }
    }
}
