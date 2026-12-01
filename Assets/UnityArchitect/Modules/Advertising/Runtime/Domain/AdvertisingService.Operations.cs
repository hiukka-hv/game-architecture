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
                EvaluateAccessPolicy(
                    placement,
                    AdvertisingAccessOperation.Present);

            lock (_sync)
            {
                return EvaluateShowLocked(placement, policyDecision);
            }
        }

        public bool IsRemoved(string placementId)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();

            lock (_sync)
            {
                return _removedPlacementIds.Contains(placement.Id);
            }
        }

        public void SetRemoved(string placementId, bool removed)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            AdvertisingServiceSnapshot snapshot;
            bool changed;

            lock (_sync)
            {
                ThrowIfDisposed();
                changed = removed
                    ? _removedPlacementIds.Add(placement.Id)
                    : _removedPlacementIds.Remove(placement.Id);
                snapshot = changed ? CreateSnapshotLocked() : null;
            }

            if (!changed)
            {
                return;
            }

            NotifyChanged(snapshot);

            if (removed && placement.IsDisplay)
            {
                _ = ObserveFailureAsync(
                    SetDisplayVisibleAsync(
                        placement.Id,
                        false,
                        _lifetimeToken));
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
                EvaluateAccessPolicy(
                    placement,
                    AdvertisingAccessOperation.Preload);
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
                await _gateway.PreloadAsync(
                        placement.Id,
                        operation.Token)
                    .ConfigureAwait(false);
            operation.Token.ThrowIfCancellationRequested();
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
                    "Display placements use SetDisplayVisibleAsync.");
            }

            string requestId = Guid.NewGuid().ToString("N");
            AdvertisingAccessDecision policyDecision =
                EvaluateAccessPolicy(
                    placement,
                    AdvertisingAccessOperation.Present);
            AdvertisingAccessDecision decision;
            bool notReady;
            var completion =
                new TaskCompletionSource<AdvertisingShowResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            AdvertisingServiceSnapshot snapshot = null;

            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                decision = EvaluateShowLocked(
                    placement,
                    policyDecision);
                notReady = !IsOperationalLocked() ||
                           !CanRequestAdsLocked() ||
                           !string.IsNullOrEmpty(
                               _activeFullScreenRequestId) ||
                           !TryGetSnapshotLocked(
                               placement.Id,
                               out AdvertisingPlacementSnapshot current) ||
                           current.Availability !=
                               AdvertisingAvailability.Ready;

                if (decision.Allowed)
                {
                    BeginWorkerLocked();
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
            _ = ObserveFailureAsync(RunShowOwnedAsync(
                placement,
                new AdvertisingShowRequest(requestId, placement.Id),
                completion));
            _ = ObserveFailureAsync(completion.Task);

            return await WaitForCallerAsync(
                    completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!placement.IsDisplay)
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Only display placements can change visibility.");
            }

            if (visible)
            {
                AdvertisingAccessDecision policyDecision =
                    EvaluateAccessPolicy(
                        placement,
                        AdvertisingAccessOperation.Present);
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

            using CancellationTokenSource operation = LinkOperation(cancellationToken);
            AdvertisingOperationResult result =
                await _gateway.SetDisplayVisibleAsync(
                        placement.Id,
                        visible,
                        operation.Token)
                    .ConfigureAwait(false);
            operation.Token.ThrowIfCancellationRequested();
            return ValidateOperationResult(placement.Id, result);
        }

        public async Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!placement.IsDisplay)
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Only display placements can be destroyed explicitly.");
            }

            using CancellationTokenSource operation = LinkOperation(cancellationToken);
            AdvertisingOperationResult result =
                await _gateway.DestroyDisplayAsync(
                        placement.Id,
                        operation.Token)
                    .ConfigureAwait(false);
            operation.Token.ThrowIfCancellationRequested();
            return ValidateOperationResult(placement.Id, result);
        }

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
                    await _presentationGuard.AcquireAsync(
                            placement.Id,
                            placement.Behavior,
                            _lifetimeToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException(
                        "Advertising presentation guard returned no lease.");

                _lifetimeToken.ThrowIfCancellationRequested();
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

                if (!decision.Allowed || notReady)
                {
                    result = new AdvertisingShowResult(request.RequestId, placement.Id,
                        notReady ? AdvertisingShowStatus.NotReady : AdvertisingShowStatus.Skipped,
                        decision.Allowed ? "Advertising placement is not ready." : decision.Reason);
                }
                else
                {
                    result = await _gateway.ShowAsync(
                            request,
                            _lifetimeToken)
                        .ConfigureAwait(false);
                    result = ValidateGatewayResult(
                        placement,
                        request,
                        result);
                }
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

            if (presentationLease != null)
            {
                try
                {
                    await presentationLease.ReleaseAsync(
                            CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    result = new AdvertisingShowResult(
                        request.RequestId,
                        placement.Id,
                        result.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Failed,
                        $"{result.Message} Presentation cleanup failed: " +
                        exception.Message);
                }
            }

            AdvertisingServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed || !ReferenceEquals(_activeShowCompletion, completion))
                {
                    return;
                }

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
                    "Display placements do not use ShowAsync.");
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
            if (_removedPlacementIds.Contains(placement.Id))
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising placement is removed.");
            }

            if (!IsOperationalLocked())
            {
                return AdvertisingAccessDecision.Block(
                    "Advertising service is not initialized.");
            }

            if (!CanRequestAdsLocked())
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

        private AdvertisingAccessDecision EvaluateAccessPolicy(
            AdvertisingPlacementDefinition placement,
            AdvertisingAccessOperation operation)
        {
            return _accessPolicy is IAdvertisingOperationAccessPolicy policy
                ? policy.Evaluate(
                    new AdvertisingAccessContext(placement, operation))
                : _accessPolicy.Evaluate(placement);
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
