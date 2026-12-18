using System;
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
                    throw new InvalidOperationException(
                        "Application routing has no active route. Startup must enter the initial route before navigation.");
                }

                if (ReferenceEquals(CurrentRoute, registeredRoute))
                {
                    return;
                }

                _isNavigating = true;
                try
                {
                    // Gameplay starts during preparation; its time must not pass before the player can see and move.
                    using (IInputSuspensionHandle suspension = _input.AcquireSuspension())
                    using (IGamePauseHandle pause = _gameClock.AcquirePause())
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

        private async UniTask NavigateCoreAsync(ApplicationRoute targetRoute, CancellationToken cancellationToken)
        {
            ApplicationRoute sourceRoute = CurrentRoute;
            var attempt = new NavigationAttempt(
                sourceRoute,
                targetRoute,
                _config.ResolveNavigationLoadingScene(sourceRoute, targetRoute),
                _config.ResolveTransitionTiming(
                    sourceRoute, targetRoute, _transitionConfig.CoverDuration, _transitionConfig.RevealDuration),
                _states.ContainsKey(targetRoute),
                TryBeginNavigationTiming());

            try
            {
                await RunNavigationAsync(attempt, cancellationToken);
            }
            catch (Exception navigationException)
            {
                attempt.Outcome = navigationException is OperationCanceledException ? "canceled" : "failed";
                attempt.Timing?.Begin("recovery");

                if (!_shutdownSource.IsCancellationRequested)
                {
                    await RecoverFromFailedNavigationAsync(attempt, navigationException);
                }

                throw;
            }
            finally
            {
                LogNavigationTimingSafely(attempt);
            }
        }

        private UniTask RunNavigationAsync(NavigationAttempt attempt, CancellationToken cancellationToken)
        {
            return attempt.LoadingScene != null
                ? RunLoadingNavigationAsync(attempt, cancellationToken)
                : RunTransitionNavigationAsync(attempt, cancellationToken);
        }

        // The loading screen is the transition: it fades in over the source, the source leaves before the target
        // loads, and it fades out over the entered target. Unity queues every scene operation behind a scene that
        // waits for activation, so the source must be fully released before the target load starts.
        private async UniTask RunLoadingNavigationAsync(NavigationAttempt attempt, CancellationToken cancellationToken)
        {
            ApplicationRoute targetRoute = attempt.Target;
            NavigationTiming timing = attempt.Timing;

            timing?.Begin("loadingOwner");
            attempt.OwnerEntered = true;
            await EnterNavigationLoadingOwnerAsync(
                attempt.Source, attempt.LoadingScene, targetRoute.LoadingMessageKey, timing, cancellationToken);
            // Point of no return: closing popups and releasing the source destroy what started this navigation
            // (a Play button, its popup, its screen) and cancel their tokens; only shutdown stops it from here.
            CancellationToken token = _shutdownSource.Token;
            await DismissPopupsSafelyAsync();

            timing?.Begin("release");
            attempt.SourceReleased = await ReleaseExitedRouteBeforeLoadAsync(attempt.Source);
            token.ThrowIfCancellationRequested();

            timing?.Begin("load");
            var progress = new RouteSceneLoadingProgress(_config, _loading, targetRoute.LoadingMessageKey);
            await LoadRouteStateAsync(targetRoute, progress, token);

            timing?.Begin("prepare");
            await PrepareRouteStateAsync(targetRoute, token);
            _loading.ReportProgress(_config.NavigationPreparationCompleteProgress, targetRoute.LoadingMessageKey);

            timing?.Begin("commit");
            token.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(targetRoute.Scene.Id, token);
            CurrentRoute = targetRoute;
            attempt.Committed = true;
            _loading.ReportProgress(1f, targetRoute.LoadingMessageKey);

            timing?.Revealing();
            timing?.Begin("reveal");
            await HideLoadingOwnerAsync(attempt.LoadingScene);
            attempt.Covered = false;
        }

        private async UniTask RunTransitionNavigationAsync(NavigationAttempt attempt, CancellationToken cancellationToken)
        {
            ApplicationRoute targetRoute = attempt.Target;
            NavigationTiming timing = attempt.Timing;

            timing?.Begin("load");
            await LoadRouteStateAsync(targetRoute, null, cancellationToken);
            await EnsureCoveredAsync(attempt, cancellationToken);

            timing?.Begin("prepare");
            await PrepareRouteStateAsync(targetRoute, cancellationToken);

            timing?.Begin("commit");
            cancellationToken.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(targetRoute.Scene.Id, cancellationToken);

            CurrentRoute = targetRoute;
            attempt.Committed = true;

            timing?.Begin("cleanup");
            await ReleaseExitedRouteIfRequiredAsync(attempt.Source);
            timing?.Revealing();
            timing?.Begin("reveal");
            await RevealOrRestoreImmediateAsync(attempt.RevealDuration);
            attempt.Covered = false;
        }

        // Waits for the entered route's first frames (layout, first update) so the fade starts on a settled screen,
        // then fades the loading screen out and unloads its scene. A failed fade still unloads the scene.
        private async UniTask HideLoadingOwnerAsync(GameScene loadingScene)
        {
            if (!_shutdownSource.IsCancellationRequested)
            {
                try
                {
                    await SettleFramesAsync(_shutdownSource.Token);
                    await _loading.HideAsync(_shutdownSource.Token);
                }
                catch (Exception exception) when (!_shutdownSource.IsCancellationRequested)
                {
                    LogCleanupFailureSafely("Hiding the loading screen failed; its scene unloads anyway.", exception);
                }
            }

            await UnloadNavigationLoadingOwnerSafelyAsync(loadingScene);
        }

        // Popups belong to the screen being left; the loading screen covers them while they close.
        private async UniTask DismissPopupsSafelyAsync()
        {
            if (_popups == null || _popups.Depth == 0)
            {
                return;
            }

            try
            {
                await _popups.DismissAllAsync(false, _shutdownSource.Token);
            }
            catch (Exception exception) when (!_shutdownSource.IsCancellationRequested)
            {
                LogCleanupFailureSafely("Closing popups before navigation failed; navigation continues.", exception);
            }
        }

        private async UniTask EnsureCoveredAsync(NavigationAttempt attempt, CancellationToken cancellationToken)
        {
            if (attempt.Covered)
            {
                return;
            }

            attempt.Timing?.Begin("cover");
            await _transitions.CoverAsync(attempt.CoverDuration, cancellationToken);
            attempt.Covered = true;
            attempt.Timing?.Covered();
        }

        /// <summary>
        /// Puts the application back in a usable state after a failed navigation: finishes a committed
        /// navigation, or discards the half-loaded target and restores the source route.
        /// </summary>
        private async UniTask RecoverFromFailedNavigationAsync(NavigationAttempt attempt, Exception navigationException)
        {
            if (attempt.Committed)
            {
                if (!attempt.SourceReleased)
                {
                    await ReleaseExitedRouteIfRequiredAsync(attempt.Source);
                }

                await UnloadNavigationLoadingOwnerSafelyAsync(attempt.LoadingScene);
                await RevealOrRestoreImmediateAsync();
                return;
            }

            if (!attempt.TargetStateExisted)
            {
                await ReleaseRouteStateSafelyAsync(attempt.Target, true);
            }

            try
            {
                await RestoreRouteOwnerAsync(attempt.Source, attempt.LoadingScene, attempt.OwnerEntered || attempt.Covered);
            }
            catch (Exception recoveryException)
            {
                throw new AggregateException(
                    $"Navigation to route '{attempt.Target.Id}' failed and source route '{attempt.Source.Id}' " +
                    "could not be restored.",
                    navigationException,
                    recoveryException);
            }
        }

        private void LogNavigationTimingSafely(NavigationAttempt attempt)
        {
            if (attempt.Timing == null)
            {
                return;
            }

            try
            {
                _logging.Log(
                    LogLevel.Information,
                    attempt.Timing.Summary(attempt.Source.Id, attempt.Target.Id, attempt.Outcome));
            }
            catch (Exception)
            {
                // Optional telemetry cannot fail the navigation.
            }
        }

        /// <summary>Mutable bookkeeping of one navigation, shared by the run and the recovery paths.</summary>
        private sealed class NavigationAttempt
        {
            public NavigationAttempt(
                ApplicationRoute source,
                ApplicationRoute target,
                GameScene loadingScene,
                (float Cover, float Reveal) transitionTiming,
                bool targetStateExisted,
                NavigationTiming timing)
            {
                Source = source;
                Target = target;
                LoadingScene = loadingScene;
                CoverDuration = transitionTiming.Cover;
                RevealDuration = transitionTiming.Reveal;
                TargetStateExisted = targetStateExisted;
                Timing = timing;
            }

            public ApplicationRoute Source { get; }
            public ApplicationRoute Target { get; }
            public GameScene LoadingScene { get; }
            public float CoverDuration { get; }
            public float RevealDuration { get; }
            public bool TargetStateExisted { get; }
            public NavigationTiming Timing { get; }
            public bool OwnerEntered { get; set; }
            public bool Covered { get; set; }
            public bool Committed { get; set; }
            public bool SourceReleased { get; set; }
            public string Outcome { get; set; } = "completed";
        }

        // Fades the loading screen in over the source route, then makes its scene active: the source exits and the
        // active scene's lighting changes only once the loading screen covers everything.
        private async UniTask EnterNavigationLoadingOwnerAsync(
            ApplicationRoute sourceRoute,
            GameScene navigationLoadingScene,
            string messageKey,
            NavigationTiming timing,
            CancellationToken cancellationToken)
        {
            _loading.ReportProgress(0f, messageKey);

            if (!_scenes.IsLoaded(navigationLoadingScene.Id))
            {
                SceneRequest request = new SceneRequestBuilder(navigationLoadingScene.Id)
                    .ActivateOnLoad()
                    .Build();

                await _scenes.LoadAsync(request, cancellationToken);
            }
            else if (!_scenes.IsInitialized(navigationLoadingScene.Id))
            {
                await _scenes.PrepareAsync(navigationLoadingScene.Id, false, cancellationToken);
            }

            await _loading.WaitUntilReadyAsync(cancellationToken);
            await _loading.ShowAsync(cancellationToken);
            timing?.Covered();

            if (!_scenes.IsLoaded(sourceRoute.Scene.Id))
            {
                throw new InvalidOperationException(
                    $"Source route scene '{sourceRoute.Scene.Id}' was " +
                    "released before the target route committed.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(navigationLoadingScene.Id, cancellationToken);
        }

        private NavigationTiming TryBeginNavigationTiming()
        {
            try
            {
                return _logging.IsEnabled(LogLevel.Information) ? new NavigationTiming() : null;
            }
            catch (Exception)
            {
                // Optional telemetry cannot prevent navigation.
                return null;
            }
        }

        private async UniTask RestoreRouteOwnerAsync(ApplicationRoute route, GameScene navigationLoadingScene, bool restoreVisualOwner)
        {
            if (!restoreVisualOwner || _shutdownSource.IsCancellationRequested)
            {
                return;
            }

            CoverImmediateSafely();

            try
            {
                if (!_scenes.IsLoaded(route.Scene.Id) && !_states.ContainsKey(route))
                {
                    // A loading navigation releases the source before loading the target; bring it back under cover.
                    await LoadRouteStateAsync(route, null, _shutdownSource.Token);
                    await PrepareRouteStateAsync(route, _shutdownSource.Token);
                }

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

            await UnloadNavigationLoadingOwnerSafelyAsync(navigationLoadingScene);
            await RevealOrRestoreImmediateAsync();
        }

        private UniTask UnloadNavigationLoadingOwnerSafelyAsync(GameScene navigationLoadingScene)
        {
            return navigationLoadingScene == null
                ? UniTask.CompletedTask
                : UnloadSceneSafelyAsync(navigationLoadingScene.Id);
        }

        private async UniTask RevealOrRestoreImmediateAsync(float? revealDuration = null)
        {
            if (_shutdownSource.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await _transitions.RevealAsync(
                    revealDuration ?? _transitionConfig.RevealDuration, _shutdownSource.Token);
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
    }
}
