using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService :
        IAdvertisingService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IAdvertisingGateway _gateway;
        private readonly IAdvertisingAccessPolicy _accessPolicy;
        private readonly IReadOnlyList<AdvertisingPlacementDefinition>
            _placements;
        private readonly Dictionary<string, AdvertisingPlacementDefinition>
            _placementById;
        private readonly Dictionary<string, int> _showCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _lastShowTimes =
            new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly IAdvertisingClock _clock;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();

        private AdvertisingGatewaySnapshot _gatewaySnapshot;
        private AdvertisingServiceState _state =
            AdvertisingServiceState.Uninitialized;
        private string _lastError = string.Empty;
        private string _activeFullScreenRequestId;
        private string _activeFullScreenPlacementId;
        private TaskCompletionSource<AdvertisingShowResult>
            _activeShowCompletion;
        private Task _initializationTask;
        private bool _accessPolicyRefreshRequested;
        private bool _accessPolicyRefreshRunning;
        private bool _disposed;

        public event Action<AdvertisingServiceSnapshot> Changed;
        public event Action<AdvertisingShowResult> ShowCompleted;
        public event Action<AdvertisingImpression> ImpressionRecorded;
        public event Action<AdvertisingRevenue> RevenuePaid;

        public AdvertisingServiceSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return CreateSnapshotLocked();
                }
            }
        }

        public AdvertisingService(
            IAdvertisingGateway gateway,
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            IAdvertisingAccessPolicy accessPolicy)
            : this(
                gateway,
                placements,
                accessPolicy,
                new SystemAdvertisingClock())
        {
        }

        internal AdvertisingService(
            IAdvertisingGateway gateway,
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            IAdvertisingAccessPolicy accessPolicy,
            IAdvertisingClock clock)
        {
            _gateway = gateway
                ?? throw new ArgumentNullException(nameof(gateway));
            _accessPolicy = accessPolicy
                ?? throw new ArgumentNullException(nameof(accessPolicy));
            _clock = clock
                ?? throw new ArgumentNullException(nameof(clock));
            _placements = CopyPlacements(placements, out _placementById);
            _gatewaySnapshot = gateway.Current
                ?? AdvertisingGatewaySnapshot.Uninitialized();

            _gateway.Changed += HandleGatewayChanged;
            _gateway.ImpressionRecorded += HandleImpressionRecorded;
            _gateway.RevenuePaid += HandleRevenuePaid;

            if (_accessPolicy is IAdvertisingAccessPolicyChangeSource source)
            {
                source.Changed += HandleAccessPolicyChanged;
            }
        }

        public void Dispose()
        {
            AdvertisingServiceSnapshot snapshot;
            string requestId;
            string placementId;
            TaskCompletionSource<AdvertisingShowResult> showCompletion;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _state = AdvertisingServiceState.Disposed;
                requestId = _activeFullScreenRequestId;
                placementId = _activeFullScreenPlacementId;
                showCompletion = _activeShowCompletion;
                _activeFullScreenRequestId = null;
                _activeFullScreenPlacementId = null;
                _activeShowCompletion = null;
                _lastError = string.Empty;
                snapshot = CreateSnapshotLocked();
            }

            _gateway.Changed -= HandleGatewayChanged;
            _gateway.ImpressionRecorded -= HandleImpressionRecorded;
            _gateway.RevenuePaid -= HandleRevenuePaid;

            if (_accessPolicy is IAdvertisingAccessPolicyChangeSource source)
            {
                source.Changed -= HandleAccessPolicyChanged;
            }

            _lifetime.Cancel();

            if (showCompletion != null)
            {
                showCompletion.TrySetResult(
                    new AdvertisingShowResult(
                        requestId,
                        placementId,
                        AdvertisingShowStatus.Failed,
                        "Advertising service was disposed."));
            }

            _lifetime.Dispose();
            _accessPolicy.Dispose();
            InvokeSafely(Changed, snapshot);
        }

        private void HandleGatewayChanged(
            AdvertisingGatewaySnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            AdvertisingServiceSnapshot serviceSnapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _gatewaySnapshot = snapshot;

                if (_state == AdvertisingServiceState.Ready &&
                    (snapshot.IsDegraded || !snapshot.CanRequestAds))
                {
                    _state = AdvertisingServiceState.Degraded;
                }
                else if (_state == AdvertisingServiceState.Degraded &&
                         snapshot.IsInitialized &&
                         !snapshot.IsDegraded &&
                         snapshot.CanRequestAds)
                {
                    _state = AdvertisingServiceState.Ready;
                }

                _lastError = snapshot.LastError;
                serviceSnapshot = CreateSnapshotLocked();
            }

            NotifyChanged(serviceSnapshot);
        }

        private void HandleImpressionRecorded(AdvertisingImpression value)
        {
            if (IsKnownTelemetry(value?.PlacementId, value?.Format))
            {
                InvokeIfAlive(ImpressionRecorded, value);
            }
        }

        private void HandleRevenuePaid(AdvertisingRevenue value)
        {
            if (IsKnownTelemetry(value?.PlacementId, value?.Format))
            {
                InvokeIfAlive(RevenuePaid, value);
            }
        }

        private bool IsKnownTelemetry(
            string placementId,
            AdvertisingFormat? format)
        {
            return placementId != null &&
                   format.HasValue &&
                   _placementById.TryGetValue(
                       placementId,
                       out AdvertisingPlacementDefinition placement) &&
                   placement.Format == format.Value;
        }

        private AdvertisingServiceSnapshot CreateSnapshotLocked()
        {
            return new AdvertisingServiceSnapshot(
                _state,
                _gatewaySnapshot.ConsentStatus,
                _gatewaySnapshot.CanRequestAds,
                !string.IsNullOrEmpty(_activeFullScreenRequestId),
                _gatewaySnapshot.Placements,
                _lastError);
        }

        private AdvertisingPlacementDefinition RequirePlacement(
            string placementId)
        {
            string normalized = AdvertisingPlacementId.Require(placementId);

            if (!_placementById.TryGetValue(normalized, out var placement))
            {
                throw new ArgumentException(
                    $"Advertising placement '{normalized}' is not in the catalog.",
                    nameof(placementId));
            }

            return placement;
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(AdvertisingService));
                }
            }
        }

        private void NotifyChanged(AdvertisingServiceSnapshot snapshot)
        {
            InvokeIfAlive(Changed, snapshot);
        }

        private void NotifyShowCompleted(AdvertisingShowResult result)
        {
            InvokeIfAlive(ShowCompleted, result);
        }

        private void InvokeIfAlive<T>(Action<T> handlers, T value)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
            }

            InvokeSafely(handlers, value);
        }

        private static void InvokeSafely<T>(Action<T> handlers, T value)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Observers must not corrupt advertising ownership.
                }
            }
        }

        private static IReadOnlyList<AdvertisingPlacementDefinition>
            CopyPlacements(
                IReadOnlyList<AdvertisingPlacementDefinition> placements,
                out Dictionary<string, AdvertisingPlacementDefinition> byId)
        {
            if (placements == null || placements.Count == 0)
            {
                throw new ArgumentException(
                    "Advertising requires at least one placement.",
                    nameof(placements));
            }

            AdvertisingPlacementDefinition[] copy =
                new AdvertisingPlacementDefinition[placements.Count];
            byId = new Dictionary<string, AdvertisingPlacementDefinition>(
                StringComparer.Ordinal);

            for (int index = 0; index < placements.Count; index++)
            {
                AdvertisingPlacementDefinition placement = placements[index]
                    ?? throw new ArgumentException(
                        $"Advertising placement at index {index} is null.",
                        nameof(placements));

                if (!byId.TryAdd(placement.Id, placement))
                {
                    throw new ArgumentException(
                        $"Duplicate advertising placement id '{placement.Id}'.",
                        nameof(placements));
                }

                copy[index] = placement;
            }

            return Array.AsReadOnly(copy);
        }

        private static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task.ConfigureAwait(false);
                return;
            }

            var cancellation = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (task != await Task.WhenAny(task, cancellation.Task)
                        .ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }

        private static async Task<T> WaitForCallerAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken)
        {
            await WaitForCallerAsync((Task)task, cancellationToken)
                .ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }
    }
}
