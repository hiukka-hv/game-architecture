using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    public sealed class IAPVerifyingPurchaseProcessor :
        IIAPPurchaseProcessor
    {
        private readonly IIAPPurchaseVerifier _verifier;
        private readonly IIAPPurchaseProcessor _fulfillmentProcessor;

        public IAPVerifyingPurchaseProcessor(
            IIAPPurchaseVerifier verifier,
            IIAPPurchaseProcessor fulfillmentProcessor)
        {
            _verifier = verifier
                ?? throw new ArgumentNullException(nameof(verifier));
            _fulfillmentProcessor = fulfillmentProcessor
                ?? throw new ArgumentNullException(
                    nameof(fulfillmentProcessor));
        }

        public async Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            cancellationToken.ThrowIfCancellationRequested();
            IAPPurchaseVerificationResult verification =
                await _verifier
                    .VerifyAsync(order, cancellationToken);

            if (verification == null)
            {
                throw new InvalidOperationException(
                    "IAP purchase verifier returned no result.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            switch (verification.Decision)
            {
                case IAPPurchaseVerificationDecision.Verified:
                    IAPPurchaseProcessingResult fulfillment =
                        await _fulfillmentProcessor
                            .ProcessAsync(order, cancellationToken);

                    return fulfillment
                        ?? throw new InvalidOperationException(
                            "IAP fulfillment processor returned no result.");

                case IAPPurchaseVerificationDecision.Rejected:
                    return IAPPurchaseProcessingResult.Rejected(
                        verification.Message);

                default:
                    return IAPPurchaseProcessingResult.Deferred(
                        verification.Message);
            }
        }
    }
}
