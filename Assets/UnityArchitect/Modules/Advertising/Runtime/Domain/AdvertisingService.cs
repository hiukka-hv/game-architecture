using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Threading;
using static UnityArchitect.Core.Async.SafeEventInvoker;
using static UnityArchitect.Core.Async.TaskCancellation;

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
        private const string PolicyFailureProviderKey = "advertising-policy";

        private readonly HashSet<string> _failedPolicyPlacementIds =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _removedPlacementIds =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly IAdvertisingClock _clock;
        private readonly IMainThreadDispatcher _dispatcher;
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
            IAdvertisingClock clock,
            IMainThreadDispatcher dispatcher = null)
        {
            _dispatcher = dispatcher;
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
            UnsubscribeSources(failures);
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

        private void UnsubscribeSources(List<Exception> failures)
        {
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

        public bool TryGetProviderExtension<T>(string providerKey, out T extension)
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
                return resolver.TryGetProviderExtension(providerKey, out extension);
            }

            extension = null;
            return false;
        }

        private AdvertisingPlacementDefinition RequirePlacement(string placementId)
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
                    throw new ObjectDisposedException(nameof(AdvertisingService));
                }
            }
        }

        private void NotifyChanged(AdvertisingServiceSnapshot snapshot)
        {
            // A queued notification carries the state at delivery, never an older one.
            RaiseOnMainThread(() => InvokeIfAlive(Changed, snapshot), () => InvokeIfAlive(Changed, Current));
        }

        private void NotifyShowCompleted(AdvertisingShowResult result)
        {
            Action raise = () => InvokeIfAlive(ShowCompleted, result);
            RaiseOnMainThread(raise, raise);
        }

        private void RaiseOnMainThread(Action raiseNow, Action raiseQueued)
        {
            if (_dispatcher == null || _dispatcher.IsMainThread || !_dispatcher.TryPost(raiseQueued))
            {
                raiseNow();
            }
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

            InvokeSafely(handlers, value, IsDisposed);
        }

        private bool IsDisposed()
        {
            lock (_sync)
            {
                return _disposed;
            }
        }

        private static IReadOnlyList<AdvertisingPlacementDefinition>
            CopyPlacements(
                IReadOnlyList<AdvertisingPlacementDefinition> placements,
                out Dictionary<string, AdvertisingPlacementDefinition> byId)
        {
            if (placements == null || placements.Count == 0)
            {
                throw new ArgumentException("Advertising requires at least one placement.", nameof(placements));
            }

            AdvertisingPlacementDefinition[] copy =
                new AdvertisingPlacementDefinition[placements.Count];
            byId = new Dictionary<string, AdvertisingPlacementDefinition>(StringComparer.Ordinal);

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
    }
}
