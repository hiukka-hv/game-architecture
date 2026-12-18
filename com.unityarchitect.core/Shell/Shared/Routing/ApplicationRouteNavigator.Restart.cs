using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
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
    internal sealed partial class ApplicationRouteNavigator
    {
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
                await EnterNavigationLoadingOwnerAsync(previous, loadingScene, InitialRoute.LoadingMessageKey, null,
                    cancellationToken);
                await DismissPopupsSafelyAsync();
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
            await PrepareRouteStateAsync(InitialRoute, token);
            await _scenes.SetAsActiveSceneAsync(InitialRoute.Scene.Id, token);
            _loading.ReportProgress(1f, InitialRoute.LoadingMessageKey);
            await HideLoadingOwnerAsync(_restartLoadingScene);
            if (_scenes.IsLoaded(_restartLoadingScene.Id))
            {
                // The loading screen is gone; keep the screen covered until the retry finishes.
                CoverImmediateSafely();
                throw new InvalidOperationException("Loading scene cleanup is incomplete; retry recovery.");
            }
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
    }
}
