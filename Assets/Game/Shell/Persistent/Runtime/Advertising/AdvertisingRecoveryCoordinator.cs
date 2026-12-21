using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;

namespace Game.Persistent
{
    /// <summary>
    /// Retries advertising startup after it failed or ended unable to request ads, for example on an offline
    /// launch, and reloads automatic placements whose provider gave up retrying.
    /// </summary>
    /// <remarks>
    /// Startup initializes advertising once and only logs a failure. This
    /// coordinator retries when the connection comes back or the app returns
    /// to the foreground while online, at most once per
    /// <see cref="MinimumRetryIntervalSeconds"/>. The AppLovin runtime never
    /// calls the native SDK initializer twice, and the service refreshes a
    /// degraded consent state, so a retry only re-reads state the SDK already
    /// owns.
    /// </remarks>
    internal sealed class AdvertisingRecoveryCoordinator : ISceneServiceLifetime
    {
        internal const double MinimumRetryIntervalSeconds = 30d;

        private readonly object _sync = new object();
        private readonly Func<AdvertisingServiceState> _state;
        private readonly Func<bool> _canRequestAds;
        private readonly Func<CancellationToken, Task> _initialize;
        private readonly Func<CancellationToken, Task> _reloadUnavailable;
        private readonly Func<bool> _hasUnavailable;
        private readonly IConnectivityGate _connectivity;
        private readonly IUnityLifecycle _lifecycle;
        private readonly Func<double> _now;
        private readonly ILogService _log;

        private CancellationTokenSource _lifetime;
        private Task _retry;
        private bool _wasOnline;
        private bool _hasConnectivityState;
        private double _lastAttempt = double.NegativeInfinity;

        public AdvertisingRecoveryCoordinator(
            IAdvertisingService advertising,
            IAdvertisingCatalog catalog,
            IConnectivityGate connectivity,
            IUnityLifecycle lifecycle,
            ILogService logging)
            : this(
                () => RequireService(advertising).Current.State,
                () => RequireService(advertising).Current.CanRequestAds,
                cancellationToken => RequireService(advertising)
                    .InitializeAsync(cancellationToken),
                () => FindUnavailable(advertising, catalog).Count > 0,
                cancellationToken => ReloadAsync(advertising, catalog, cancellationToken),
                connectivity,
                lifecycle,
                () => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency,
                logging)
        {
        }

        internal AdvertisingRecoveryCoordinator(
            Func<AdvertisingServiceState> state,
            Func<bool> canRequestAds,
            Func<CancellationToken, Task> initialize,
            Func<bool> hasUnavailable,
            Func<CancellationToken, Task> reloadUnavailable,
            IConnectivityGate connectivity,
            IUnityLifecycle lifecycle,
            Func<double> now,
            ILogService logging)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _canRequestAds = canRequestAds ?? throw new ArgumentNullException(nameof(canRequestAds));
            _initialize = initialize ?? throw new ArgumentNullException(nameof(initialize));
            _hasUnavailable = hasUnavailable ?? throw new ArgumentNullException(nameof(hasUnavailable));
            _reloadUnavailable = reloadUnavailable ?? throw new ArgumentNullException(nameof(reloadUnavailable));
            _connectivity = connectivity ?? throw new ArgumentNullException(nameof(connectivity));
            _lifecycle = lifecycle;
            _now = now ?? throw new ArgumentNullException(nameof(now));
            _log = (logging ?? throw new ArgumentNullException(nameof(logging)))
                .For<AdvertisingRecoveryCoordinator>();
        }

        private static IAdvertisingService RequireService(
            IAdvertisingService advertising) =>
            advertising ?? throw new ArgumentNullException(nameof(advertising));

        internal static List<string> FindUnavailable(IAdvertisingService advertising, IAdvertisingCatalog catalog)
        {
            AdvertisingServiceSnapshot current = RequireService(advertising).Current;
            var result = new List<string>();
            foreach (AdvertisingPlacementDefinition placement in catalog.Placements)
            {
                if (placement.AutoPreload &&
                    current.TryGetPlacement(placement.Id, out AdvertisingPlacementSnapshot snapshot) &&
                    !snapshot.IsRemoved &&
                    snapshot.Availability == AdvertisingAvailability.Unavailable)
                {
                    result.Add(placement.Id);
                }
            }

            return result;
        }

