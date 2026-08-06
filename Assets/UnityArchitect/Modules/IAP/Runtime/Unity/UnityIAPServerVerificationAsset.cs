using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    public abstract class UnityIAPServerVerificationAsset :
        ScriptableObject,
        IIAPPurchaseVerifier
    {
        public async Task<IAPPurchaseVerificationResult> VerifyAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(order.Receipt) &&
                string.IsNullOrWhiteSpace(order.AppleJwsRepresentation))
            {
                return IAPPurchaseVerificationResult.Deferred(
                    "Store proof is not available for server verification.");
            }

            IAPPurchaseVerificationResult result =
                await VerifyWithServerAsync(order, cancellationToken)
                    .ConfigureAwait(false);

            return result
                ?? throw new InvalidOperationException(
                    "IAP server verifier returned no result.");
        }

        protected abstract Task<IAPPurchaseVerificationResult>
            VerifyWithServerAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken);

        public virtual void Validate()
        {
        }
    }
}
