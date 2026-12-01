using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingGatewayRoute
    {
        public IAdvertisingGateway Gateway { get; }
        public IReadOnlyList<AdvertisingPlacementDefinition> Placements { get; }

        public AdvertisingGatewayRoute(
            IAdvertisingGateway gateway,
            IReadOnlyList<AdvertisingPlacementDefinition> placements)
        {
            Gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));

            if (placements == null || placements.Count == 0)
            {
                throw new ArgumentException(
                    "An advertising gateway route requires at least one placement.",
                    nameof(placements));
            }

            var copy = new AdvertisingPlacementDefinition[placements.Count];

            for (int index = 0; index < placements.Count; index++)
            {
                copy[index] = placements[index]
                    ?? throw new ArgumentException(
                        $"Advertising gateway route placement at index {index} is missing.",
                        nameof(placements));
            }

            Placements = Array.AsReadOnly(copy);
        }
    }

    public sealed class AdvertisingGatewayRouter :
        IAdvertisingGateway,
        IAdvertisingNativeOverlayGateway,
        IAdvertisingProviderExtensionResolver
    {
        private sealed class RouteState
        {
            public AdvertisingGatewayRoute Route { get; }
            public AdvertisingGatewaySnapshot Snapshot { get; set; }
            public Action<AdvertisingGatewaySnapshot> ChangedHandler { get; set; }
            public Action<AdvertisingImpression> ImpressionHandler { get; set; }
            public Action<AdvertisingClick> ClickHandler { get; set; }
            public Action<AdvertisingRevenue> RevenueHandler { get; set; }
            public Action<AdvertisingFailure> FailureHandler { get; set; }

            public RouteState(AdvertisingGatewayRoute route)
            {
                Route = route;
                Snapshot = route.Gateway.Current ??
                    AdvertisingGatewaySnapshot.Uninitialized();
            }
        }

        private readonly object _sync = new object();
        private readonly RouteState[] _routes;
        private readonly Dictionary<string, RouteState> _routeByPlacementId;
        private readonly List<Action> _unsubscribeActions = new List<Action>();
        private AdvertisingGatewaySnapshot _current;
        private bool _disposed;

        public event Action<AdvertisingGatewaySnapshot> Changed;
        public event Action<AdvertisingImpression> ImpressionRecorded;
        public event Action<AdvertisingClick> ClickRecorded;
        public event Action<AdvertisingRevenue> RevenuePaid;
        public event Action<AdvertisingFailure> FailureReported;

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

        public AdvertisingGatewayRouter(
            IReadOnlyList<AdvertisingGatewayRoute> routes)
        {
            if (routes == null || routes.Count == 0)
            {
                throw new ArgumentException(
                    "Advertising requires at least one provider route.",
                    nameof(routes));
            }

            _routes = new RouteState[routes.Count];
            _routeByPlacementId = new Dictionary<string, RouteState>(
                StringComparer.Ordinal);
            var gateways = new HashSet<IAdvertisingGateway>();

            for (int routeIndex = 0; routeIndex < routes.Count; routeIndex++)
            {
                AdvertisingGatewayRoute route = routes[routeIndex]
                    ?? throw new ArgumentException(
                        $"Advertising gateway route at index {routeIndex} is missing.",
                        nameof(routes));

                if (!gateways.Add(route.Gateway))
                {
                    throw new ArgumentException(
                        "An advertising gateway instance cannot own multiple routes.",
                        nameof(routes));
                }

                var state = new RouteState(route);
                _routes[routeIndex] = state;

                for (int placementIndex = 0;
                     placementIndex < route.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementDefinition placement =
                        route.Placements[placementIndex];

                    if (!_routeByPlacementId.TryAdd(placement.Id, state))
                    {
                        throw new ArgumentException(
                            $"Advertising placement '{placement.Id}' is routed more than once.",
                            nameof(routes));
                    }
                }

                state.ChangedHandler = snapshot =>
                    HandleGatewayChanged(state, snapshot);
                state.ImpressionHandler = value =>
                    HandleImpression(state, value);
                state.ClickHandler = value =>
                    HandleClick(state, value);
                state.RevenueHandler = value =>
                    HandleRevenue(state, value);
                state.FailureHandler = value =>
                    HandleFailure(state, value);
            }

            _current = CreateSnapshotLocked();

            try
            {
                foreach (RouteState state in _routes)
                {
                    Subscribe(state);
                }
            }
            catch (Exception constructionFailure)
            {
                lock (_sync)
                {
                    _disposed = true;
                }

                List<Exception> failures = new List<Exception>();
                Unsubscribe(failures);

                if (failures.Count > 0)
                {
                    failures.Insert(0, constructionFailure);
                    throw new AggregateException(
                        "Advertising router construction and subscription rollback failed.", failures);
                }

                throw;
            }
        }

        public async Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            ValidatePlacements(placements);

            var tasks = new Task<Exception>[_routes.Length];

            for (int index = 0; index < _routes.Length; index++)
            {
                tasks[index] = InitializeRouteAsync(
                    _routes[index],
                    cancellationToken);
            }

            Exception[] failures = await Task.WhenAll(tasks)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var refreshedSnapshots =
                new AdvertisingGatewaySnapshot[_routes.Length];

            for (int index = 0; index < _routes.Length; index++)
            {
                refreshedSnapshots[index] =
                    _routes[index].Route.Gateway.Current ??
                    AdvertisingGatewaySnapshot.Uninitialized();
            }

            AdvertisingGatewaySnapshot snapshot;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();

                for (int index = 0; index < _routes.Length; index++)
                {
                    _routes[index].Snapshot = refreshedSnapshots[index];
                }

                _current = CreateSnapshotLocked();
                snapshot = _current;
            }

            NotifyChanged(snapshot);

            if (snapshot.IsInitialized)
            {
                return;
            }

            var errors = new List<Exception>();

            for (int index = 0; index < failures.Length; index++)
            {
                if (failures[index] != null)
                {
                    errors.Add(failures[index]);
                }
            }

            throw errors.Count == 1
                ? errors[0]
                : new AggregateException(
                    "No advertising provider initialized successfully.",
                    errors);
        }

        public Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            return RequireRoute(placementId).Route.Gateway.PreloadAsync(
                placementId,
                cancellationToken);
        }

        public Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return RequireRoute(request.PlacementId).Route.Gateway.ShowAsync(
                request,
                cancellationToken);
        }

        public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            return RequireRoute(placementId).Route.Gateway.SetDisplayVisibleAsync(
                placementId,
                visible,
                cancellationToken);
        }

        public Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            return RequireRoute(placementId).Route.Gateway
                .DestroyDisplayAsync(
                    placementId,
                    cancellationToken);
        }

        public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            RouteState route = RequireRoute(request.PlacementId);

            if (!(route.Route.Gateway is
                    IAdvertisingNativeOverlayGateway nativeGateway))
            {
                return Task.FromResult(
                    new AdvertisingOperationResult(
                        request.PlacementId,
                        AdvertisingOperationStatus.Failed,
                        "The routed advertising provider does not implement Native overlay layout."));
            }

            return nativeGateway.UpdateNativeOverlayAsync(
                request,
                cancellationToken);
        }

        public bool TryGetProviderExtension<T>(
            string providerKey,
            out T extension)
            where T : class
        {
            string normalized = RequireProviderKey(providerKey);

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                for (int index = 0; index < _routes.Length; index++)
                {
                    IAdvertisingGateway gateway =
                        _routes[index].Route.Gateway;

                    if (gateway is IAdvertisingProviderGateway identified &&
                        string.Equals(
                            identified.ProviderKey,
                            normalized,
                            StringComparison.Ordinal) &&
                        gateway is T typed)
                    {
                        extension = typed;
                        return true;
                    }
                }
            }

            extension = null;
            return false;
        }

        public void Dispose()
        {
            RouteState[] routes;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                routes = _routes;
                _current = AdvertisingGatewaySnapshot.Uninitialized();
            }

            List<Exception> failures = new List<Exception>();
            Unsubscribe(failures);

            foreach (RouteState state in routes)
            {
                TryCleanup(state.Route.Gateway.Dispose, failures);
            }

            if (failures.Count > 0)
            {
                throw new AggregateException("Advertising router cleanup failed.", failures);
            }
        }

        private void Subscribe(RouteState state)
        {
            IAdvertisingGateway gateway = state.Route.Gateway;

            // Record each attempt before invoking provider code: an add accessor can attach then throw.
            _unsubscribeActions.Add(() => gateway.Changed -= state.ChangedHandler);
            gateway.Changed += state.ChangedHandler;
            _unsubscribeActions.Add(() => gateway.ImpressionRecorded -= state.ImpressionHandler);
            gateway.ImpressionRecorded += state.ImpressionHandler;
            _unsubscribeActions.Add(() => gateway.ClickRecorded -= state.ClickHandler);
            gateway.ClickRecorded += state.ClickHandler;
            _unsubscribeActions.Add(() => gateway.RevenuePaid -= state.RevenueHandler);
            gateway.RevenuePaid += state.RevenueHandler;
            _unsubscribeActions.Add(() => gateway.FailureReported -= state.FailureHandler);
            gateway.FailureReported += state.FailureHandler;
        }

        private void Unsubscribe(List<Exception> failures)
        {
            for (int index = _unsubscribeActions.Count - 1; index >= 0; index--)
            {
                TryCleanup(_unsubscribeActions[index], failures);
            }

            _unsubscribeActions.Clear();
        }

        private static void TryCleanup(Action cleanup, List<Exception> failures)
        {
            try
            {
                cleanup();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private static async Task<Exception> InitializeRouteAsync(
            RouteState state,
            CancellationToken cancellationToken)
        {
            try
            {
                await state.Route.Gateway.InitializeAsync(
                        state.Route.Placements,
                        cancellationToken)
                    .ConfigureAwait(false);
                return null;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private void HandleGatewayChanged(
            RouteState state,
            AdvertisingGatewaySnapshot snapshot)
        {
            AdvertisingGatewaySnapshot current = snapshot ??
                state.Route.Gateway.Current ??
                AdvertisingGatewaySnapshot.Uninitialized();
            AdvertisingGatewaySnapshot combined;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                state.Snapshot = current;
                _current = CreateSnapshotLocked();
                combined = _current;
            }

            NotifyChanged(combined);
        }

        private void HandleImpression(
            RouteState state,
            AdvertisingImpression value)
        {
            if (value != null && Owns(state, value.PlacementId))
            {
                InvokeSafely(ImpressionRecorded, value);
            }
        }

        private void HandleRevenue(
            RouteState state,
            AdvertisingRevenue value)
        {
            if (value != null && Owns(state, value.PlacementId))
            {
                InvokeSafely(RevenuePaid, value);
            }
        }

        private void HandleClick(
            RouteState state,
            AdvertisingClick value)
        {
            if (value != null && Owns(state, value.PlacementId))
            {
                InvokeSafely(ClickRecorded, value);
            }
        }

        private void HandleFailure(
            RouteState state,
            AdvertisingFailure value)
        {
            if (value != null &&
                ((value.PlacementId.Length == 0 && IsAlive()) ||
                 Owns(state, value.PlacementId)))
            {
                InvokeSafely(FailureReported, value);
            }
        }

        private bool IsAlive()
        {
            lock (_sync)
            {
                return !_disposed;
            }
        }

        private bool Owns(RouteState state, string placementId)
        {
            lock (_sync)
            {
                return !_disposed &&
                       placementId != null &&
                       _routeByPlacementId.TryGetValue(
                           placementId,
                           out RouteState owner) &&
                       ReferenceEquals(owner, state);
            }
        }

        private AdvertisingGatewaySnapshot CreateSnapshotLocked()
        {
            bool anyInitialized = false;
            bool anyCanRequest = false;
            bool degraded = false;
            AdvertisingConsentStatus consent =
                AdvertisingConsentStatus.NotRequired;
            var placements = new List<AdvertisingPlacementSnapshot>(
                _routeByPlacementId.Count);
            var errors = new List<string>();

            for (int routeIndex = 0;
                 routeIndex < _routes.Length;
                 routeIndex++)
            {
                RouteState state = _routes[routeIndex];
                AdvertisingGatewaySnapshot snapshot = state.Snapshot;
                anyInitialized |= snapshot.IsInitialized;
                anyCanRequest |= snapshot.CanRequestAds;
                degraded |= snapshot.IsDegraded || !snapshot.IsInitialized;
                consent = MergeConsent(consent, snapshot.ConsentStatus);

                if (!string.IsNullOrWhiteSpace(snapshot.LastError))
                {
                    errors.Add(snapshot.LastError);
                }

                for (int placementIndex = 0;
                     placementIndex < state.Route.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementDefinition definition =
                        state.Route.Placements[placementIndex];
                    AdvertisingPlacementSnapshot placementSnapshot = null;

                    for (int snapshotIndex = 0;
                         snapshotIndex < snapshot.Placements.Count;
                         snapshotIndex++)
                    {
                        AdvertisingPlacementSnapshot candidate =
                            snapshot.Placements[snapshotIndex];

                        if (string.Equals(
                                candidate.Id,
                                definition.Id,
                                StringComparison.Ordinal))
                        {
                            placementSnapshot = candidate;
                            break;
                        }
                    }

                    placements.Add(
                        placementSnapshot ??
                        new AdvertisingPlacementSnapshot(
                            definition.Id,
                            definition.Format,
                            AdvertisingAvailability.Unavailable,
                            false));
                }
            }

            return new AdvertisingGatewaySnapshot(
                anyInitialized,
                degraded,
                consent,
                anyCanRequest,
                placements,
                string.Join(" | ", errors));
        }

        private static AdvertisingConsentStatus MergeConsent(
            AdvertisingConsentStatus current,
            AdvertisingConsentStatus next)
        {
            return ConsentPriority(next) > ConsentPriority(current)
                ? next
                : current;
        }

        private static int ConsentPriority(AdvertisingConsentStatus status)
        {
            switch (status)
            {
                case AdvertisingConsentStatus.Required:
                    return 6;
                case AdvertisingConsentStatus.Unknown:
                    return 5;
                case AdvertisingConsentStatus.Unavailable:
                    return 4;
                case AdvertisingConsentStatus.Denied:
                    return 3;
                case AdvertisingConsentStatus.Obtained:
                    return 2;
                default:
                    return 1;
            }
        }

        private void ValidatePlacements(
            IReadOnlyList<AdvertisingPlacementDefinition> placements)
        {
            if (placements == null ||
                placements.Count != _routeByPlacementId.Count)
            {
                throw new ArgumentException(
                    "Advertising router placement set does not match its routes.",
                    nameof(placements));
            }

            for (int index = 0; index < placements.Count; index++)
            {
                AdvertisingPlacementDefinition placement = placements[index]
                    ?? throw new ArgumentException(
                        $"Advertising placement at index {index} is missing.",
                        nameof(placements));

                if (!_routeByPlacementId.ContainsKey(placement.Id))
                {
                    throw new ArgumentException(
                        $"Advertising placement '{placement.Id}' has no provider route.",
                        nameof(placements));
                }
            }
        }

        private RouteState RequireRoute(string placementId)
        {
            string normalized = AdvertisingPlacementId.Require(placementId);

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (_routeByPlacementId.TryGetValue(
                        normalized,
                        out RouteState route))
                {
                    return route;
                }
            }

            throw new ArgumentException(
                $"Advertising placement '{normalized}' has no provider route.",
                nameof(placementId));
        }

        private static string RequireProviderKey(string providerKey)
        {
            if (string.IsNullOrWhiteSpace(providerKey))
            {
                throw new ArgumentException(
                    "Advertising provider key cannot be empty.",
                    nameof(providerKey));
            }

            return providerKey.Trim();
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
            }
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(AdvertisingGatewayRouter));
            }
        }

        private void NotifyChanged(AdvertisingGatewaySnapshot snapshot)
        {
            if (IsAlive())
            {
                InvokeSafely(Changed, snapshot);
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
                    // Provider events must not corrupt router ownership.
                }
            }
        }
    }
}
