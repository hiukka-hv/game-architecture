using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;

namespace Game.ApplicationRouting
{
    internal sealed class ApplicationRouteNavigator :
        IApplicationRouteNavigator,
        IApplicationRouteStartup,
        IApplicationShutdownHandler,
        IDisposable
    {
        private readonly ApplicationRoutingConfig _config;
        private readonly ISceneService _scenes;
        private readonly ITransitionService _transitions;
        private readonly TransitionConfig _transitionConfig;
        private readonly IInputService _input;
        private readonly ILoadingFlow _loading;
        private readonly ILogService _logging;
        private readonly IApplicationRouteContributor[] _contributors;
        private readonly Dictionary<ApplicationRoute, RouteState> _states =
            new Dictionary<ApplicationRoute, RouteState>();
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly object _lifecycleLock = new object();
        private readonly List<Exception> _cleanupFailures = new List<Exception>();

        private Task _shutdownTask;
        private bool _isNavigating;
        private bool _disposed;

        public ApplicationRoute CurrentRoute { get; private set; }

        public bool IsNavigating => _isNavigating;

        public ApplicationRoute InitialRoute => _config.InitialRoute;

        public ApplicationRouteNavigator(
            ApplicationRoutingConfig config,
            ISceneService scenes,
            ITransitionService transitions,
            TransitionConfig transitionConfig,
            IInputService input,
            ILoadingFlow loading,
            IReadOnlyList<IApplicationRouteContributor> contributors,
            ILogService logging)
        {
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
            _loading = loading
                ?? throw new ArgumentNullException(nameof(loading));
            _logging = logging
                ?.For<ApplicationRouteNavigator>()
                ?? throw new ArgumentNullException(nameof(logging));
            _contributors = CopyAndSortContributors(contributors);

            _config.Validate();
        }

        public UniTask LoadInitialRouteAsync(
            IProgress<float> progress,
            CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveAsync(
                token => LoadRouteStateAsync(
                    InitialRoute,
                    progress,
                    token),
                cancellationToken);
        }

        public UniTask PrepareInitialRouteAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveAsync(
                token => PrepareRouteStateAsync(
                    InitialRoute,
                    token),
                cancellationToken);
        }

