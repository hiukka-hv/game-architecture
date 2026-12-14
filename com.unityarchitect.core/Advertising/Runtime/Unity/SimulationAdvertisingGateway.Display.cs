using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Advertising;
using static UnityArchitect.Core.Async.SafeEventInvoker;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    internal sealed partial class SimulationAdvertisingGateway :
        IAdvertisingGateway,
        IAdvertisingNativeOverlayGateway
    {
        public async Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingOperationResult rejected = TryBeginVisibilityChange(
                placementId,
                visible,
                out AdvertisingPlacementDefinition placement,
                out AdvertisingAvailability availability);
            if (rejected != null)
            {
                return rejected;
            }

            AdvertisingGatewaySnapshot snapshot;

            if (_presentation != null)
            {
                await _presentation.SetDisplayVisibleAsync(placement.Id, visible, cancellationToken)
                    .ConfigureAwait(false);
            }

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _placements[placement.Id] = CreateSnapshot(placement, availability, visible);
                _current = CreateGatewaySnapshotLocked();
                snapshot = _current;
            }

            PublishSafely(Changed, snapshot);

            if (visible)
            {
                NotifyImpression(placement);
            }

            return new AdvertisingOperationResult(placement.Id, AdvertisingOperationStatus.Completed);
        }

        // Returns a result when the visibility change is invalid or already applied; null when it must proceed.
        private AdvertisingOperationResult TryBeginVisibilityChange(
            string placementId,
            bool visible,
            out AdvertisingPlacementDefinition placement,
            out AdvertisingAvailability availability)
        {
            availability = AdvertisingAvailability.Unknown;

            lock (_sync)
            {
                placement = RequirePlacementLocked(placementId);

                if (!placement.IsDisplay)
                {
                    return new AdvertisingOperationResult(
                        placement.Id,
                        AdvertisingOperationStatus.Failed,
                        "Only display placements can change visibility.");
                }

                AdvertisingPlacementSnapshot current = _placements[placement.Id];

                if (current.IsVisible == visible)
                {
                    return new AdvertisingOperationResult(placement.Id, AdvertisingOperationStatus.Completed);
                }

                if (visible && current.Availability != AdvertisingAvailability.Ready)
                {
                    return new AdvertisingOperationResult(
                        placement.Id,
                        AdvertisingOperationStatus.NotReady,
                        "Simulation placement is not ready.");
                }

                availability = current.Availability;
                return null;
            }
        }

        public async Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingPlacementDefinition placement;

            lock (_sync)
            {
                placement = RequirePlacementLocked(placementId);

                if (!placement.IsDisplay)
                {
                    return new AdvertisingOperationResult(
                        placement.Id,
                        AdvertisingOperationStatus.Failed,
                        "Only display placements can be destroyed explicitly.");
                }
            }

            if (_presentation != null)
            {
                await _presentation.DestroyDisplayAsync(placement.Id, cancellationToken)
                    .ConfigureAwait(false);
            }

            AdvertisingGatewaySnapshot snapshot;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _placements[placement.Id] = CreateSnapshot(placement, AdvertisingAvailability.Unknown, false);
                _current = CreateGatewaySnapshotLocked();
                snapshot = _current;
            }

            PublishSafely(Changed, snapshot);
            return new AdvertisingOperationResult(placement.Id, AdvertisingOperationStatus.Completed);
        }

        public async Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingPlacementDefinition placement;

            lock (_sync)
            {
                placement = RequirePlacementLocked(request.PlacementId);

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
            }

            if (_presentation != null)
            {
                await _presentation.UpdateNativeOverlayAsync(request, cancellationToken)
                    .ConfigureAwait(false);
            }

            return new AdvertisingOperationResult(placement.Id, AdvertisingOperationStatus.Completed);
        }
    }
}