        private static async Task ReloadAsync(
            IAdvertisingService advertising,
            IAdvertisingCatalog catalog,
            CancellationToken cancellationToken)
        {
            foreach (string placementId in FindUnavailable(advertising, catalog))
            {
                await advertising.PreloadAsync(placementId, cancellationToken);
            }
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_lifetime != null)
            {
                return UniTask.CompletedTask;
            }

            _lifetime = new CancellationTokenSource();
            ObserveConnectivity(_connectivity.Current);
            _connectivity.Changed += OnConnectivityChanged;
            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged += OnPauseChanged;
            }

            return UniTask.CompletedTask;
        }

        public async UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource lifetime = _lifetime;
            if (lifetime == null)
            {
                return;
            }

            _connectivity.Changed -= OnConnectivityChanged;
            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged -= OnPauseChanged;
            }

            Task retry;
            lock (_sync)
            {
                _lifetime = null;
                retry = _retry;
            }

            lifetime.Cancel();
            if (retry != null)
            {
                try
                {
                    await retry;
                }
                catch (OperationCanceledException)
                {
                }
            }

            lifetime.Dispose();
        }

        internal void OnResumed()
        {
            bool online;
            lock (_sync)
            {
                online = _wasOnline;
            }

            if (online)
            {
                TryRetry();
            }
        }

        private void OnPauseChanged(bool paused)
        {
            if (!paused)
            {
                OnResumed();
            }
        }

        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            if (ObserveConnectivity(snapshot))
            {
                TryRetry();
            }
        }

        // Returns true on a transition to online; Unknown and Checking are
        // ignored so a re-probe does not count as a reconnect.
        private bool ObserveConnectivity(ConnectivitySnapshot snapshot)
        {
            if (snapshot.State == ConnectivityState.Unknown ||
                snapshot.State == ConnectivityState.Checking)
            {
                return false;
            }

            lock (_sync)
            {
                bool becameOnline = snapshot.IsOnline &&
                    _hasConnectivityState &&
                    !_wasOnline;
                _hasConnectivityState = true;
                _wasOnline = snapshot.IsOnline;
                return becameOnline;
            }
        }

        private void TryRetry()
        {
            AdvertisingServiceState state = _state();
            bool isDegraded = state == AdvertisingServiceState.Degraded;
            bool needsInitialize = state == AdvertisingServiceState.Failed || (isDegraded && !_canRequestAds());
            bool isRunning = state == AdvertisingServiceState.Ready || isDegraded;
            if (!needsInitialize && !(isRunning && _hasUnavailable()))
            {
                return;
            }

            CancellationToken token;
            lock (_sync)
            {
                double now = _now();
                if (_lifetime == null ||
                    _retry != null ||
                    now - _lastAttempt < MinimumRetryIntervalSeconds)
                {
                    return;
                }

                _lastAttempt = now;
                token = _lifetime.Token;
                _retry = RetryAsync(needsInitialize, token);
            }
        }

        private async Task RetryAsync(bool initialize, CancellationToken cancellationToken)
        {
            await Task.Yield();
            try
            {
                if (initialize)
                {
                    await _initialize(cancellationToken);
                    if (_canRequestAds())
                    {
                        _log.Information("Advertising recovered after a failed start.");
                    }
                    else
                    {
                        _log.Warning("Advertising still cannot request ads; it will retry on the next reconnect or resume.");
                    }
                }
                else
                {
                    await _reloadUnavailable(cancellationToken);
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _log.Warning(
                    "Advertising is still unavailable; it will retry on the next reconnect or resume.",
                    exception);
            }
            finally
            {
                lock (_sync)
                {
                    _retry = null;
                }
            }
        }
    }
}
