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
                if (state.OwnsLeases)
                {
                    throw new InvalidOperationException($"Application route '{route.Id}' owns content but its scene is no longer loaded.");
                }

                state.IsPrepared = false;
                await LoadContentAsync(route, state, cancellationToken);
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
                // The scene never initialized, so its content can go now; a failure stays for shutdown to retry.
                await ReleaseContentAsync(route, state);
                if (state.OwnsLeases || _scenes.IsLoaded(route.Scene.Id))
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
                await PrepareSceneAsync(route, cancellationToken);
                await PrepareContributorsAsync(route, state, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                state.IsPrepared = true;
            }
            catch (Exception prepareException)
            {
                await RollBackPreparationAsync(route, prepareException);
                throw;
            }
        }

        private async UniTask PrepareSceneAsync(ApplicationRoute route, CancellationToken cancellationToken)
        {
            string sceneId = route.Scene.Id;
            cancellationToken.ThrowIfCancellationRequested();

            if (!_scenes.IsInitialized(sceneId))
            {
                await _scenes.PrepareAsync(sceneId, false, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!_scenes.IsLoaded(sceneId) || !_scenes.IsContentActivated(sceneId) || !_scenes.IsInitialized(sceneId))
            {
                throw new InvalidOperationException(
                    $"Application route '{route.Id}' scene preparation did not establish readiness.");
            }
        }

        private async UniTask LoadContentAsync(ApplicationRoute route, RouteState state, CancellationToken cancellationToken)
        {
            for (int index = 0; index < _contentLoaders.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IApplicationRouteContentLoader loader = _contentLoaders[index];
                if (!loader.AppliesTo(route))
                {
                    continue;
                }

                IApplicationRouteLease lease = await loader.LoadContentAsync(route, cancellationToken);
                if (lease == null)
                {
                    throw new InvalidOperationException(
                        $"Route content loader '{loader.GetType().FullName}' returned no lease for route '{route.Id}'.");
                }

                // Own a returned lease before observing cancellation so rollback can release it.
                state.ContentLeases.Add(lease);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        // Releases content leases in reverse order and logs each failure; returns the failures.
        private async UniTask<List<Exception>> ReleaseContentAsync(ApplicationRoute route, RouteState state)
        {
            if (state.ContentLeases.Count == 0)
            {
                return new List<Exception>();
            }

            List<Exception> failures = await ReleaseLeasesAsync(state, state.ContentLeases);
            foreach (Exception failure in failures)
            {
                LogCleanupFailureSafely($"Releasing application route '{route.Id}' content failed.", failure);
            }

            RefreshPendingCleanup();
            return failures;
        }

        private async UniTask PrepareContributorsAsync(
            ApplicationRoute route,
            RouteState state,
            CancellationToken cancellationToken)
        {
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
        }

        /// <summary>Releases a half-prepared route; when that also fails, both failures are reported together.</summary>
        private async UniTask RollBackPreparationAsync(ApplicationRoute route, Exception prepareException)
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

            if (cleanupExceptions.Count == 0)
            {
                return;
            }

            var failures = new List<Exception> { prepareException };
            failures.AddRange(cleanupExceptions);
            throw new AggregateException($"Preparing application route '{route.Id}' and its rollback both failed.", failures);
        }

        private async UniTask ReleaseExitedRouteIfRequiredAsync(ApplicationRoute route)
        {
            if (route.Retention == ApplicationRouteRetention.RetainUntilShutdown)
            {
                return;
            }

            await ReleaseRouteStateSafelyAsync(route, true);
            await UnloadReleasedRouteAssetsAsync();
        }

        // Releases the source of a loading navigation before the target loads; returns whether its scene is gone.
        private async UniTask<bool> ReleaseExitedRouteBeforeLoadAsync(ApplicationRoute route)
        {
            if (route.Retention == ApplicationRouteRetention.RetainUntilShutdown)
            {
                return false;
            }

            await ReleaseExitedRouteIfRequiredAsync(route);
            return !_scenes.IsLoaded(route.Scene.Id);
        }

        // Runs in the covered cleanup stage, after the exited route scene is released and before
        // reveal: its assets can stay in memory while their bundle remains open, and the unload
        // hitch is hidden by the cover.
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
                exceptions = await ReleaseLeasesAsync(state, state.Leases);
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

            // Content outlives the scene that reads it; a scene that failed to unload keeps its content.
            bool sceneGone = !unloadScene || !_scenes.IsLoaded(route.Scene.Id);
            if (state != null && sceneGone)
            {
                exceptions.AddRange(await ReleaseContentAsync(route, state));
                if (state.ContentLeases.Count > 0)
                {
                    return exceptions;
                }
            }

            // SceneService may retain a failed unload for shutdown. Block route re-entry while it owns that scene.
            if (sceneGone)
            {
                _states.Remove(route);
            }

            return exceptions;
        }

        private async UniTask<List<Exception>> ReleaseLeasesAsync(RouteState state, List<IApplicationRouteLease> leases)
        {
            List<Exception> exceptions = new List<Exception>();
            state.PendingCleanupFailure = null;

            for (int index = leases.Count - 1;
                 index >= 0;
                 index--)
            {
                IApplicationRouteLease lease = leases[index];
                Exception failure = null;
                try
                {
                    await lease.ReleaseAsync(CancellationToken.None);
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
                if (state.IsReleasing && state.OwnsLeases)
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

        // Callers may hold a bundle copy of a registered route; everything after this point (route
        // states, contributors, CurrentRoute) compares by reference against the registered instance.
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
    }
}
