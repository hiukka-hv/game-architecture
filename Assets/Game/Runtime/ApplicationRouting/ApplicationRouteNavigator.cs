using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;

namespace Game.ApplicationRouting
{
    internal sealed class ApplicationRouteNavigator :
        IApplicationRouteNavigator,
        IApplicationRouteRestart,
        IApplicationRouteStartup,
        IApplicationShutdownHandler,
        IUnityApplicationShutdownPreparation,
        IShutdownCleanupState,
        IDisposable
    {
        private readonly ApplicationRoutingConfig _config;
        private readonly ISceneService _scenes;
        private readonly ITransitionService _transitions;
        private readonly TransitionConfig _transitionConfig;
        private readonly IInputService _input;
        private readonly IGameClock _gameClock;
        private readonly ILoadingFlow _loading;
        private readonly ILogService _logging;
        private readonly IApplicationRouteContributor[] _contributors;
        private readonly IUnityAssetMemory _assetMemory;
        private readonly Dictionary<ApplicationRoute, RouteState> _states =
            new Dictionary<ApplicationRoute, RouteState>();
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly object _lifecycleLock = new object();
        private readonly List<Exception> _cleanupFailures = new List<Exception>();

        private bool _initialRouteHandoffCompleted;
        private ExceptionDispatchInfo _initialRouteHandoffFailure;
        private Task _shutdownTask;
        private Task _shutdownPreparationTask;
        private int _pendingOperationCount;
        private TaskCompletionSource<bool> _operationsDrained;
        private volatile bool _hasPendingCleanup;
        private bool _shutdownCancellationIssued;
        private bool _isNavigating;
        private bool _disposed;
        private ApplicationRoute[] _restartRoutes;
        private GameScene _restartLoadingScene;
        private Func<CancellationToken, UniTask> _replaceSession;
        private IInputSuspensionHandle _restartInput;
        private IGamePauseHandle _restartPause;

        public ApplicationRoute CurrentRoute { get; private set; }

        public bool IsNavigating => _isNavigating;
        public bool IsRestartPending => _restartRoutes != null;

        public bool HasPendingCleanup => _hasPendingCleanup;

        public ApplicationRoute InitialRoute => _config.InitialRoute;

        public ApplicationRouteNavigator(
            ApplicationRoutingConfig config,
            ISceneService scenes,
            ITransitionService transitions,
            TransitionConfig transitionConfig,
            IInputService input,
            ILoadingFlow loading,
            IReadOnlyList<IApplicationRouteContributor> contributors,
            ILogService logging,
            IGameClock gameClock,
            IUnityAssetMemory assetMemory = null)
        {
            _assetMemory = assetMemory;
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _scenes = scenes
                ?? throw new ArgumentNullException(nameof(scenes));
            _transitions = transitions
                ?? throw new ArgumentNullException(nameof(transitions));
            _transitionConfig = transitionConfig
                ?? throw new ArgumentNullException(nameof(transitionConfig));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _gameClock = gameClock ?? throw new ArgumentNullException(nameof(gameClock));
            _loading = loading
                ?? throw new ArgumentNullException(nameof(loading));
            _logging = logging
                ?.For<ApplicationRouteNavigator>()
                ?? throw new ArgumentNullException(nameof(logging));
            _contributors = CopyAndSortContributors(contributors);

            _config.Validate();
        }

        public UniTask LoadInitialRouteAsync(IProgress<float> progress, CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveAsync(token => LoadRouteStateAsync(InitialRoute, progress, token), cancellationToken);
        }

        public UniTask PrepareInitialRouteAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveAsync(token => PrepareRouteStateAsync(InitialRoute, token), cancellationToken);
        }

