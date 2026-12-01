using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService :
        IAdvertisingService,
        IAdvertisingProviderExtensionResolver,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IAdvertisingGateway _gateway;
        private readonly IAdvertisingAccessPolicy _accessPolicy;
        private readonly IAdvertisingPresentationGuard _presentationGuard;
        private readonly IAdvertisingConsentService _consent;
        private readonly IReadOnlyList<AdvertisingPlacementDefinition>
            _placements;
        private readonly Dictionary<string, AdvertisingPlacementDefinition>
            _placementById;
        private readonly Dictionary<string, int> _showCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _lastShowTimes =
            new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly HashSet<string> _removedPlacementIds =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly IAdvertisingClock _clock;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();

        private AdvertisingGatewaySnapshot _gatewaySnapshot;
        private AdvertisingConsentSnapshot _consentSnapshot;
        private AdvertisingServiceState _state =
            AdvertisingServiceState.Uninitialized;
        private string _lastError = string.Empty;
        private string _activeFullScreenRequestId;
        private string _activeFullScreenPlacementId;
        private TaskCompletionSource<AdvertisingShowResult>
            _activeShowCompletion;
        private TaskCompletionSource<bool> _initializationOwner;
        private readonly CancellationToken _lifetimeToken;
        private int _activeWorkers;
        private bool _cancellationFinished;
        private bool _displayRefreshRequested;
        private bool _displayRefreshRunning;
        private bool _disposed;

        public event Action<AdvertisingServiceSnapshot> Changed;
        public event Action<AdvertisingShowResult> ShowCompleted;
        public event Action<AdvertisingImpression> ImpressionRecorded;
        public event Action<AdvertisingClick> ClickRecorded;
        public event Action<AdvertisingRevenue> RevenuePaid;
        public event Action<AdvertisingFailure> FailureReported;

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
            IAdvertisingAccessPolicy accessPolicy,
            IAdvertisingPresentationGuard presentationGuard = null)
            : this(
                gateway,
                placements,
                accessPolicy,
                null,
                presentationGuard ??
                NoOpAdvertisingPresentationGuard.Instance,
                new SystemAdvertisingClock())
        {
        }

        public AdvertisingService(
            IAdvertisingGateway gateway,
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            IAdvertisingAccessPolicy accessPolicy,
            IAdvertisingConsentService consent,
            IAdvertisingPresentationGuard presentationGuard = null)
            : this(
                gateway,
                placements,
                accessPolicy,
                consent ?? throw new ArgumentNullException(nameof(consent)),
                presentationGuard ??
                NoOpAdvertisingPresentationGuard.Instance,
                new SystemAdvertisingClock())
        {
        }

        internal AdvertisingService(
            IAdvertisingGateway gateway,
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            IAdvertisingAccessPolicy accessPolicy,
            IAdvertisingConsentService consent,
            IAdvertisingPresentationGuard presentationGuard,
            IAdvertisingClock clock)
        {
            _gateway = gateway
                ?? throw new ArgumentNullException(nameof(gateway));
            _accessPolicy = accessPolicy
                ?? throw new ArgumentNullException(nameof(accessPolicy));
            _consent = consent;
            _presentationGuard = presentationGuard
                ?? throw new ArgumentNullException(nameof(presentationGuard));
            _clock = clock
                ?? throw new ArgumentNullException(nameof(clock));
            _lifetimeToken = _lifetime.Token;
            _placements = CopyPlacements(placements, out _placementById);
            _gatewaySnapshot = gateway.Current
                ?? AdvertisingGatewaySnapshot.Uninitialized();

            _gateway.Changed += HandleGatewayChanged;
            _gateway.ImpressionRecorded += HandleImpressionRecorded;
            _gateway.ClickRecorded += HandleClickRecorded;
            _gateway.RevenuePaid += HandleRevenuePaid;
            _gateway.FailureReported += HandleFailureReported;

            if (_consent != null)
            {
                _consent.Changed += HandleConsentChanged;
                _consentSnapshot = _consent.Current;
            }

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
                _initializationOwner?.TrySetCanceled();
                _initializationOwner = null;
                requestId = _activeFullScreenRequestId;
                placementId = _activeFullScreenPlacementId;
                showCompletion = _activeShowCompletion;
                _activeFullScreenRequestId = null;
                _activeFullScreenPlacementId = null;
                _activeShowCompletion = null;
                _lastError = string.Empty;
                snapshot = CreateSnapshotLocked();
            }

            var failures = new List<Exception>();
            TryCleanup(() => _gateway.Changed -= HandleGatewayChanged, failures);
            TryCleanup(() => _gateway.ImpressionRecorded -= HandleImpressionRecorded, failures);
            TryCleanup(() => _gateway.ClickRecorded -= HandleClickRecorded, failures);
            TryCleanup(() => _gateway.RevenuePaid -= HandleRevenuePaid, failures);
            TryCleanup(() => _gateway.FailureReported -= HandleFailureReported, failures);
            if (_consent != null)
            {
                TryCleanup(() => _consent.Changed -= HandleConsentChanged, failures);
            }

            if (_accessPolicy is IAdvertisingAccessPolicyChangeSource source)
            {
                TryCleanup(() => source.Changed -= HandleAccessPolicyChanged, failures);
            }

            TryCleanup(_lifetime.Cancel, failures);
            showCompletion?.TrySetResult(new AdvertisingShowResult(requestId, placementId,
                AdvertisingShowStatus.Failed, "Advertising service was disposed."));

            bool release;
            lock (_sync)
            {
                _cancellationFinished = true;
                release = _activeWorkers == 0;
            }

            if (release)
            {
                TryCleanup(_lifetime.Dispose, failures);
            }

            TryCleanup(_accessPolicy.Dispose, failures);
            InvokeSafely(Changed, snapshot);
            if (failures.Count > 0)
            {
                throw new AggregateException("Advertising service cleanup failed.", failures);
            }
        }

        private static void TryCleanup(Action action, List<Exception> failures)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private void BeginWorkerLocked()
        {
            ThrowIfDisposed();
            _activeWorkers++;
        }

        private void EndWorker()
        {
            bool release;
            lock (_sync)
            {
                _activeWorkers--;
                release = _activeWorkers == 0 && _cancellationFinished;
            }

            if (release)
            {
                _lifetime.Dispose();
            }
        }

        private CancellationTokenSource LinkOperation(CancellationToken cancellationToken)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                return CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeToken);
            }
        }

        public bool TryGetProviderExtension<T>(
            string providerKey,
            out T extension)
            where T : class
        {
            ThrowIfDisposed();

            if (_gateway is IAdvertisingProviderGateway identified &&
                string.Equals(
                    identified.ProviderKey,
                    providerKey?.Trim(),
                    StringComparison.Ordinal) &&
                _gateway is T direct)
            {
                extension = direct;
                return true;
            }

            if (_gateway is IAdvertisingProviderExtensionResolver resolver)
            {
                return resolver.TryGetProviderExtension(
                    providerKey,
                    out extension);
            }

            extension = null;
            return false;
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

                if (_state == AdvertisingServiceState.Ready ||
                    _state == AdvertisingServiceState.Degraded)
                {
                    UpdateOperationalStateLocked();
                }
                serviceSnapshot = CreateSnapshotLocked();
            }

            NotifyChanged(serviceSnapshot);
        }

        private void HandleConsentChanged(
            AdvertisingConsentSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            AdvertisingServiceSnapshot serviceSnapshot;
            bool shouldRefreshDisplays;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _consentSnapshot = snapshot;

                if (_state == AdvertisingServiceState.Ready ||
                    _state == AdvertisingServiceState.Degraded)
                {
                    UpdateOperationalStateLocked();
                }

                shouldRefreshDisplays = !CanRequestAdsLocked();
                serviceSnapshot = CreateSnapshotLocked();
            }

            NotifyChanged(serviceSnapshot);

            if (shouldRefreshDisplays)
            {
                RequestDisplayReconciliation();
            }
        }

        private void HandleImpressionRecorded(AdvertisingImpression value)
        {
            if (IsKnownTelemetry(
                    value?.PlacementId,
                    value?.FormatKey,
                    value?.Behavior))
            {
                InvokeIfAlive(ImpressionRecorded, value);
            }
        }

        private void HandleRevenuePaid(AdvertisingRevenue value)
        {
            if (IsKnownTelemetry(
                    value?.PlacementId,
                    value?.FormatKey,
                    value?.Behavior))
            {
                InvokeIfAlive(RevenuePaid, value);
            }
        }

        private void HandleClickRecorded(AdvertisingClick value)
        {
            if (IsKnownTelemetry(
                    value?.PlacementId,
                    value?.FormatKey,
                    value?.Behavior))
            {
                InvokeIfAlive(ClickRecorded, value);
            }
        }

        private void HandleFailureReported(AdvertisingFailure value)
        {
            if (value == null ||
                (value.PlacementId.Length > 0 &&
                 !_placementById.ContainsKey(value.PlacementId)))
            {
                return;
            }

            InvokeIfAlive(FailureReported, value);
        }

        private bool IsKnownTelemetry(
            string placementId,
            string formatKey,
            AdvertisingBehavior? behavior)
        {
            return placementId != null &&
                   formatKey != null &&
                   behavior.HasValue &&
                   _placementById.TryGetValue(
                       placementId,
                       out AdvertisingPlacementDefinition placement) &&
                   string.Equals(
                       placement.FormatKey,
                       formatKey,
                       StringComparison.Ordinal) &&
                   placement.Behavior == behavior.Value;
        }

        private AdvertisingServiceSnapshot CreateSnapshotLocked()
        {
            var placements =
                new AdvertisingPlacementSnapshot[_placements.Count];

            for (int index = 0; index < _placements.Count; index++)
            {
                AdvertisingPlacementDefinition definition =
                    _placements[index];
                AdvertisingPlacementSnapshot gatewayPlacement = null;

                for (int snapshotIndex = 0;
                     snapshotIndex < _gatewaySnapshot.Placements.Count;
                     snapshotIndex++)
                {
                    AdvertisingPlacementSnapshot candidate =
                        _gatewaySnapshot.Placements[snapshotIndex];

                    if (string.Equals(
                            candidate.Id,
                            definition.Id,
                            StringComparison.Ordinal))
                    {
                        gatewayPlacement = candidate;
                        break;
                    }
                }

                bool removed = _removedPlacementIds.Contains(definition.Id);
                AdvertisingAvailability availability = gatewayPlacement == null
                    ? AdvertisingAvailability.Unavailable
                    : gatewayPlacement.Availability;
                bool visible = gatewayPlacement != null &&
                               gatewayPlacement.IsVisible &&
                               !removed;
                AdvertisingUnavailableReason reason = removed
                    ? AdvertisingUnavailableReason.Removed
                    : ResolveUnavailableReasonLocked(availability);

                placements[index] = new AdvertisingPlacementSnapshot(
                    definition.Id,
                    definition.FormatKey,
                    definition.Behavior,
                    availability,
                    visible,
                    removed,
                    reason);
            }

            return new AdvertisingServiceSnapshot(
                _state,
                EffectiveConsentStatusLocked(),
                CanRequestAdsLocked(),
                !string.IsNullOrEmpty(_activeFullScreenRequestId),
                placements,
                _lastError);
        }

        private AdvertisingUnavailableReason ResolveUnavailableReasonLocked(
            AdvertisingAvailability availability)
        {
            if (!IsOperationalLocked())
            {
                return AdvertisingUnavailableReason.NotInitialized;
            }

            if (!CanRequestAdsLocked())
            {
                return AdvertisingUnavailableReason.ConsentBlocked;
            }

            return availability == AdvertisingAvailability.Unavailable
                ? AdvertisingUnavailableReason.ProviderUnavailable
                : availability == AdvertisingAvailability.Unknown ||
                  availability == AdvertisingAvailability.Loading
                    ? AdvertisingUnavailableReason.NotLoaded
                    : AdvertisingUnavailableReason.None;
        }

        private void UpdateOperationalStateLocked()
        {
            bool consentAllowsAdvertising = ConsentAllowsAdvertisingLocked();
            bool ready = _gatewaySnapshot.IsInitialized &&
                         !_gatewaySnapshot.IsDegraded &&
                         _gatewaySnapshot.CanRequestAds &&
                         consentAllowsAdvertising;

            _state = ready
                ? AdvertisingServiceState.Ready
                : AdvertisingServiceState.Degraded;
            _lastError = consentAllowsAdvertising
                ? _gatewaySnapshot.LastError
                : ResolveConsentErrorLocked();
        }

        private bool CanRequestAdsLocked()
        {
            return !_disposed && ConsentAllowsAdvertisingLocked() &&
                   _gatewaySnapshot.CanRequestAds;
        }

        private bool ConsentAllowsAdvertisingLocked()
        {
            return _consent == null ||
                   (_consentSnapshot != null &&
                    _consentSnapshot.CanInitializeAdvertising);
        }

        private AdvertisingConsentStatus EffectiveConsentStatusLocked()
        {
            return _consent == null
                ? _gatewaySnapshot.ConsentStatus
                : _consentSnapshot?.Status ??
                  AdvertisingConsentStatus.Unknown;
        }

        private string ResolveConsentErrorLocked()
        {
            if (!string.IsNullOrWhiteSpace(_consentSnapshot?.LastError))
            {
                return _consentSnapshot.LastError;
            }

            return "Advertising consent does not allow ad requests.";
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

            if (handlers == null)
            {
                return;
            }

            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }
                }

                try
                {
                    handler(value);
                }
                catch
                {
                    // Observers cannot interrupt owned operations.
                }
            }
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
