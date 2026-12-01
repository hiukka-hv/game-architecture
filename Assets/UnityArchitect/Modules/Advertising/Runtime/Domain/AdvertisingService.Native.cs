using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        public async Task<AdvertisingOperationResult>
            UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            AdvertisingPlacementDefinition placement =
                RequirePlacement(request.PlacementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!placement.IsDisplay ||
                !string.Equals(
                    placement.FormatKey,
                    "native",
                    StringComparison.Ordinal))
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Only Native display placements can update a native overlay layout.");
            }

            if (!(_gateway is IAdvertisingNativeOverlayGateway nativeGateway))
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "The selected advertising provider does not implement Native overlay layout.");
            }

            AdvertisingAccessDecision policyDecision =
                EvaluateAccessPolicy(
                    placement,
                    AdvertisingAccessOperation.Present);
            AdvertisingAccessDecision decision;
            bool notReady;

            lock (_sync)
            {
                decision = EvaluateBaseAccessLocked(
                    placement,
                    policyDecision);
                notReady = !IsOperationalLocked() ||
                           !CanRequestAdsLocked();
            }

            if (!decision.Allowed)
            {
                return notReady
                    ? OperationNotReady(placement.Id, decision.Reason)
                    : OperationSkipped(placement.Id, decision.Reason);
            }

            using CancellationTokenSource operation = LinkOperation(cancellationToken);
            AdvertisingOperationResult result =
                await nativeGateway.UpdateNativeOverlayAsync(
                        request,
                        operation.Token)
                    .ConfigureAwait(false);
            operation.Token.ThrowIfCancellationRequested();
            return ValidateOperationResult(placement.Id, result);
        }
    }
}