        public UniTask EnterInitialRouteAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveAsync(
                token => EnterInitialRouteCoreAsync(token),
                cancellationToken);
        }

        public async UniTask NavigateAsync(
            ApplicationRoute targetRoute,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateRegisteredRoute(targetRoute);

            if (ReferenceEquals(CurrentRoute, targetRoute))
            {
                return;
            }

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _operationGate.WaitAsync(operationToken);

                try
                {
                    ThrowIfDisposed();

                    if (CurrentRoute == null)
                    {
                        throw new InvalidOperationException(
                            "Application routing has no active route. Startup " +
                            "must enter the initial route before navigation.");
                    }

                    if (ReferenceEquals(CurrentRoute, targetRoute))
                    {
                        return;
                    }

                    _isNavigating = true;

                    using (IInputSuspensionHandle suspension =
                           _input.AcquireSuspension())
                    {
                        await NavigateCoreAsync(
                            targetRoute,
                            operationToken);
                    }
                }
                finally
                {
                    _isNavigating = false;
                    _operationGate.Release();
                }
            }
        }

        private async UniTask EnterInitialRouteCoreAsync(
            CancellationToken cancellationToken)
        {
            if (CurrentRoute != null)
            {
                if (ReferenceEquals(CurrentRoute, InitialRoute))
                {
                    return;
                }

                throw new InvalidOperationException(
                    $"Initial route cannot enter after route " +
                    $"'{CurrentRoute.Id}' became active.");
            }

            RouteState state = RequirePreparedState(InitialRoute);
            bool committed = false;

            try
            {
                await _transitions.CoverAsync(
                    _transitionConfig.CoverDuration,
                    cancellationToken);

                await _scenes.SetAsActiveSceneAsync(
                    state.Route.Scene.Id,
                    cancellationToken);

                CurrentRoute = state.Route;
                committed = true;

                await UnloadSceneSafelyAsync(
                    _config.StartupLoadingScene.Id);
                await RevealOrRestoreImmediateAsync();
            }
            catch
            {
                if (_shutdownSource.IsCancellationRequested)
                {
                    throw;
                }

                if (!committed)
                {
                    // Scene rollback can fail too; no visual owner is confirmed.
                    CoverImmediateSafely();
                }

                throw;
            }
        }

        private async UniTask NavigateCoreAsync(
            ApplicationRoute targetRoute,
            CancellationToken cancellationToken)
        {
            ApplicationRoute sourceRoute = CurrentRoute;
            GameScene navigationLoadingScene =
                _config.NavigationLoadingScene;
            bool targetStateExisted = _states.ContainsKey(targetRoute);
            bool navigationOwnerEntered = false;
            bool transitionCovered = false;
            bool committed = false;

            try
            {
                IProgress<float> progress = null;

                if (navigationLoadingScene != null)
                {
                    navigationOwnerEntered = true;
                    await EnterNavigationLoadingOwnerAsync(
                        sourceRoute,
                        navigationLoadingScene,
                        targetRoute.LoadingMessageKey,
                        cancellationToken);
                    progress = new RouteSceneLoadingProgress(
                        _config,
                        _loading,
                        targetRoute.LoadingMessageKey);
                }

                await LoadRouteStateAsync(
                    targetRoute,
                    progress,
                    cancellationToken);

                if (navigationLoadingScene == null)
                {
                    await _transitions.CoverAsync(
                        _transitionConfig.CoverDuration,
                        cancellationToken);
                    transitionCovered = true;
                }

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
                    await _transitions.CoverAsync(
                        _transitionConfig.CoverDuration,
                        cancellationToken);
                    transitionCovered = true;
                }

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

                await ReleaseExitedRouteIfRequiredAsync(sourceRoute);
                await UnloadNavigationLoadingOwnerSafelyAsync(
                    navigationLoadingScene);
                await RevealOrRestoreImmediateAsync();
                transitionCovered = false;
            }
            catch (Exception navigationException)
            {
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
        }

        private async UniTask EnterNavigationLoadingOwnerAsync(
            ApplicationRoute sourceRoute,
            GameScene navigationLoadingScene,
            string messageKey,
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

            await _transitions.RevealAsync(
                _transitionConfig.RevealDuration,
                cancellationToken);
        }

        private async UniTask LoadRouteStateAsync(
            ApplicationRoute route,
            IProgress<float> progress,
            CancellationToken cancellationToken)
        {
            ValidateRegisteredRoute(route);

            if (!_states.ContainsKey(route))
            {
                _states.Add(route, new RouteState(route));
            }

            if (_scenes.IsLoaded(route.Scene.Id))
            {
                progress?.Report(1f);
                return;
            }

            try
            {
                SceneRequestBuilder requestBuilder =
                    new SceneRequestBuilder(route.Scene.Id);

                if (progress != null)
                {
                    requestBuilder.WithProgress(progress);
                }

                await _scenes.LoadAsync(
                    requestBuilder.Build(),
                    cancellationToken);
            }
            catch
            {
                _states.Remove(route);
                throw;
            }
        }

        private async UniTask PrepareRouteStateAsync(
            ApplicationRoute route,
            CancellationToken cancellationToken)
        {
            ValidateRegisteredRoute(route);

            if (!_states.TryGetValue(
                    route,
                    out RouteState state))
            {
                await LoadRouteStateAsync(
                    route,
                    null,
                    cancellationToken);
                state = _states[route];
            }

            if (state.IsPrepared)
            {
                return;
            }

            try
            {
                if (!_scenes.IsInitialized(route.Scene.Id))
                {
                    await _scenes.PrepareAsync(
                        route.Scene.Id,
                        false,
                        cancellationToken);
                }

                for (int index = 0;
                     index < _contributors.Length;
                     index++)
                {
                    IApplicationRouteContributor contributor =
                        _contributors[index];
                    if (!contributor.AppliesTo(route))
                    {
                        continue;
                    }

                    IApplicationRouteLease lease =
                        await contributor.PrepareAsync(
                            route,
                            cancellationToken);

                    if (lease == null)
                    {
                        throw new InvalidOperationException(
                            $"Route contributor " +
                            $"'{contributor.GetType().FullName}' returned " +
                            $"no lease for route '{route.Id}'.");
                    }

                    state.Leases.Add(lease);
                }

                state.IsPrepared = true;
            }
            catch (Exception prepareException)
            {
                List<Exception> cleanupExceptions =
                    await ReleaseLeasesAsync(state.Leases);
                _cleanupFailures.AddRange(cleanupExceptions);
                _states.Remove(route);
                await UnloadSceneSafelyAsync(route.Scene.Id);

                if (cleanupExceptions.Count > 0)
                {
                    cleanupExceptions.Insert(0, prepareException);
                    throw new AggregateException(
                        $"Preparing application route '{route.Id}' and its " +
                        "rollback both failed.",
                        cleanupExceptions);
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
        }

        private async UniTask RestoreRouteOwnerAsync(
            ApplicationRoute route,
            GameScene navigationLoadingScene,
            bool restoreVisualOwner)
        {
            if (!restoreVisualOwner)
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

                await _scenes.SetAsActiveSceneAsync(
                    route.Scene.Id,
                    CancellationToken.None);
                CurrentRoute = route;
            }
            catch (Exception exception)
            {
                CurrentRoute = null;
                _logging.Error(
                    $"Restoring application route '{route.Id}' failed.",
                    exception);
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

        private async UniTask ReleaseRouteStateSafelyAsync(
            ApplicationRoute route,
            bool unloadScene)
        {
            if (_states.TryGetValue(route, out RouteState state))
            {
                _states.Remove(route);
                List<Exception> exceptions =
                    await ReleaseLeasesAsync(state.Leases);
                _cleanupFailures.AddRange(exceptions);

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
            }

            if (unloadScene)
            {
                await UnloadSceneSafelyAsync(route.Scene.Id);
            }
        }

        private static async UniTask<List<Exception>> ReleaseLeasesAsync(
            List<IApplicationRouteLease> leases)
        {
            List<Exception> exceptions = new List<Exception>();

            for (int index = leases.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    await leases[index].ReleaseAsync(
                        CancellationToken.None);
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                }
            }

            leases.Clear();
            return exceptions;
        }

        private async UniTask UnloadSceneSafelyAsync(string sceneId)
        {
            try
            {
                if (_scenes.IsLoaded(sceneId))
                {
                    await _scenes.UnloadAsync(
                        sceneId,
                        CancellationToken.None);
                }
            }
            catch (Exception exception)
            {
                _cleanupFailures.Add(exception);
                try
                {
                    _logging.Error(
                        $"Cleaning up scene '{sceneId}' failed.",
                        exception);
                }
                catch (Exception loggingException)
                {
                    _cleanupFailures.Add(loggingException);
                }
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
                await _transitions.RevealAsync(
                    _transitionConfig.RevealDuration,
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                if (_shutdownSource.IsCancellationRequested)
                {
                    return;
                }

                _logging.Error(
                    "Transition reveal failed; restoring the revealed state " +
                    "immediately.",
                    exception);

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
                    _logging.Error(
                        "Restoring the revealed transition state failed.",
                        immediateException);
                }
            }
        }

        private void CoverImmediateSafely()
        {
            try
            {
                _transitions.SetCoveredImmediate();
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Restoring the covered transition state failed.",
                    exception);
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
            if (route == null)
            {
                throw new ArgumentNullException(nameof(route));
            }

            route.Validate();

            if (!_config.Contains(route))
            {
                throw new InvalidOperationException(
                    $"Application route '{route.Id}' is not registered in " +
                    $"'{_config.name}'.");
            }
        }

        private UniTask ExecuteExclusiveAsync(
            Func<CancellationToken, UniTask> operation,
            CancellationToken cancellationToken = default)
        {
            return ExecuteExclusiveCoreAsync(
                operation,
                cancellationToken);
        }

        private async UniTask ExecuteExclusiveCoreAsync(
            Func<CancellationToken, UniTask> operation,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _operationGate.WaitAsync(operationToken);

                try
                {
                    ThrowIfDisposed();
                    await operation(operationToken);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _shutdownSource.Token);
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

        public Task ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            Task shutdownTask;

            lock (_lifecycleLock)
            {
                ThrowIfDisposed();

                if (_shutdownTask == null)
                {
                    _shutdownTask = ShutdownCoreAsync();
                }

                shutdownTask = _shutdownTask;
            }

            return AwaitWithCancellationAsync(
                shutdownTask,
                cancellationToken);
        }

        private async Task ShutdownCoreAsync()
        {
            try
            {
                _shutdownSource.Cancel();
            }
            catch (Exception exception)
            {
                _cleanupFailures.Add(exception);
            }
            await _operationGate.WaitAsync(CancellationToken.None);

            try
            {
                ApplicationRoute[] routes =
                    new ApplicationRoute[_states.Count];
                _states.Keys.CopyTo(routes, 0);

                for (int index = routes.Length - 1;
                     index >= 0;
                     index--)
                {
                    await ReleaseRouteStateSafelyAsync(
                        routes[index],
                        false);
                }

                CurrentRoute = null;
                _isNavigating = false;
                if (_cleanupFailures.Count > 0)
                {
                    throw new AggregateException(
                        "Application route cleanup failed.",
                        _cleanupFailures);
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

            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(
                    task,
                    cancellation.Task);

                if (!ReferenceEquals(completed, task))
                {
                    throw new OperationCanceledException(
                        cancellationToken);
                }
            }

            await task;
        }

        public void Dispose()
        {
            lock (_lifecycleLock)
            {
                if (_disposed)
                {
                    return;
                }

                if (_shutdownTask != null &&
                    !_shutdownTask.IsCompleted)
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

            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
            _operationGate.Dispose();
        }

        private sealed class RouteState
        {
            public ApplicationRoute Route { get; }

            public List<IApplicationRouteLease> Leases { get; } =
                new List<IApplicationRouteLease>();

            public bool IsPrepared { get; set; }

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
