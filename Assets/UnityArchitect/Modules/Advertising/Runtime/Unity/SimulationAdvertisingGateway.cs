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
        private const string ProviderKey = "simulation";

        private readonly object _sync = new object();
        private readonly Dictionary<string, AdvertisingPlacementDefinition>
            _definitions =
                new Dictionary<string, AdvertisingPlacementDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, AdvertisingPlacementSnapshot>
            _placements =
                new Dictionary<string, AdvertisingPlacementSnapshot>(StringComparer.Ordinal);
        private readonly IAdvertisingSimulationPresentation _presentation;

        private AdvertisingGatewaySnapshot _current =
            AdvertisingGatewaySnapshot.Uninitialized();
        private bool _disposed;
        private AdvertisingShowRequest _activeShow;

        public AdvertisingGatewaySnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public event Action<AdvertisingGatewaySnapshot> Changed;
        public event Action<AdvertisingImpression> ImpressionRecorded;
        public event Action<AdvertisingClick> ClickRecorded;
        public event Action<AdvertisingRevenue> RevenuePaid;
        public event Action<AdvertisingFailure> FailureReported;

        public SimulationAdvertisingGateway(IAdvertisingSimulationPresentation presentation = null)
        {
            _presentation = presentation;

            if (_presentation != null)
            {
                _presentation.Clicked += HandleClicked;
            }
        }

        public Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingGatewaySnapshot snapshot;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (_activeShow != null)
                {
                    throw new InvalidOperationException("Simulation cannot reinitialize while a fullscreen advertisement is active.");
                }

                if (placements == null || placements.Count == 0)
                {
                    throw new ArgumentException(
                        "Simulation Advertising requires at least one placement.",
                        nameof(placements));
                }

                var validated = new Dictionary<string, AdvertisingPlacementDefinition>(StringComparer.Ordinal);
                for (int index = 0; index < placements.Count; index++)
                {
                    AdvertisingPlacementDefinition placement = placements[index]
                        ?? throw new ArgumentException($"Simulation placement at index {index} is missing.", nameof(placements));
                    validated.Add(placement.Id, placement);
                }

                _definitions.Clear();
                _placements.Clear();
                foreach (AdvertisingPlacementDefinition placement in validated.Values)
                {
                    _definitions.Add(placement.Id, placement);
                    _placements.Add(placement.Id, CreateSnapshot( placement, AdvertisingAvailability.Unknown, false));
                }

                _current = CreateGatewaySnapshotLocked();
                snapshot = _current;
            }

            _presentation?.Initialize(placements);
            PublishSafely(Changed, snapshot);
            return Task.CompletedTask;
        }

        public Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AdvertisingGatewaySnapshot snapshot;
            AdvertisingPlacementDefinition placement;

            lock (_sync)
            {
                placement = RequirePlacementLocked(placementId);
                if (_activeShow != null && _activeShow.PlacementId == placement.Id)
                {
                    return Task.FromResult(new AdvertisingOperationResult(placement.Id, AdvertisingOperationStatus.Skipped));
                }

                bool visible = _placements[placement.Id].IsVisible;
                _placements[placement.Id] = CreateSnapshot(placement, AdvertisingAvailability.Ready, visible);
                _current = CreateGatewaySnapshotLocked();
                snapshot = _current;
            }

            PublishSafely(Changed, snapshot);
            return Task.FromResult(new AdvertisingOperationResult(placement.Id, AdvertisingOperationStatus.Completed));
        }

        public async Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            cancellationToken.ThrowIfCancellationRequested();

            AdvertisingPlacementDefinition placement = BeginShow(request, out AdvertisingShowResult rejection);

            if (placement == null)
            {
                return rejection;
            }

            NotifyImpression(placement);

            AdvertisingSimulationShowOutcome outcome;

            try
            {
                outcome = await RunPresentationAsync(request, placement, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                EndShow(request, placement);
            }

            cancellationToken.ThrowIfCancellationRequested();
            lock (_sync)
            {
                ThrowIfDisposedLocked();
            }

            return CreateShowResult(request, placement, outcome);
        }

        /// <summary>Marks the show as active; returns null and a rejection when it cannot start.</summary>
        private AdvertisingPlacementDefinition BeginShow(
            AdvertisingShowRequest request,
            out AdvertisingShowResult rejection)
        {
            AdvertisingPlacementDefinition placement;
            AdvertisingGatewaySnapshot snapshot;
            rejection = null;

            lock (_sync)
            {
                placement = RequirePlacementLocked(request.PlacementId);

                if (!placement.IsFullScreen)
                {
                    rejection = new AdvertisingShowResult(
                        request.RequestId,
                        placement.Id,
                        AdvertisingShowStatus.Failed,
                        "Display placements cannot use fullscreen ShowAsync.");
                    return null;
                }

                if (_activeShow != null || _placements[placement.Id].Availability != AdvertisingAvailability.Ready)
                {
                    rejection = new AdvertisingShowResult(
                        request.RequestId,
                        placement.Id,
                        AdvertisingShowStatus.NotReady,
                        "Simulation placement is not ready.");
                    return null;
                }

                _activeShow = request;
                _placements[placement.Id] = CreateSnapshot(placement, AdvertisingAvailability.Showing, false);
                _current = CreateGatewaySnapshotLocked();
                snapshot = _current;
            }

            PublishSafely(Changed, snapshot);
            return placement;
        }

        private async Task<AdvertisingSimulationShowOutcome> RunPresentationAsync(
            AdvertisingShowRequest request,
            AdvertisingPlacementDefinition placement,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_sync)
            {
                ThrowIfDisposedLocked();
            }

            if (_presentation != null)
            {
                return await _presentation.ShowAsync(request, cancellationToken).ConfigureAwait(false);
            }

            return placement.GrantsReward
                ? AdvertisingSimulationShowOutcome.RewardEarned
                : AdvertisingSimulationShowOutcome.Completed;
        }

        private void EndShow(AdvertisingShowRequest request, AdvertisingPlacementDefinition placement)
        {
            AdvertisingGatewaySnapshot snapshot = null;

            lock (_sync)
            {
                if (!_disposed && ReferenceEquals(_activeShow, request))
                {
                    _activeShow = null;
                    _placements[placement.Id] = CreateSnapshot(placement, AdvertisingAvailability.Ready, false);
                    _current = CreateGatewaySnapshotLocked();
                    snapshot = _current;
                }
            }

            if (snapshot != null)
            {
                PublishSafely(Changed, snapshot);
            }
        }

        private AdvertisingShowResult CreateShowResult(
            AdvertisingShowRequest request,
            AdvertisingPlacementDefinition placement,
            AdvertisingSimulationShowOutcome outcome)
        {
            if (outcome == AdvertisingSimulationShowOutcome.Failed)
            {
                PublishSafely(
                    FailureReported,
                    new AdvertisingFailure(
                        placement.Id,
                        ProviderKey,
                        AdvertisingFailureStage.Show,
                        "SIMULATED_FAILURE",
                        "Simulation advertisement failed."));
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Id,
                    AdvertisingShowStatus.Failed,
                    "Simulation advertisement failed.");
            }

            bool rewarded = outcome == AdvertisingSimulationShowOutcome.RewardEarned && placement.GrantsReward;
            return new AdvertisingShowResult(
                request.RequestId,
                placement.Id,
                rewarded ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Completed,
                "Simulation advertisement completed.");
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _activeShow = null;
                _definitions.Clear();
                _placements.Clear();
                _current = AdvertisingGatewaySnapshot.Uninitialized();
            }

            Changed = null;
            ImpressionRecorded = null;
            ClickRecorded = null;
            RevenuePaid = null;
            FailureReported = null;

            if (_presentation != null)
            {
                try
                {
                    _presentation.Clicked -= HandleClicked;
                }
                finally
                {
                    _presentation.Dispose();
                }
            }
        }

        private AdvertisingPlacementDefinition RequirePlacementLocked(string placementId)
        {
            ThrowIfDisposedLocked();
            string normalized = AdvertisingPlacementId.Require(placementId);

            if (!_definitions.TryGetValue(normalized, out AdvertisingPlacementDefinition placement))
            {
                throw new ArgumentException(
                    $"Simulation placement '{normalized}' is not configured.",
                    nameof(placementId));
            }

            return placement;
        }

        private AdvertisingGatewaySnapshot CreateGatewaySnapshotLocked()
        {
            var placements =
                new AdvertisingPlacementSnapshot[_placements.Count];
            int index = 0;

            foreach (AdvertisingPlacementSnapshot placement in
                     _placements.Values)
            {
                placements[index++] = placement;
            }

            return new AdvertisingGatewaySnapshot(true, false, AdvertisingConsentStatus.NotRequired, true, placements);
        }

        private static AdvertisingPlacementSnapshot CreateSnapshot(
            AdvertisingPlacementDefinition placement,
            AdvertisingAvailability availability,
            bool visible)
        {
            return new AdvertisingPlacementSnapshot(
                placement.Id,
                placement.FormatKey,
                placement.Behavior,
                availability,
                visible);
        }

        private void NotifyImpression(AdvertisingPlacementDefinition placement)
        {
            PublishSafely(
                ImpressionRecorded,
                new AdvertisingImpression(
                    placement.Id,
                    placement.FormatKey,
                    placement.Behavior,
                    ProviderKey,
                    "Simulation"));
            PublishSafely(
                RevenuePaid,
                new AdvertisingRevenue(
                    placement.Id,
                    placement.FormatKey,
                    placement.Behavior,
                    ProviderKey,
                    "Simulation",
                    0.001m,
                    "USD",
                    AdvertisingRevenuePrecision.Estimated));
        }

        private void HandleClicked(string placementId)
        {
            AdvertisingPlacementDefinition placement;

            lock (_sync)
            {
                if (_disposed ||
                    !_definitions.TryGetValue(placementId, out placement))
                {
                    return;
                }
            }

            PublishSafely(
                ClickRecorded,
                new AdvertisingClick(
                    placement.Id,
                    placement.FormatKey,
                    placement.Behavior,
                    ProviderKey,
                    "Simulation"));
        }

        // Simulation observers follow the same isolation contract as providers and stop once disposed.
        private void PublishSafely<T>(Action<T> handlers, T value)
        {
            InvokeSafely(handlers, value, IsDisposed);
        }

        private bool IsDisposed()
        {
            lock (_sync)
            {
                return _disposed;
            }
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SimulationAdvertisingGateway));
            }
        }
    }
}
