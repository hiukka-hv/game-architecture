using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        public async Task<AdvertisingOperationResult> ShowBannerAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!placement.IsBanner)
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Only banner placements can use ShowBannerAsync.");
            }

            AdvertisingOperationResult preload =
                await PreloadAsync(
                        placement.Id,
                        cancellationToken)
                    .ConfigureAwait(false);

            if (preload.Status == AdvertisingOperationStatus.Failed ||
                preload.Status == AdvertisingOperationStatus.NotReady)
            {
                return preload;
            }

            AdvertisingOperationResult readiness =
                await WaitUntilBannerReadyAsync(
                        placement,
                        cancellationToken)
                    .ConfigureAwait(false);

            if (!readiness.Succeeded)
            {
                return readiness;
            }

            cancellationToken.ThrowIfCancellationRequested();

            return await SetBannerVisibleAsync(
                    placement.Id,
                    true,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<AdvertisingOperationResult>
            WaitUntilBannerReadyAsync(
                AdvertisingPlacementDefinition placement,
                CancellationToken cancellationToken)
        {
            var completion =
                new TaskCompletionSource<AdvertisingOperationResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            void HandleChanged(AdvertisingServiceSnapshot snapshot)
            {
                AdvertisingOperationResult result;

                try
                {
                    result = EvaluateBannerReadiness(placement, snapshot);
                }
                catch (System.Exception exception)
                {
                    result = new AdvertisingOperationResult(
                        placement.Id,
                        AdvertisingOperationStatus.Failed,
                        exception.Message);
                }

                if (result != null)
                {
                    completion.TrySetResult(result);
                }
            }

            Changed += HandleChanged;

            try
            {
                HandleChanged(Current);

                return await WaitForCallerAsync(
                        completion.Task,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                Changed -= HandleChanged;
            }
        }

        private AdvertisingOperationResult EvaluateBannerReadiness(
            AdvertisingPlacementDefinition placement,
            AdvertisingServiceSnapshot snapshot)
        {
            AdvertisingAccessDecision policyDecision =
                _accessPolicy.Evaluate(placement);

            if (!placement.Enabled)
            {
                return OperationSkipped(
                    placement.Id,
                    "Advertising placement is disabled.");
            }

            if (snapshot.State == AdvertisingServiceState.Failed ||
                snapshot.State == AdvertisingServiceState.Disposed)
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    string.IsNullOrEmpty(snapshot.LastError)
                        ? "Advertising service is unavailable."
                        : snapshot.LastError);
            }

            if (!policyDecision.Allowed)
            {
                return OperationSkipped(
                    placement.Id,
                    string.IsNullOrWhiteSpace(policyDecision.Reason)
                        ? "Advertising access policy blocked the placement."
                        : policyDecision.Reason);
            }

            if (!snapshot.CanRequestAds)
            {
                return OperationNotReady(
                    placement.Id,
                    "Advertising consent does not allow ad requests.");
            }

            if (!snapshot.TryGetPlacement(
                    placement.Id,
                    out AdvertisingPlacementSnapshot current))
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Advertising provider omitted the banner placement.");
            }

            return current.Availability == AdvertisingAvailability.Ready
                ? new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Completed)
                : null;
        }
    }
}
