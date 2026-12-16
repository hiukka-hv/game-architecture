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

        private async UniTask RunNavigationAsync(NavigationAttempt attempt, CancellationToken cancellationToken)
        {
            ApplicationRoute targetRoute = attempt.Target;
            NavigationTiming timing = attempt.Timing;
            IProgress<float> progress = null;

            if (attempt.LoadingScene != null)
            {
                timing?.Begin("loadingOwner");
                attempt.OwnerEntered = true;
                await EnterNavigationLoadingOwnerAsync(
                    attempt.Source,
                    attempt.LoadingScene,
                    targetRoute.LoadingMessageKey,
                    timing,
                    (attempt.CoverDuration, attempt.RevealDuration),
                    cancellationToken);
                progress = new RouteSceneLoadingProgress(_config, _loading, targetRoute.LoadingMessageKey);
            }

            timing?.Begin("load");
            await LoadRouteStateAsync(targetRoute, progress, cancellationToken);

            if (attempt.LoadingScene == null)
            {
                await EnsureCoveredAsync(attempt, cancellationToken);
            }

            timing?.Begin("prepare");
            await PrepareRouteStateAsync(targetRoute, cancellationToken);

            if (attempt.LoadingScene != null)
            {
                _loading.ReportProgress(_config.NavigationPreparationCompleteProgress, targetRoute.LoadingMessageKey);
            }

            await EnsureCoveredAsync(attempt, cancellationToken);

            timing?.Begin("commit");
            cancellationToken.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(targetRoute.Scene.Id, cancellationToken);

            CurrentRoute = targetRoute;
            attempt.Committed = true;

            if (attempt.LoadingScene != null)
            {
                _loading.ReportProgress(1f, targetRoute.LoadingMessageKey);
            }

            timing?.Begin("cleanup");
            await ReleaseExitedRouteIfRequiredAsync(attempt.Source);
            await UnloadNavigationLoadingOwnerSafelyAsync(attempt.LoadingScene);
            timing?.Revealing();
            timing?.Begin("reveal");
            await RevealOrRestoreImmediateAsync(attempt.RevealDuration);
            attempt.Covered = false;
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
                await ReleaseExitedRouteIfRequiredAsync(attempt.Source);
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
            public string Outcome { get; set; } = "completed";
        }

        private async UniTask EnterNavigationLoadingOwnerAsync(
            ApplicationRoute sourceRoute,
            GameScene navigationLoadingScene,
            string messageKey,
            NavigationTiming timing,
            (float Cover, float Reveal) transitionTiming,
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

            await _transitions.CoverAsync(transitionTiming.Cover, cancellationToken);
            timing?.Covered();

            cancellationToken.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(navigationLoadingScene.Id, cancellationToken);

            await _loading.ShowAsync(cancellationToken);

            if (!_scenes.IsLoaded(sourceRoute.Scene.Id))
            {
                throw new InvalidOperationException(
                    $"Source route scene '{sourceRoute.Scene.Id}' was " +
                    "released before the target route committed.");
            }

            timing?.Revealing();
            await _transitions.RevealAsync(transitionTiming.Reveal, cancellationToken);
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
