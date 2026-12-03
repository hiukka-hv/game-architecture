using System;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;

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
                EvaluateAccessPolicy(placement, AdvertisingAccessOperation.Present);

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
                _ = ObserveFailureAsync(SetDisplayVisibleAsync( placement.Id, false, _lifetimeToken));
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
                EvaluateAccessPolicy(placement, AdvertisingAccessOperation.Preload);
            AdvertisingAccessDecision decision;
            bool notReady;

            lock (_sync)
            {
                decision = EvaluateBaseAccessLocked(placement, policyDecision);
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
                await _gateway.PreloadAsync(placement.Id, operation.Token)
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
            var completion =
                new TaskCompletionSource<AdvertisingShowResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            AdvertisingAccessDecision decision = TryReserveShow(
                placement,
                requestId,
                completion,
                cancellationToken,
                out bool notReady,
                out AdvertisingServiceSnapshot snapshot);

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

            return await WaitForCallerAsync(completion.Task, cancellationToken)
                .ConfigureAwait(false);
        }

        // Evaluates access and, when allowed, claims the full-screen slot for this request under the lock.
        private AdvertisingAccessDecision TryReserveShow(
            AdvertisingPlacementDefinition placement,
            string requestId,
            TaskCompletionSource<AdvertisingShowResult> completion,
            CancellationToken cancellationToken,
            out bool notReady,
            out AdvertisingServiceSnapshot snapshot)
        {
            AdvertisingAccessDecision policyDecision =
                EvaluateAccessPolicy(placement, AdvertisingAccessOperation.Present);
            snapshot = null;

            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                AdvertisingAccessDecision decision = EvaluateShowLocked(placement, policyDecision);
                notReady = !IsOperationalLocked() ||
                    !CanRequestAdsLocked() ||
                    !string.IsNullOrEmpty(_activeFullScreenRequestId) ||
                    !TryGetSnapshotLocked(placement.Id, out AdvertisingPlacementSnapshot current) ||
                    current.Availability != AdvertisingAvailability.Ready;

                if (decision.Allowed)
                {
                    BeginWorkerLocked();
                    _activeFullScreenRequestId = requestId;
                    _activeFullScreenPlacementId = placement.Id;
                    _activeShowCompletion = completion;
                    snapshot = CreateSnapshotLocked();
                }

                return decision;
            }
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
                    EvaluateAccessPolicy(placement, AdvertisingAccessOperation.Present);
                AdvertisingAccessDecision decision;

                lock (_sync)
                {
                    decision = EvaluateBaseAccessLocked(placement, policyDecision);
                }

                if (!decision.Allowed)
                {
                    return OperationSkipped(placement.Id, decision.Reason);
                }
            }

            using CancellationTokenSource operation = LinkOperation(cancellationToken);
            AdvertisingOperationResult result =
                await _gateway.SetDisplayVisibleAsync(placement.Id, visible, operation.Token)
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
                await _gateway.DestroyDisplayAsync(placement.Id, operation.Token)
                    .ConfigureAwait(false);
            operation.Token.ThrowIfCancellationRequested();
            return ValidateOperationResult(placement.Id, result);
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
                return AdvertisingAccessDecision.Block("Display placements do not use ShowAsync.");
            }

            if (!string.IsNullOrEmpty(_activeFullScreenRequestId))
            {
                return AdvertisingAccessDecision.Block("Another full-screen advertisement is active.");
            }

            if (!TryGetSnapshotLocked(
                    placement.Id,
                    out AdvertisingPlacementSnapshot snapshot) ||
                snapshot.Availability != AdvertisingAvailability.Ready)
            {
                return AdvertisingAccessDecision.Block("Advertising placement is not ready.");
            }

            _showCounts.TryGetValue(placement.Id, out int count);

            if (placement.MaxShowsPerSession > 0 &&
                count >= placement.MaxShowsPerSession)
            {
                return AdvertisingAccessDecision.Block("Advertising session limit was reached.");
            }

            if (placement.MinimumInterval > TimeSpan.Zero &&
                _lastShowTimes.TryGetValue(
                    placement.Id,
                    out double lastShowTime) &&
                _clock.ElapsedSeconds - lastShowTime <
                placement.MinimumInterval.TotalSeconds)
            {
                return AdvertisingAccessDecision.Block("Advertising placement is inside its cooldown.");
            }

            return AdvertisingAccessDecision.Allow();
        }

        private AdvertisingAccessDecision EvaluateBaseAccessLocked(
            AdvertisingPlacementDefinition placement,
            AdvertisingAccessDecision policyDecision)
        {
            if (_removedPlacementIds.Contains(placement.Id))
            {
                return AdvertisingAccessDecision.Block("Advertising placement is removed.");
            }

            if (!IsOperationalLocked())
            {
                return AdvertisingAccessDecision.Block("Advertising service is not initialized.");
            }

            if (!CanRequestAdsLocked())
            {
                return AdvertisingAccessDecision.Block("Advertising consent does not allow ad requests.");
            }

            return policyDecision.Allowed ||
                   !string.IsNullOrWhiteSpace(policyDecision.Reason)
                ? policyDecision
                : AdvertisingAccessDecision.Block("Advertising access policy blocked the placement.");
        }

        private AdvertisingAccessDecision EvaluateAccessPolicy(
            AdvertisingPlacementDefinition placement,
            AdvertisingAccessOperation operation)
        {
            try
            {
                AdvertisingAccessDecision decision = _accessPolicy is IAdvertisingOperationAccessPolicy policy
                    ? policy.Evaluate(new AdvertisingAccessContext(placement, operation))
                    : _accessPolicy.Evaluate(placement);
                lock (_sync)
                {
                    _failedPolicyPlacementIds.Remove(placement.Id);
                }

                return decision;
            }
            catch (Exception exception)
            {
                // A faulty custom policy must block the ad instead of failing the caller.
                ReportPolicyFailure(placement, exception);
                return AdvertisingAccessDecision.Block("Advertising access policy evaluation failed.");
            }
        }

        // Reported once per placement until the policy succeeds again, so a policy polled every frame cannot flood
        // FailureReported.
        private void ReportPolicyFailure(AdvertisingPlacementDefinition placement, Exception exception)
        {
            lock (_sync)
            {
                if (_disposed || !_failedPolicyPlacementIds.Add(placement.Id))
                {
                    return;
                }
            }

            InvokeIfAlive(
                FailureReported,
                new AdvertisingFailure(
                    placement.Id,
                    PolicyFailureProviderKey,
                    AdvertisingFailureStage.Policy,
                    exception.GetType().Name,
                    exception.Message));
        }

        private bool IsOperationalLocked()
        {
            return _state == AdvertisingServiceState.Ready ||
                   _state == AdvertisingServiceState.Degraded;
        }

        private bool TryGetSnapshotLocked(string placementId, out AdvertisingPlacementSnapshot placement)
        {
            placement = null;

            for (int index = 0;
                 index < _gatewaySnapshot.Placements.Count;
                 index++)
            {
                AdvertisingPlacementSnapshot candidate =
                    _gatewaySnapshot.Placements[index];

                if (string.Equals(candidate.Id, placementId, StringComparison.Ordinal))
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
            var result = new AdvertisingShowResult(string.Empty, placementId, status, message);
            NotifyShowCompleted(result);
            return result;
        }

        private static AdvertisingOperationResult OperationSkipped(string placementId, string message)
        {
            return new AdvertisingOperationResult(placementId, AdvertisingOperationStatus.Skipped, message);
        }

        private static AdvertisingOperationResult OperationNotReady(string placementId, string message)
        {
            return new AdvertisingOperationResult(placementId, AdvertisingOperationStatus.NotReady, message);
        }
    }
}
