using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Asset base for the purchase verifier used by the project.
    /// </summary>
    public abstract class UnityIAPServerVerificationAsset :
        UnityIAPServerVerificationFactoryAsset,
        IIAPPurchaseVerifier
    {
        public sealed override IIAPPurchaseVerifier CreateVerifier(IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            return this;
        }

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
                return IAPPurchaseVerificationResult.Deferred("Store proof is not available for server verification.");
            }

            IAPPurchaseVerificationResult result =
                await VerifyWithServerAsync(order, cancellationToken)
                    .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            return result
                ?? throw new InvalidOperationException("IAP server verifier returned no result.");
        }

        protected abstract Task<IAPPurchaseVerificationResult>
            VerifyWithServerAsync(IAPPurchaseOrder order, CancellationToken cancellationToken);
    }
}
