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

        private async UniTask EnterInitialRouteCoreAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (CurrentRoute != null)
            {
                RequireInitialRouteHandoffCompleted();
                return;
            }

            RouteState state = RequirePreparedState(InitialRoute);
            try
            {
                await CommitInitialRouteAsync(state, cancellationToken);
            }
            catch (Exception exception)
            {
                // CurrentRoute is set only by CommitInitialRouteAsync once activation is committed.
                if (CurrentRoute != null)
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

        private void RequireInitialRouteHandoffCompleted()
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
        }

        // The startup loading screen covers the hand-off: the initial route is entered under it, then it fades out
        // and its scene unloads. The transition opens only if something else left it covered.
        private async UniTask CommitInitialRouteAsync(RouteState state, CancellationToken cancellationToken)
        {
            RequireInitialRouteReady(state);
            _transitionConfig.Validate();
            float revealDuration = _transitionConfig.RevealDuration;
            cancellationToken.ThrowIfCancellationRequested();
            await _scenes.SetAsActiveSceneAsync(state.Route.Scene.Id, cancellationToken);

            // Activation is committed even when the caller cancels during its settlement.
            CurrentRoute = state.Route;

            await HideStartupLoadingAsync();
            Exception unloadFailure = await TryUnloadSceneAsync(_config.StartupLoadingScene.Id);
            if (unloadFailure != null)
            {
                ExceptionDispatchInfo.Capture(unloadFailure).Throw();
            }

            if (_shutdownSource.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (_transitions.IsCovered)
            {
                await RevealInitialRouteAsync(revealDuration, cancellationToken);
            }

            _initialRouteHandoffCompleted = true;
        }

        private async UniTask HideStartupLoadingAsync()
        {
            if (_shutdownSource.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await SettleFramesAsync(_shutdownSource.Token);
                await _loading.HideAsync(_shutdownSource.Token);
            }
            catch (Exception exception) when (!_shutdownSource.IsCancellationRequested)
            {
                LogCleanupFailureSafely("Hiding the startup loading screen failed; its scene unloads anyway.", exception);
            }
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
                throw new InvalidOperationException(
                    $"Startup loading scene '{loadingSceneId}' is not ready to hand off the initial route.");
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
    }
}
