using System;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        private async Task RunShowOwnedAsync(AdvertisingPlacementDefinition placement, AdvertisingShowRequest request,
            TaskCompletionSource<AdvertisingShowResult> completion)
        {
            try
            {
                await RunShowAsync(placement, request, completion).ConfigureAwait(false);
            }
            finally
            {
                EndWorker();
            }
        }

        private async Task RunShowAsync(
            AdvertisingPlacementDefinition placement,
            AdvertisingShowRequest request,
            TaskCompletionSource<AdvertisingShowResult> completion)
        {
            AdvertisingShowResult result;
            IAdvertisingPresentationLease presentationLease = null;

            try
            {
                _lifetimeToken.ThrowIfCancellationRequested();
                presentationLease =
                    await _presentationGuard.AcquireAsync(placement.Id, placement.Behavior, _lifetimeToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Advertising presentation guard returned no lease.");

                _lifetimeToken.ThrowIfCancellationRequested();
                result = await ShowIfAllowedAsync(placement, request).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                result = new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    "Advertising show was cancelled by service shutdown.");
            }
            catch (Exception exception)
            {
                result = new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    exception.Message);
            }

            result = await ReleaseLeaseAsync(presentationLease, placement, request, result).ConfigureAwait(false);
            CompleteShow(placement, request, completion, result);
        }

        // Re-checks access and readiness right before showing: both can change while the guard was waiting.
        private async Task<AdvertisingShowResult> ShowIfAllowedAsync(
            AdvertisingPlacementDefinition placement,
            AdvertisingShowRequest request)
        {
            AdvertisingAccessDecision policy = EvaluateAccessPolicy(placement, AdvertisingAccessOperation.Present);
            AdvertisingAccessDecision decision;
            bool notReady;
            lock (_sync)
            {
                decision = EvaluateBaseAccessLocked(placement, policy);
                notReady = _disposed || !IsOperationalLocked() || !CanRequestAdsLocked() ||
                    !TryGetSnapshotLocked(placement.Id, out AdvertisingPlacementSnapshot current) ||
                    current.Availability != AdvertisingAvailability.Ready;
            }

            if (decision.Allowed && !notReady)
            {
                AdvertisingShowResult shown = await _gateway.ShowAsync(request, _lifetimeToken).ConfigureAwait(false);
                return ValidateGatewayResult(placement, request, shown);
            }

            return new AdvertisingShowResult(request.RequestId, placement.Id,
                notReady ? AdvertisingShowStatus.NotReady : AdvertisingShowStatus.Skipped,
                decision.Allowed ? "Advertising placement is not ready." : decision.Reason);
        }

        // A reward already earned is never downgraded because cleanup failed.
        private static async Task<AdvertisingShowResult> ReleaseLeaseAsync(
            IAdvertisingPresentationLease presentationLease,
            AdvertisingPlacementDefinition placement,
            AdvertisingShowRequest request,
            AdvertisingShowResult result)
        {
            if (presentationLease == null)
            {
                return result;
            }

            try
            {
                await presentationLease.ReleaseAsync(CancellationToken.None).ConfigureAwait(false);
                return result;
            }
            catch (Exception exception)
            {
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    result.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Failed,
                    $"{result.Message} Presentation cleanup failed: " + exception.Message);
            }
        }

        // Publishes the result only while this show still owns the active completion (not after dispose).
        private void CompleteShow(
            AdvertisingPlacementDefinition placement,
            AdvertisingShowRequest request,
            TaskCompletionSource<AdvertisingShowResult> completion,
            AdvertisingShowResult result)
        {
            AdvertisingServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed || !ReferenceEquals(_activeShowCompletion, completion))
                {
                    return;
                }

                if (string.Equals(_activeFullScreenRequestId, request.RequestId, StringComparison.Ordinal))
                {
                    _activeFullScreenRequestId = null;
                    _activeFullScreenPlacementId = null;
                    _activeShowCompletion = null;
                }

                if (result.Succeeded)
                {
                    _showCounts.TryGetValue(placement.Id, out int currentCount);
                    _showCounts[placement.Id] = currentCount + 1;
                    _lastShowTimes[placement.Id] = _clock.ElapsedSeconds;
                }

                snapshot = CreateSnapshotLocked();
                completion.TrySetResult(result);
            }

            NotifyShowCompleted(result);
            NotifyChanged(snapshot);
        }

        private AdvertisingShowResult ValidateGatewayResult(
            AdvertisingPlacementDefinition placement,
            AdvertisingShowRequest request,
            AdvertisingShowResult result)
        {
            if (result == null)
            {
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    "Advertising gateway returned no show result.");
            }

            if (!string.Equals(
                    request.RequestId,
                    result.RequestId,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    placement.Id,
                    result.PlacementId,
                    StringComparison.Ordinal))
            {
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    "Advertising gateway returned a result for another request.");
            }

            if (result.RewardEarned && !placement.GrantsReward)
            {
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    "Only rewarded placements may grant a reward.");
            }

            return result;
        }

        private static AdvertisingOperationResult ValidateOperationResult(
            string placementId,
            AdvertisingOperationResult result)
        {
            if (result == null)
            {
                return new AdvertisingOperationResult(
                    placementId,
                    AdvertisingOperationStatus.Failed,
                    "Advertising gateway returned no operation result.");
            }

            if (!string.Equals(placementId, result.PlacementId, StringComparison.Ordinal))
            {
                return new AdvertisingOperationResult(
                    placementId,
                    AdvertisingOperationStatus.Failed,
                    "Advertising gateway returned a result for another placement.");
            }

            return result;
        }
    }
}
