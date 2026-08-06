using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        public AdvertisingAccessDecision CanShow(string placementId)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            AdvertisingAccessDecision policyDecision =
                _accessPolicy.Evaluate(placement);

            lock (_sync)
            {
                return EvaluateShowLocked(placement, policyDecision);
            }
        }

        public async Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            AdvertisingAccessDecision policyDecision =
                _accessPolicy.Evaluate(placement);
            AdvertisingAccessDecision decision;
            bool notReady;

            lock (_sync)
            {
                decision = EvaluateBaseAccessLocked(
                    placement,
                    policyDecision);
                notReady = placement.Enabled &&
                           (!IsOperationalLocked() ||
                            !_gatewaySnapshot.CanRequestAds);
            }

            if (!decision.Allowed)
            {
                return notReady
                    ? OperationNotReady(placement.Id, decision.Reason)
                    : OperationSkipped(placement.Id, decision.Reason);
            }

            AdvertisingOperationResult result =
                await _gateway.PreloadAsync(
                        placement.Id,
                        cancellationToken)
                    .ConfigureAwait(false);
            return ValidateOperationResult(placement.Id, result);
        }

        public async Task<AdvertisingShowResult> ShowAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!placement.IsFullScreen)
            {
                return CompleteImmediate(
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    "Banner placements use SetBannerVisibleAsync.");
            }

            string requestId = Guid.NewGuid().ToString("N");
            AdvertisingAccessDecision policyDecision =
                _accessPolicy.Evaluate(placement);
            AdvertisingAccessDecision decision;
            bool notReady;
            var completion =
                new TaskCompletionSource<AdvertisingShowResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            AdvertisingServiceSnapshot snapshot = null;

            lock (_sync)
            {
                decision = EvaluateShowLocked(
                    placement,
                    policyDecision);
                notReady = !IsOperationalLocked() ||
                           !_gatewaySnapshot.CanRequestAds ||
                           !string.IsNullOrEmpty(
                               _activeFullScreenRequestId) ||
                           !TryGetSnapshotLocked(
                               placement.Id,
                               out AdvertisingPlacementSnapshot current) ||
                           current.Availability !=
                               AdvertisingAvailability.Ready;

                if (decision.Allowed)
                {
                    _activeFullScreenRequestId = requestId;
                    _activeFullScreenPlacementId = placement.Id;
                    _activeShowCompletion = completion;
                    snapshot = CreateSnapshotLocked();
                }
            }

            if (!decision.Allowed)
            {
                return CompleteImmediate(
                    placement.Id,
                    notReady
                        ? AdvertisingShowStatus.NotReady
                        : AdvertisingShowStatus.Skipped,
                    decision.Reason);
            }

            NotifyChanged(snapshot);
            _ = RunShowAsync(
                placement,
                new AdvertisingShowRequest(requestId, placement.Id),
                completion);
            _ = ObserveFailureAsync(completion.Task);

            return await WaitForCallerAsync(
                    completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<AdvertisingOperationResult> SetBannerVisibleAsync(
            string placementId,
            bool visible,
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
                    "Only banner placements can change visibility.");
            }

            if (visible)
            {
                AdvertisingAccessDecision policyDecision =
                    _accessPolicy.Evaluate(placement);
                AdvertisingAccessDecision decision;

                lock (_sync)
                {
                    decision = EvaluateBaseAccessLocked(
                        placement,
                        policyDecision);
                }

                if (!decision.Allowed)
                {
                    return OperationSkipped(
                        placement.Id,
                        decision.Reason);
                }
            }

            AdvertisingOperationResult result =
                await _gateway.SetBannerVisibleAsync(
                        placement.Id,
                        visible,
                        cancellationToken)
                    .ConfigureAwait(false);
            return ValidateOperationResult(placement.Id, result);
        }

        public async Task<AdvertisingOperationResult>
            ShowPrivacyOptionsAsync(
                CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            lock (_sync)
            {
                if (!IsOperationalLocked())
                {
                    return new AdvertisingOperationResult(
                        string.Empty,
                        AdvertisingOperationStatus.NotReady,
                        "Advertising service is not initialized.");
                }
            }

            return await _gateway.ShowPrivacyOptionsAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task RunShowAsync(
            AdvertisingPlacementDefinition placement,
            AdvertisingShowRequest request,
            TaskCompletionSource<AdvertisingShowResult> completion)
        {
            AdvertisingShowResult result;

            try
            {
                result = await _gateway.ShowAsync(request, _lifetime.Token)
                    .ConfigureAwait(false);
                result = ValidateGatewayResult(placement, request, result);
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

            AdvertisingServiceSnapshot snapshot;

            lock (_sync)
            {
                if (string.Equals(
                        _activeFullScreenRequestId,
                        request.RequestId,
                        StringComparison.Ordinal))
                {
                    _activeFullScreenRequestId = null;
                    _activeFullScreenPlacementId = null;
                    _activeShowCompletion = null;
                }

                if (result.Succeeded)
                {
                    _showCounts.TryGetValue(
                        placement.Id,
                        out int currentCount);
                    _showCounts[placement.Id] = currentCount + 1;
                    _lastShowTimes[placement.Id] = _clock.ElapsedSeconds;
                }

                snapshot = CreateSnapshotLocked();
            }

            completion.TrySetResult(result);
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

            if (result.RewardEarned &&
                placement.Format != AdvertisingFormat.Rewarded)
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

            if (!string.Equals(
                    placementId,
                    result.PlacementId,
                    StringComparison.Ordinal))
            {
                return new AdvertisingOperationResult(
                    placementId,
                    AdvertisingOperationStatus.Failed,
                    "Advertising gateway returned a result for another placement.");
            }

            return result;
        }

        private AdvertisingAccessDecision EvaluateShowLocked(
            AdvertisingPlacementDefinition placement,
            AdvertisingAccessDecision policyDecision)
        {
            AdvertisingAccessDecision baseDecision =
                EvaluateBaseAccessLocked(placement, policyDecision);

            if (!baseDecision.Allowed)
            {
                return baseDecision;
            }

            if (!placement.IsFullScreen)
            {
                return AdvertisingAccessDecision.Block(
                    "Banner placements do not use ShowAsync.");
            }

            if (!string.IsNullOrEmpty(_activeFullScreenRequestId))
            {
                return AdvertisingAccessDecision.Block(
                    "Another full-screen advertisement is active.");
            }

            if (!TryGetSnapshotLocked(
                    placement.Id,
                    out AdvertisingPlacementSnapshot snapshot) ||
                snapshot.Availability != AdvertisingAvailability.Ready)
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising placement is not ready.");
            }

            _showCounts.TryGetValue(placement.Id, out int count);

            if (placement.MaxShowsPerSession > 0 &&
                count >= placement.MaxShowsPerSession)
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising session limit was reached.");
            }

            if (placement.MinimumInterval > TimeSpan.Zero &&
                _lastShowTimes.TryGetValue(
                    placement.Id,
                    out double lastShowTime) &&
                _clock.ElapsedSeconds - lastShowTime <
                placement.MinimumInterval.TotalSeconds)
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising placement is inside its cooldown.");
            }

            return AdvertisingAccessDecision.Allow();
        }

        private AdvertisingAccessDecision EvaluateBaseAccessLocked(
            AdvertisingPlacementDefinition placement,
            AdvertisingAccessDecision policyDecision)
        {
            if (!placement.Enabled)
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising placement is disabled.");
            }

            if (!IsOperationalLocked())
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising service is not initialized.");
            }

            if (!_gatewaySnapshot.CanRequestAds)
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising consent does not allow ad requests.");
            }

            return policyDecision.Allowed ||
                   !string.IsNullOrWhiteSpace(policyDecision.Reason)
                ? policyDecision
                : AdvertisingAccessDecision.Block(
                    "Advertising access policy blocked the placement.");
        }

        private bool IsOperationalLocked()
        {
            return _state == AdvertisingServiceState.Ready ||
                   _state == AdvertisingServiceState.Degraded;
        }

        private bool TryGetSnapshotLocked(
            string placementId,
            out AdvertisingPlacementSnapshot placement)
        {
            placement = null;

            for (int index = 0;
                 index < _gatewaySnapshot.Placements.Count;
                 index++)
            {
                AdvertisingPlacementSnapshot candidate =
                    _gatewaySnapshot.Placements[index];

                if (string.Equals(
                        candidate.Id,
                        placementId,
                        StringComparison.Ordinal))
                {
                    placement = candidate;
                    return true;
                }
            }

            return false;
        }

        private AdvertisingShowResult CompleteImmediate(
            string placementId,
            AdvertisingShowStatus status,
            string message)
        {
            var result = new AdvertisingShowResult(
                string.Empty,
                placementId,
                status,
                message);
            NotifyShowCompleted(result);
            return result;
        }

        private static AdvertisingOperationResult OperationSkipped(
            string placementId,
            string message)
        {
            return new AdvertisingOperationResult(
                placementId,
                AdvertisingOperationStatus.Skipped,
                message);
        }

        private static AdvertisingOperationResult OperationNotReady(
            string placementId,
            string message)
        {
            return new AdvertisingOperationResult(
                placementId,
                AdvertisingOperationStatus.NotReady,
                message);
        }
    }
}