        public UniTask EnterInitialRouteAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveAsync(EnterInitialRouteCoreAsync, cancellationToken);
        }

        public UniTask NavigateAsync(ApplicationRoute targetRoute, CancellationToken cancellationToken = default)
        {
            return ExecuteTrackedAsync(async token =>
            {
                RequireInitialHandoff();
                ApplicationRoute registeredRoute = ResolveRegisteredRoute(targetRoute);
                RequireNoPendingRestart();
                ThrowIfRouteIsReleasing(registeredRoute);

                if (CurrentRoute == null)
                {
                    throw new InvalidOperationException("Application routing has no active route. Startup must enter the initial route before navigation.");
                }

                if (ReferenceEquals(CurrentRoute, registeredRoute))
                {
                    return;
                }

                _isNavigating = true;
                try
                {
                    using (IInputSuspensionHandle suspension = _input.AcquireSuspension())
                    {
                        token.ThrowIfCancellationRequested();
                        await NavigateCoreAsync(registeredRoute, token);
                    }
                }
                finally
                {
                    _isNavigating = IsRestartPending;
                }
            }, cancellationToken);
        }

        public UniTask RestartAsync(Func<CancellationToken, UniTask> prepare, Func<CancellationToken, UniTask> replaceSession,
            CancellationToken cancellationToken = default)
        {
            if (prepare == null || replaceSession == null)
            {
                throw new ArgumentNullException(prepare == null ? nameof(prepare) : nameof(replaceSession));
            }

            return ExecuteTrackedAsync(token => RestartCoreAsync(prepare, replaceSession, token), cancellationToken);
        }

        private async UniTask RestartCoreAsync(Func<CancellationToken, UniTask> prepare, Func<CancellationToken, UniTask> replaceSession,
            CancellationToken cancellationToken)
        {
            RequireInitialHandoff();
            RequireNoPendingRestart();
            ApplicationRoute previous = CurrentRoute;
            if (previous == null)
            {
                throw new InvalidOperationException("Enter the initial route before loading progress.");
            }

            GameScene loadingScene = null;
            bool enteredLoading = false;
            try
            {
                _restartInput = _input.AcquireSuspension();
                _restartPause = _gameClock.AcquirePause();
                _isNavigating = true;
                cancellationToken.ThrowIfCancellationRequested();
                loadingScene = _config.ResolveNavigationLoadingScene(previous, InitialRoute) ?? _config.StartupLoadingScene;
                enteredLoading = true;
                await EnterNavigationLoadingOwnerAsync(previous, loadingScene, InitialRoute.LoadingMessageKey, null, cancellationToken);
                await _loading.RunAsync(prepare, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                List<ApplicationRoute> routes = new List<ApplicationRoute>(_states.Keys);
                if (!routes.Contains(InitialRoute))
                {
                    routes.Add(InitialRoute);
                }

                _restartRoutes = routes.ToArray();
                _restartLoadingScene = loadingScene;
                _replaceSession = replaceSession;
                await ContinueRestartAsync();
            }
            catch (Exception restartFailure)
            {
                if (!IsRestartPending && enteredLoading && !_shutdownSource.IsCancellationRequested)
                {
                    try
                    {
                        await RestoreRouteOwnerAsync(previous, loadingScene, true);
                    }
                    catch (Exception recoveryFailure)
                    {
                        throw new AggregateException("Route restart and source recovery both failed.", restartFailure, recoveryFailure);
                    }
                }

                throw;
            }
            finally
            {
                if (!IsRestartPending)
                {
                    ReleaseRestartInput();
                }
            }
        }

        public UniTask RetryRestartAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteTrackedAsync(async token =>
            {
                RequireInitialHandoff();
                if (!IsRestartPending)
                {
                    throw new InvalidOperationException("No route restart requires recovery.");
                }

                try
                {
                    token.ThrowIfCancellationRequested();
                    await ContinueRestartAsync();
                }
                finally
                {
                    if (!IsRestartPending)
                    {
                        ReleaseRestartInput();
                    }
                }
            }, cancellationToken);
        }

        private void RequireInitialHandoff()
        {
            _initialRouteHandoffFailure?.Throw();
            if (!_initialRouteHandoffCompleted)
            {
                throw new InvalidOperationException("Application routing requires a completed initial route handoff.");
            }
        }

        private async UniTask ContinueRestartAsync()
        {
            CancellationToken token = _shutdownSource.Token;
            token.ThrowIfCancellationRequested();
            _isNavigating = true;
            if (!_scenes.IsEntered(_restartLoadingScene.Id))
            {
                await _scenes.SetAsActiveSceneAsync(_restartLoadingScene.Id, token);
            }
            CurrentRoute = null;
            foreach (ApplicationRoute route in _restartRoutes)
            {
                List<Exception> failures = await ReleaseRouteStateSafelyAsync(route, true, true);
                if (failures.Count != 0 || _scenes.IsLoaded(route.Scene.Id))
                {
                    throw new InvalidOperationException(
                        "Route release is incomplete. Loading remains active; retry recovery before entering gameplay.");
                }
            }
            token.ThrowIfCancellationRequested();
            if (_replaceSession != null)
            {
                await _replaceSession(token);
                _replaceSession = null;
            }
            await LoadRouteStateAsync(InitialRoute,
                new RouteSceneLoadingProgress(_config, _loading, InitialRoute.LoadingMessageKey), token);
            await _transitions.CoverAsync(_transitionConfig.CoverDuration, token);
            await PrepareRouteStateAsync(InitialRoute, token);
            await _scenes.SetAsActiveSceneAsync(InitialRoute.Scene.Id, token);
            await UnloadNavigationLoadingOwnerSafelyAsync(_restartLoadingScene);
            if (_scenes.IsLoaded(_restartLoadingScene.Id))
            {
                throw new InvalidOperationException("Loading scene cleanup is incomplete; retry recovery.");
            }
            _loading.ReportProgress(1f, InitialRoute.LoadingMessageKey);
            CurrentRoute = InitialRoute;
            await RevealOrRestoreImmediateAsync();
            _restartRoutes = null;
            _restartLoadingScene = null;
        }

        private void RequireNoPendingRestart()
        {
            if (IsRestartPending)
            {
                throw new InvalidOperationException("Finish progress-load recovery before navigating.");
            }
        }

        private void ReleaseRestartInput()
        {
            IGamePauseHandle pause = _restartPause;
            IInputSuspensionHandle input = _restartInput;
            _restartPause = null;
            _restartInput = null;
            _isNavigating = false;

            try
            {
                pause?.Dispose();
            }
            catch (Exception exception)
            {
                _cleanupFailures.Add(exception);
                LogCleanupFailureSafely("Releasing a route restart pause failed.", exception);
            }

            try
            {
                input?.Dispose();
            }
            catch (Exception exception)
            {
                _cleanupFailures.Add(exception);
                LogCleanupFailureSafely("Releasing a route restart input suspension failed.", exception);
            }
        }

        private async UniTask EnterInitialRouteCoreAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (CurrentRoute != null)
            {
                if (!ReferenceEquals(CurrentRoute, InitialRoute))
                {
                    throw new InvalidOperationException($"Initial route cannot enter after route '{CurrentRoute.Id}' became active.");
                }

                _initialRouteHandoffFailure?.Throw();
                if (!_initialRouteHandoffCompleted)
                {
                    throw new InvalidOperationException("Initial route activation committed but startup handoff has not completed.");
                }

                return;
            }

            RouteState state = RequirePreparedState(InitialRoute);
            bool committed = false;
            try
            {
                RequireInitialRouteReady(state);
                _transitionConfig.Validate();
                float coverDuration = _transitionConfig.CoverDuration;
                float revealDuration = _transitionConfig.RevealDuration;
                cancellationToken.ThrowIfCancellationRequested();
                await _transitions.CoverAsync(coverDuration, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                RequireInitialRouteReady(state);
                await _scenes.SetAsActiveSceneAsync(state.Route.Scene.Id, cancellationToken);

                // Activation is committed even when the caller cancels during its settlement.
                CurrentRoute = state.Route;
                committed = true;

                Exception unloadFailure = await TryUnloadSceneAsync(_config.StartupLoadingScene.Id);
                if (unloadFailure != null)
                {
                    ExceptionDispatchInfo.Capture(unloadFailure).Throw();
                }

                if (_shutdownSource.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                await RevealInitialRouteAsync(revealDuration, cancellationToken);
                _initialRouteHandoffCompleted = true;
            }
            catch (Exception exception)
            {
                if (committed)
                {
                    _initialRouteHandoffFailure = ExceptionDispatchInfo.Capture(exception);
                }

                if (!_shutdownSource.IsCancellationRequested)
                {
                    CoverImmediateSafely();
                }

                throw;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        private void RequireInitialRouteReady(RouteState state)
        {
            string sceneId = state.Route.Scene.Id;
            if (state.IsReleasing || !_scenes.IsLoaded(sceneId) ||
                !_scenes.IsContentActivated(sceneId) || !_scenes.IsInitialized(sceneId))
            {
                throw new InvalidOperationException($"Initial route scene '{sceneId}' is not ready to enter.");
            }

            string loadingSceneId = _config.StartupLoadingScene.Id;
            if (!_scenes.IsLoaded(loadingSceneId) || !_scenes.IsContentActivated(loadingSceneId) ||
                !_scenes.IsInitialized(loadingSceneId) || !_scenes.IsEntered(loadingSceneId))
            {
                throw new InvalidOperationException($"Startup loading scene '{loadingSceneId}' is not ready to hand off the initial route.");
            }
        }

        private async UniTask RevealInitialRouteAsync(float duration, CancellationToken cancellationToken)
        {
            try
            {
                _shutdownSource.Token.ThrowIfCancellationRequested();
                await _transitions.RevealAsync(duration, _shutdownSource.Token);
            }
            catch (Exception revealFailure)
            {
                if (_shutdownSource.IsCancellationRequested)
                {
                    throw;
                }

                LogCleanupFailureSafely("Initial route reveal failed; restoring the revealed state immediately.", revealFailure);
                _shutdownSource.Token.ThrowIfCancellationRequested();
                try
                {
                    _transitions.SetRevealedImmediate();
                }
                catch (Exception recoveryFailure)
                {
                    throw new AggregateException("Initial route reveal and visual recovery both failed.", revealFailure, recoveryFailure);
                }
            }

            if (_shutdownSource.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        private async UniTask NavigateCoreAsync(
            ApplicationRoute targetRoute,
            CancellationToken cancellationToken)
        {
            ApplicationRoute sourceRoute = CurrentRoute;
            GameScene navigationLoadingScene =
                _config.ResolveNavigationLoadingScene(sourceRoute, targetRoute);
            bool targetStateExisted = _states.ContainsKey(targetRoute);
            bool navigationOwnerEntered = false;
            bool transitionCovered = false;
            bool committed = false;
            NavigationTiming timing = _logging.IsEnabled(LogLevel.Information)
                ? new NavigationTiming()
                : null;
            string outcome = "completed";

            try
            {
                IProgress<float> progress = null;

                if (navigationLoadingScene != null)
                {
                    timing?.Begin("loadingOwner");
                    navigationOwnerEntered = true;
                    await EnterNavigationLoadingOwnerAsync(
                        sourceRoute,
                        navigationLoadingScene,
                        targetRoute.LoadingMessageKey,
                        timing,
                        cancellationToken);
                    progress = new RouteSceneLoadingProgress(
                        _config,
                        _loading,
                        targetRoute.LoadingMessageKey);
                }

                timing?.Begin("load");
                await LoadRouteStateAsync(
                    targetRoute,
                    progress,
                    cancellationToken);

                if (navigationLoadingScene == null)
                {
                    timing?.Begin("cover");
                    await _transitions.CoverAsync(
                        _transitionConfig.CoverDuration,
                        cancellationToken);
                    transitionCovered = true;
                    timing?.Covered();
                }

                timing?.Begin("prepare");
                await PrepareRouteStateAsync(
                    targetRoute,
                    cancellationToken);

                if (navigationLoadingScene != null)
                {
                    _loading.ReportProgress(
                        _config.NavigationPreparationCompleteProgress,
                        targetRoute.LoadingMessageKey);
                }

                if (!transitionCovered)
                {
                    timing?.Begin("cover");
                    await _transitions.CoverAsync(
                        _transitionConfig.CoverDuration,
                        cancellationToken);
                    transitionCovered = true;
                    timing?.Covered();
                }

                timing?.Begin("commit");
                cancellationToken.ThrowIfCancellationRequested();
                await _scenes.SetAsActiveSceneAsync(
                    targetRoute.Scene.Id,
                    cancellationToken);

                CurrentRoute = targetRoute;
                committed = true;

                if (navigationLoadingScene != null)
                {
                    _loading.ReportProgress(
                        1f,
                        targetRoute.LoadingMessageKey);
                }

                timing?.Begin("cleanup");
                await ReleaseExitedRouteIfRequiredAsync(sourceRoute);
                await UnloadNavigationLoadingOwnerSafelyAsync(
                    navigationLoadingScene);
                timing?.Revealing();
                timing?.Begin("reveal");
                await RevealOrRestoreImmediateAsync();
                transitionCovered = false;
            }
            catch (Exception navigationException)
            {
                outcome = navigationException is OperationCanceledException ? "canceled" : "failed";
                timing?.Begin("recovery");
                if (_shutdownSource.IsCancellationRequested)
                {
                    throw;
                }

                if (committed)
                {
                    await ReleaseExitedRouteIfRequiredAsync(sourceRoute);
                    await UnloadNavigationLoadingOwnerSafelyAsync(
                        navigationLoadingScene);
                    await RevealOrRestoreImmediateAsync();
                }
                else
                {
                    if (!targetStateExisted)
                    {
                        await ReleaseRouteStateSafelyAsync(
                            targetRoute,
                            true);
                    }

                    try
                    {
                        await RestoreRouteOwnerAsync(
                            sourceRoute,
                            navigationLoadingScene,
                            navigationOwnerEntered || transitionCovered);
                    }
                    catch (Exception recoveryException)
                    {
                        throw new AggregateException(
                            $"Navigation to route '{targetRoute.Id}' failed " +
                            $"and source route '{sourceRoute.Id}' could not " +
                            "be restored.",
                            navigationException,
                            recoveryException);
                    }
                }

                throw;
            }
            finally
            {
                if (timing != null)
                {
                    try
                    {
                        _logging.Log(LogLevel.Information, timing.Summary(
                            sourceRoute.Id, targetRoute.Id, outcome));
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private async UniTask EnterNavigationLoadingOwnerAsync(
            ApplicationRoute sourceRoute,
            GameScene navigationLoadingScene,
            string messageKey,
            NavigationTiming timing,
            CancellationToken cancellationToken)
        {
            _loading.ReportProgress(0f, messageKey);

            if (!_scenes.IsLoaded(
                    navigationLoadingScene.Id))
            {
                SceneRequest request = new SceneRequestBuilder(
                        navigationLoadingScene.Id)
                    .ActivateOnLoad()
                    .Build();

                await _scenes.LoadAsync(
                    request,
                    cancellationToken);
            }
            else if (!_scenes.IsInitialized(
                         navigationLoadingScene.Id))
            {
                await _scenes.PrepareAsync(
                    navigationLoadingScene.Id,
                    false,
                    cancellationToken);
            }

            await _loading.WaitUntilReadyAsync(cancellationToken);

            await _transitions.CoverAsync(
                _transitionConfig.CoverDuration,
                cancellationToken);
            timing?.Covered();

            cancellationToken.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(
                navigationLoadingScene.Id,
                cancellationToken);

            await _loading.ShowAsync(cancellationToken);

            if (!_scenes.IsLoaded(sourceRoute.Scene.Id))
            {
                throw new InvalidOperationException(
                    $"Source route scene '{sourceRoute.Scene.Id}' was " +
                    "released before the target route committed.");
            }

            timing?.Revealing();
            await _transitions.RevealAsync(
                _transitionConfig.RevealDuration,
                cancellationToken);
        }

        private sealed class NavigationTiming
        {
            private readonly Stopwatch _clock = Stopwatch.StartNew();
            private readonly StringBuilder _stages = new StringBuilder(192);
            private string _stage;
            private long _stageStartedMs;
            private long _coveredStartedMs;
            private long _coveredMs;

            public void Begin(string stage)
            {
                long now = _clock.ElapsedMilliseconds;
                if (_stage != null)
                {
                    _stages.Append(' ').Append(_stage).Append("Ms=")
                        .Append(now - _stageStartedMs);
                }
                _stage = stage;
                _stageStartedMs = now;
            }

            public void Covered()
            {
                _coveredStartedMs = _clock.ElapsedMilliseconds;
            }

            public void Revealing()
            {
                _coveredMs += _clock.ElapsedMilliseconds - _coveredStartedMs;
            }

            public string Summary(string from, string to, string outcome)
            {
                string lastStage = _stage;
                Begin(null);
                long coveredMs = outcome == "completed" ? _coveredMs : -1;
                return $"[NavigationTiming] {from}->{to} outcome={outcome} " +
                    $"totalMs={_clock.ElapsedMilliseconds} coveredMs={coveredMs} " +
                    $"lastStage={lastStage}{_stages}";
            }
        }

        private async UniTask LoadRouteStateAsync(ApplicationRoute route, IProgress<float> progress, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateRegisteredRoute(route);
            ThrowIfRouteIsReleasing(route);

            bool created = !_states.TryGetValue(route, out RouteState state);
            if (created)
            {
                state = new RouteState(route);
                _states.Add(route, state);
            }

            if (_scenes.IsLoaded(route.Scene.Id))
            {
                progress?.Report(1f);
                cancellationToken.ThrowIfCancellationRequested();
                return;
            }

            try
            {
                if (state.Leases.Count > 0)
                {
                    throw new InvalidOperationException($"Application route '{route.Id}' owns content but its scene is no longer loaded.");
                }

                state.IsPrepared = false;
                SceneRequestBuilder requestBuilder = new SceneRequestBuilder(route.Scene.Id);
                if (progress != null)
                {
                    requestBuilder.WithProgress(progress);
                }

                cancellationToken.ThrowIfCancellationRequested();
                await _scenes.LoadAsync(requestBuilder.Build(), cancellationToken);
            }
            catch
            {
                if (state.Leases.Count > 0 || _scenes.IsLoaded(route.Scene.Id))
                {
                    state.IsPrepared = false;
                    state.IsReleasing = true;
                    RefreshPendingCleanup();
                }
                else if (created)
                {
                    _states.Remove(route);
                }

                throw;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        private async UniTask PrepareRouteStateAsync(ApplicationRoute route, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateRegisteredRoute(route);
            ThrowIfRouteIsReleasing(route);

            if (!_states.TryGetValue(route, out RouteState state) || !_scenes.IsLoaded(route.Scene.Id))
            {
                await LoadRouteStateAsync(route, null, cancellationToken);
                state = _states[route];
            }

            if (state.IsPrepared)
            {
                return;
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!_scenes.IsInitialized(route.Scene.Id))
                {
                    await _scenes.PrepareAsync(route.Scene.Id, false, cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (!_scenes.IsLoaded(route.Scene.Id) || !_scenes.IsContentActivated(route.Scene.Id) || !_scenes.IsInitialized(route.Scene.Id))
                {
                    throw new InvalidOperationException($"Application route '{route.Id}' scene preparation did not establish readiness.");
                }

                for (int index = 0; index < _contributors.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    IApplicationRouteContributor contributor = _contributors[index];
                    if (!contributor.AppliesTo(route))
                    {
                        continue;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    IApplicationRouteLease lease = await contributor.PrepareAsync(route, cancellationToken);
                    if (lease == null)
                    {
                        throw new InvalidOperationException(
                            $"Route contributor '{contributor.GetType().FullName}' returned no lease for route '{route.Id}'.");
                    }

                    // Own a returned lease before observing cancellation so rollback can release it.
                    state.Leases.Add(lease);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                cancellationToken.ThrowIfCancellationRequested();
                state.IsPrepared = true;
            }
            catch (Exception prepareException)
            {
                List<Exception> cleanupExceptions;
                try
                {
                    cleanupExceptions = await ReleaseRouteStateSafelyAsync(route, true);
                }
                catch (Exception cleanupException)
                {
                    cleanupExceptions = new List<Exception> { cleanupException };
                }

                if (cleanupExceptions.Count > 0)
                {
                    List<Exception> failures = new List<Exception> { prepareException };
                    failures.AddRange(cleanupExceptions);
                    throw new AggregateException($"Preparing application route '{route.Id}' and its rollback both failed.", failures);
                }

                throw;
            }
        }

        private async UniTask ReleaseExitedRouteIfRequiredAsync(
            ApplicationRoute route)
        {
            if (route.Retention ==
                ApplicationRouteRetention.RetainUntilShutdown)
            {
                return;
            }

            await ReleaseRouteStateSafelyAsync(route, true);
            await UnloadReleasedRouteAssetsAsync();
        }

        // Runs in the covered cleanup stage, after the exited route scene is
        // released and before reveal: its assets can stay in memory while their
        // bundle remains open, and the unload hitch is hidden by the cover.
        private async UniTask UnloadReleasedRouteAssetsAsync()
        {
            if (_assetMemory == null)
            {
                return;
            }

            try
            {
                await _assetMemory.UnloadUnusedAssetsAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Unloading unused assets after a route exit failed; navigation continues.",
                    exception);
            }
        }

        private async UniTask RestoreRouteOwnerAsync(
            ApplicationRoute route,
            GameScene navigationLoadingScene,
            bool restoreVisualOwner)
        {
            if (!restoreVisualOwner || _shutdownSource.IsCancellationRequested)
            {
                return;
            }

            CoverImmediateSafely();

            try
            {
                if (!_scenes.IsLoaded(route.Scene.Id) ||
                    !_scenes.IsInitialized(route.Scene.Id))
                {
                    throw new InvalidOperationException(
                        $"Source route scene '{route.Scene.Id}' is not ready " +
                        "for recovery.");
                }

                _shutdownSource.Token.ThrowIfCancellationRequested();
                await _scenes.SetAsActiveSceneAsync(route.Scene.Id, _shutdownSource.Token);
                CurrentRoute = route;
            }
            catch (Exception exception)
            {
                CurrentRoute = null;
                LogCleanupFailureSafely($"Restoring application route '{route.Id}' failed.", exception);
                throw new InvalidOperationException(
                    $"Application route '{route.Id}' could not be restored. " +
                    "The protective visual owner remains active.",
                    exception);
            }

            await UnloadNavigationLoadingOwnerSafelyAsync(
                navigationLoadingScene);
            await RevealOrRestoreImmediateAsync();
        }

        private UniTask UnloadNavigationLoadingOwnerSafelyAsync(
            GameScene navigationLoadingScene)
        {
            return navigationLoadingScene == null
                ? UniTask.CompletedTask
                : UnloadSceneSafelyAsync(navigationLoadingScene.Id);
        }

        private async UniTask<List<Exception>> ReleaseRouteStateSafelyAsync(
            ApplicationRoute route,
            bool unloadScene,
            bool retryPending = false)
        {
            List<Exception> exceptions = new List<Exception>();
            if (_states.TryGetValue(route, out RouteState state))
            {
                if (state.IsReleasing && !retryPending)
                {
                    return state.CleanupFailures;
                }

                state.IsReleasing = true;
                state.IsPrepared = false;
                exceptions = await ReleaseLeasesAsync(state);
                state.CleanupFailures = exceptions;
                RefreshPendingCleanup();

                for (int index = 0;
                     index < exceptions.Count;
                     index++)
                {
                    try
                    {
                        _logging.Error(
                            $"Releasing application route '{route.Id}' content " +
                            "failed.",
                            exceptions[index]);
                    }
                    catch (Exception loggingException)
                    {
                        _cleanupFailures.Add(loggingException);
                    }
                }

                if (state.Leases.Count > 0)
                {
                    return exceptions;
                }
            }

            if (unloadScene)
            {
                Exception unloadFailure = await TryUnloadSceneAsync(route.Scene.Id);
                if (unloadFailure != null)
                {
                    exceptions.Add(unloadFailure);
                }
            }

            // SceneService may retain a failed unload for shutdown. Block route re-entry while it owns that scene.
            if (!unloadScene || !_scenes.IsLoaded(route.Scene.Id))
            {
                _states.Remove(route);
            }

            return exceptions;
        }

        private async UniTask<List<Exception>> ReleaseLeasesAsync(
            RouteState state)
        {
            List<Exception> exceptions = new List<Exception>();
            List<IApplicationRouteLease> leases = state.Leases;
            state.PendingCleanupFailure = null;

            for (int index = leases.Count - 1;
                 index >= 0;
                 index--)
            {
                IApplicationRouteLease lease = leases[index];
                Exception failure = null;
                try
                {
                    await lease.ReleaseAsync(
                        CancellationToken.None);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                if (lease is IShutdownCleanupState cleanup && cleanup.HasPendingCleanup)
                {
                    state.PendingCleanupFailure = failure ?? new InvalidOperationException(
                        $"Route lease '{lease.GetType().FullName}' still owns cleanup.");
                    exceptions.Add(state.PendingCleanupFailure);
                    break;
                }

                leases.RemoveAt(index);
                if (failure != null)
                {
                    exceptions.Add(failure);
                    _cleanupFailures.Add(failure);
                }
            }

            return exceptions;
        }

        private void RefreshPendingCleanup()
        {
            foreach (RouteState state in _states.Values)
            {
                if (state.IsReleasing && state.Leases.Count > 0)
                {
                    _hasPendingCleanup = true;
                    return;
                }
            }

            _hasPendingCleanup = false;
        }

        private void ThrowIfRouteIsReleasing(ApplicationRoute route)
        {
            if (_states.TryGetValue(route, out RouteState state) && state.IsReleasing)
            {
                throw new InvalidOperationException(
                    $"Application route '{route.Id}' still owns cleanup. " +
                    "Continue application shutdown before preparing it again.");
            }
        }

        private async UniTask UnloadSceneSafelyAsync(string sceneId)
        {
            await TryUnloadSceneAsync(sceneId);
        }

        private async UniTask<Exception> TryUnloadSceneAsync(string sceneId)
        {
            try
            {
                if (_scenes.IsLoaded(sceneId))
                {
                    await _scenes.UnloadAsync(sceneId, CancellationToken.None);
                    if (_scenes.IsLoaded(sceneId))
                    {
                        throw new InvalidOperationException($"Scene '{sceneId}' still owns cleanup after unload.");
                    }
                }

                return null;
            }
            catch (Exception exception)
            {
                _cleanupFailures.Add(exception);
                LogCleanupFailureSafely($"Cleaning up scene '{sceneId}' failed.", exception);
                return exception;
            }
        }

        private void LogCleanupFailureSafely(string message, Exception exception)
        {
            try
            {
                _logging.Error(message, exception);
            }
            catch (Exception loggingException)
            {
                _cleanupFailures.Add(loggingException);
            }
        }

        private async UniTask RevealOrRestoreImmediateAsync()
        {
            if (_shutdownSource.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await _transitions.RevealAsync(_transitionConfig.RevealDuration, _shutdownSource.Token);
            }
            catch (Exception exception)
            {
                if (_shutdownSource.IsCancellationRequested)
                {
                    return;
                }

                LogCleanupFailureSafely("Transition reveal failed; restoring the revealed state immediately.", exception);

                try
                {
                    if (_shutdownSource.IsCancellationRequested)
                    {
                        return;
                    }

                    _transitions.SetRevealedImmediate();
                }
                catch (Exception immediateException)
                {
                    LogCleanupFailureSafely("Restoring the revealed transition state failed.", immediateException);
                }
            }
        }

        private void CoverImmediateSafely()
        {
            if (_shutdownSource.IsCancellationRequested)
            {
                return;
            }

            try
            {
                _transitions.SetCoveredImmediate();
            }
            catch (Exception exception)
            {
                LogCleanupFailureSafely("Restoring the covered transition state failed.", exception);
            }
        }

        private RouteState RequirePreparedState(ApplicationRoute route)
        {
            if (!_states.TryGetValue(route, out RouteState state) ||
                !state.IsPrepared)
            {
                throw new InvalidOperationException(
                    $"Application route '{route.Id}' must be loaded and " +
                    "prepared before it can enter.");
            }

            return state;
        }

        private void ValidateRegisteredRoute(ApplicationRoute route)
        {
            ResolveRegisteredRoute(route);
        }

        // Callers may hold a bundle copy of a registered route; everything after this point (route states,
        // contributors, CurrentRoute) compares by reference against the registered instance.
        private ApplicationRoute ResolveRegisteredRoute(ApplicationRoute route)
        {
            if (route == null)
            {
                throw new ArgumentNullException(nameof(route));
            }

            route.Validate();

            if (!_config.TryGetRegistered(route, out ApplicationRoute registered))
            {
                throw new InvalidOperationException(
                    $"Application route '{route.Id}' is not registered in " +
                    $"'{_config.name}'.");
            }

            return registered;
        }

        private UniTask ExecuteExclusiveAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken = default)
        {
            return ExecuteTrackedAsync(async token =>
            {
                RequireNoPendingRestart();
                await operation(token);
            }, cancellationToken);
        }

        private async UniTask ExecuteTrackedAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken)
        {
            CancellationTokenSource source = BeginOperation(cancellationToken);
            bool ownsGate = false;
            try
            {
                CancellationToken token = source.Token;
                await _operationGate.WaitAsync(token);
                ownsGate = true;
                token.ThrowIfCancellationRequested();
                await operation(token);
            }
            finally
            {
                try
                {
                    if (ownsGate)
                    {
                        _operationGate.Release();
                    }
                }
                finally
                {
                    try
                    {
                        source.Dispose();
                    }
                    finally
                    {
                        EndOperation();
                    }
                }
            }
        }

        private CancellationTokenSource BeginOperation(CancellationToken cancellationToken)
        {
            lock (_lifecycleLock)
            {
                ThrowIfDisposed();
                if (_shutdownTask != null || _shutdownPreparationTask != null)
                {
                    throw new InvalidOperationException("Application routing shutdown has started; new operations are not admitted.");
                }

                cancellationToken.ThrowIfCancellationRequested();
                CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                _pendingOperationCount++;
                return source;
            }
        }

        private void EndOperation()
        {
            TaskCompletionSource<bool> drained = null;
            lock (_lifecycleLock)
            {
                _pendingOperationCount--;
                if (_pendingOperationCount == 0)
                {
                    drained = _operationsDrained;
                }
            }

            drained?.TrySetResult(true);
        }

        private Task WaitForOperationsAsync()
        {
            lock (_lifecycleLock)
            {
                if (_pendingOperationCount == 0)
                {
                    return Task.CompletedTask;
                }

                if (_operationsDrained == null)
                {
                    _operationsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                return _operationsDrained.Task;
            }
        }

        private static IApplicationRouteContributor[]
            CopyAndSortContributors(
                IReadOnlyList<IApplicationRouteContributor> contributors)
        {
            if (contributors == null)
            {
                throw new ArgumentNullException(nameof(contributors));
            }

            IApplicationRouteContributor[] result =
                new IApplicationRouteContributor[contributors.Count];

            for (int index = 0; index < contributors.Count; index++)
            {
                result[index] = contributors[index]
                    ?? throw new ArgumentException(
                        $"Route contributor at index {index} is null.",
                        nameof(contributors));
            }

            for (int index = 1; index < result.Length; index++)
            {
                IApplicationRouteContributor value = result[index];
                int insertionIndex = index - 1;

                while (insertionIndex >= 0 &&
                       result[insertionIndex].Order > value.Order)
                {
                    result[insertionIndex + 1] =
                        result[insertionIndex];
                    insertionIndex--;
                }

                result[insertionIndex + 1] = value;
            }

            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(ApplicationRouteNavigator));
            }
        }

        public Task ShutdownAsync(CancellationToken cancellationToken = default)
        {
            Task shutdownTask;
            TaskCompletionSource<bool> completion = null;

            lock (_lifecycleLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null || (_shutdownTask.IsCompleted && HasPendingCleanup))
                {
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = completion.Task;
                }

                shutdownTask = _shutdownTask;
            }

            if (completion != null)
            {
                _ = CompleteShutdownAsync(completion);
            }

            return AwaitWithCancellationAsync(shutdownTask, cancellationToken);
        }

        private async Task CompleteShutdownAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                await ShutdownCoreAsync();
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        public Task PrepareForShutdownAsync()
        {
            TaskCompletionSource<bool> completion = null;
            Task preparationTask;
            lock (_lifecycleLock)
            {
                ThrowIfDisposed();
                if (_shutdownPreparationTask == null)
                {
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownPreparationTask = completion.Task;
                }

                preparationTask = _shutdownPreparationTask;
            }

            if (completion != null)
            {
                _ = CompleteShutdownPreparationAsync(completion);
            }

            return preparationTask;
        }

        private async Task CompleteShutdownPreparationAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                if (!_shutdownCancellationIssued)
                {
                    _shutdownCancellationIssued = true;
                    try
                    {
                        _shutdownSource.Cancel();
                    }
                    catch (Exception exception)
                    {
                        _cleanupFailures.Add(exception);
                    }
                }

                await WaitForOperationsAsync();
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private async Task ShutdownCoreAsync()
        {
            await PrepareForShutdownAsync();
            await _operationGate.WaitAsync(CancellationToken.None);

            try
            {
                ApplicationRoute[] routes = new ApplicationRoute[_states.Count];
                _states.Keys.CopyTo(routes, 0);

                for (int index = routes.Length - 1; index >= 0; index--)
                {
                    await ReleaseRouteStateSafelyAsync(routes[index], false, true);
                }

                CurrentRoute = null;
                _isNavigating = false;
                _restartRoutes = null;
                _restartLoadingScene = null;
                _replaceSession = null;
                ReleaseRestartInput();
                List<Exception> failures = new List<Exception>(_cleanupFailures);
                foreach (RouteState state in _states.Values)
                {
                    if (state.PendingCleanupFailure != null)
                    {
                        failures.Add(state.PendingCleanupFailure);
                    }
                }

                if (failures.Count > 0)
                {
                    throw new AggregateException(
                        "Application route cleanup failed.",
                        failures);
                }
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private static async Task AwaitWithCancellationAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task;
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                ObserveFaultAsync(task);
                cancellationToken.ThrowIfCancellationRequested();
            }

            TaskCompletionSource<bool> cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(
                    task,
                    cancellation.Task);

                if (!ReferenceEquals(completed, task) && !task.IsCompleted)
                {
                    ObserveFaultAsync(task);

                    throw new OperationCanceledException(
                        cancellationToken);
                }
            }

            await task;
        }

        private static void ObserveFaultAsync(Task task)
        {
            task.ContinueWith(
                static completed => _ = completed.Exception,
                TaskContinuationOptions.OnlyOnFaulted |
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public void Dispose()
        {
            lock (_lifecycleLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_pendingOperationCount != 0)
                {
                    throw new InvalidOperationException("Application routing operations are still settling. Await ShutdownAsync before disposal.");
                }

                if ((_shutdownPreparationTask != null && !_shutdownPreparationTask.IsCompleted) ||
                    (_shutdownTask != null && !_shutdownTask.IsCompleted))
                {
                    throw new InvalidOperationException(
                        "Application routing shutdown is still running. " +
                        "Await ShutdownAsync before disposal.");
                }

                if (_states.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Application routing still owns route content. Await " +
                        "ShutdownAsync before disposal.");
                }

                _disposed = true;
            }

            try
            {
                _shutdownSource.Cancel();
            }
            finally
            {
                _shutdownSource.Dispose();
                _operationGate.Dispose();
            }
        }

        private sealed class RouteState
        {
            public ApplicationRoute Route { get; }

            public List<IApplicationRouteLease> Leases { get; } =
                new List<IApplicationRouteLease>();

            public bool IsPrepared { get; set; }

            public bool IsReleasing { get; set; }

            public List<Exception> CleanupFailures { get; set; } = new List<Exception>();

            public Exception PendingCleanupFailure { get; set; }

            public RouteState(ApplicationRoute route)
            {
                Route = route;
            }
        }

        private sealed class RouteSceneLoadingProgress : IProgress<float>
        {
            private readonly ApplicationRoutingConfig _config;
            private readonly ILoadingFlow _loading;
            private readonly string _messageKey;

            public RouteSceneLoadingProgress(
                ApplicationRoutingConfig config,
                ILoadingFlow loading,
                string messageKey)
            {
                _config = config;
                _loading = loading;
                _messageKey = messageKey;
            }

            public void Report(float value)
            {
                _loading.ReportProgress(
                    _config.ScaleNavigationSceneProgress(value),
                    _messageKey);
            }
        }
    }
}
