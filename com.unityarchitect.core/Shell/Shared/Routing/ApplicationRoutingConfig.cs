using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.ApplicationRouting
{
    [CreateAssetMenu(
        fileName = "ApplicationRoutingConfig",
        menuName = "Unity Architect/Application Routing/Config")]
    public sealed class ApplicationRoutingConfig : ScriptableObject
    {
        [Header("Loading Owners")]
        [SerializeField]
        private GameScene startupLoadingScene;

        [Tooltip(
            "Optional scene that owns loading presentation between routes. " +
            "When omitted, the current route remains visible while the " +
            "inactive target scene loads, then the shared transition covers " +
            "target preparation and commit.")]
        [SerializeField]
        private GameScene navigationLoadingScene;

        [Header("Routes")]
        [SerializeField]
        private ApplicationRoute initialRoute;

        [SerializeField]
        private ApplicationRoute[] routes = Array.Empty<ApplicationRoute>();

        [Tooltip("Where the Menu's Play button goes. Empty hides the button; a feature set usually supplies it.")]
        [SerializeField]
        private ApplicationRoute playRoute;

        [Header("Route Overrides")]
        [Tooltip("Directional pairs only. Pairs not listed use Navigation Loading. " +
                 "Overrides change loading presentation, not permission to navigate.")]
        [SerializeField]
        private ApplicationRouteTransition[] routeOverrides = Array.Empty<ApplicationRouteTransition>();

        [Header("Navigation Progress Weights")]
        [Tooltip(
            "Relative weight of target scene loading. Weights are normalized " +
            "automatically and must all be finite positive values.")]
        [SerializeField]
        [Min(0.0001f)]
        private float sceneLoadProgressWeight = 65f;

        [Tooltip(
            "Relative weight of scene preparation and route contributors.")]
        [SerializeField]
        [Min(0.0001f)]
        private float routePreparationProgressWeight = 20f;

        [Tooltip(
            "Relative weight reserved for committing and revealing the new " +
            "route so progress does not reach 100% before ownership changes.")]
        [SerializeField]
        [Min(0.0001f)]
        private float routeCommitProgressWeight = 15f;

        public GameScene StartupLoadingScene => startupLoadingScene;

        public GameScene NavigationLoadingScene => navigationLoadingScene;

        public ApplicationRoute InitialRoute => initialRoute;

        /// <summary>The route that starts a game, or null while the application has none.</summary>
        public ApplicationRoute PlayRoute => playRoute;

        public IReadOnlyList<ApplicationRoute> GetRoutes()
        {
            return Array.AsReadOnly(
                (ApplicationRoute[])(routes ?? Array.Empty<ApplicationRoute>()).Clone());
        }

        public bool Contains(ApplicationRoute route)
        {
            return TryGetRegistered(route, out _);
        }

        /// <summary>
        /// Finds the registered instance for a route, matching the same object or the same stable id. In a
        /// player build, content in an Addressables bundle holds its own copy of a route asset that the
        /// built-in Bootstrap scene also references, so identity across that boundary is the id.
        /// </summary>
        public bool TryGetRegistered(ApplicationRoute route, out ApplicationRoute registered)
        {
            registered = null;
            if (route == null || routes == null)
            {
                return false;
            }

            for (int index = 0; index < routes.Length; index++)
            {
                if (ReferenceEquals(routes[index], route))
                {
                    registered = routes[index];
                    return true;
                }
            }

            if (string.IsNullOrEmpty(route.Id))
            {
                return false;
            }

            for (int index = 0; index < routes.Length; index++)
            {
                if (routes[index] != null &&
                    string.Equals(routes[index].Id, route.Id, StringComparison.Ordinal))
                {
                    registered = routes[index];
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// This config when nothing is added, otherwise an unsaved copy that includes the additions. Its initial and
        /// play routes are the registered instances: a feature set in a bundle holds its own copy of a route this
        /// config also lists.
        /// </summary>
        internal ApplicationRoutingConfig CreateExtended(ApplicationRoutingExtension extension)
        {
            if (extension == null)
            {
                throw new ArgumentNullException(nameof(extension));
            }

            if (extension.IsEmpty)
            {
                return this;
            }

            ApplicationRoutingConfig extended = Instantiate(this);
            extended.name = name;
            extended.hideFlags = HideFlags.DontSave;
            extended.routes = Append(routes, extension.Routes);
            extended.routeOverrides = Append(routeOverrides, extension.RouteOverrides);
            extended.playRoute = extended.RegisteredOr(extension.PlayRoute != null ? extension.PlayRoute : playRoute);
            extended.startupLoadingScene = extension.StartupLoadingScene != null
                ? extension.StartupLoadingScene
                : startupLoadingScene;
            extended.navigationLoadingScene = extension.NavigationLoadingScene != null
                ? extension.NavigationLoadingScene
                : navigationLoadingScene;
            extended.initialRoute =
                extended.RegisteredOr(extension.InitialRoute != null ? extension.InitialRoute : initialRoute);
            return extended;
        }

        private ApplicationRoute RegisteredOr(ApplicationRoute route) =>
            TryGetRegistered(route, out ApplicationRoute registered) ? registered : route;

        private static bool IsSame(ApplicationRoute first, ApplicationRoute second) =>
            ReferenceEquals(first, second) ||
            first != null && second != null && string.Equals(first.Id, second.Id, StringComparison.Ordinal);

        private static bool IsSame(GameScene first, GameScene second) =>
            ReferenceEquals(first, second) ||
            string.Equals(first.Id, second.Id, StringComparison.Ordinal) &&
            string.Equals(first.Address, second.Address, StringComparison.Ordinal) &&
            first.Persistent == second.Persistent;

        private static T[] Append<T>(T[] existing, IReadOnlyList<T> additions)
        {
            var result = new List<T>(existing ?? Array.Empty<T>());
            result.AddRange(additions);
            return result.ToArray();
        }

        internal float ScaleNavigationSceneProgress(float sceneProgress)
        {
            return Mathf.Clamp01(sceneProgress) *
                (sceneLoadProgressWeight / GetProgressWeightTotal());
        }

        internal GameScene ResolveNavigationLoadingScene(ApplicationRoute from, ApplicationRoute to)
        {
            ApplicationRouteTransition entry = FindRouteOverride(from, to);
            return entry != null ? entry.LoadingScene : navigationLoadingScene;
        }

        /// <summary>The pair's own cover and reveal times, or the given defaults when it has none.</summary>
        internal (float Cover, float Reveal) ResolveTransitionTiming(
            ApplicationRoute from, ApplicationRoute to, float defaultCover, float defaultReveal)
        {
            ApplicationRouteTransition entry = FindRouteOverride(from, to);
            return entry != null && entry.CustomTiming
                ? (entry.CoverDuration, entry.RevealDuration)
                : (defaultCover, defaultReveal);
        }

        private ApplicationRouteTransition FindRouteOverride(ApplicationRoute from, ApplicationRoute to)
        {
            if (routeOverrides == null)
            {
                return null;
            }

            foreach (ApplicationRouteTransition entry in routeOverrides)
            {
                if (entry != null && IsSame(entry.FromRoute, from) && IsSame(entry.ToRoute, to))
                {
                    return entry;
                }
            }

            return null;
        }

        internal float NavigationPreparationCompleteProgress =>
            (sceneLoadProgressWeight + routePreparationProgressWeight) /
            GetProgressWeightTotal();

        public void Validate()
        {
            ValidateLoadingScenes();
            ValidateProgressWeights();
            ValidateRoutes();
            ValidateRouteOverrides();
        }

        private void ValidateLoadingScenes()
        {
            RequireScene(startupLoadingScene, nameof(startupLoadingScene));

            if (navigationLoadingScene == null)
            {
                return;
            }

            navigationLoadingScene.Validate();

            if (string.Equals(startupLoadingScene.Id, navigationLoadingScene.Id, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Startup and navigation loading scenes must be distinct.");
            }
        }

        private void ValidateProgressWeights()
        {
            ValidateProgressWeight(sceneLoadProgressWeight, nameof(sceneLoadProgressWeight));
            ValidateProgressWeight(routePreparationProgressWeight, nameof(routePreparationProgressWeight));
            ValidateProgressWeight(routeCommitProgressWeight, nameof(routeCommitProgressWeight));

            if (float.IsInfinity(GetProgressWeightTotal()))
            {
                throw new InvalidOperationException(
                    "Application routing progress weights exceed the supported numeric range.");
            }
        }

        private void ValidateRoutes()
        {
            if (initialRoute == null)
            {
                throw new InvalidOperationException("Application routing has no initial route.");
            }

            if (routes == null || routes.Length == 0)
            {
                throw new InvalidOperationException("Application routing must contain at least one route.");
            }

            var routeIds = new HashSet<string>(StringComparer.Ordinal);
            var sceneIds = new HashSet<string>(StringComparer.Ordinal) { startupLoadingScene.Id };

            if (navigationLoadingScene != null)
            {
                sceneIds.Add(navigationLoadingScene.Id);
            }

            bool foundInitialRoute = false;

            for (int index = 0; index < routes.Length; index++)
            {
                ApplicationRoute route = routes[index];

                if (route == null)
                {
                    throw new InvalidOperationException($"Application route at index {index} is not assigned.");
                }

                route.Validate();

                if (!routeIds.Add(route.Id))
                {
                    throw new InvalidOperationException($"Application route id '{route.Id}' is duplicated.");
                }

                if (!sceneIds.Add(route.Scene.Id))
                {
                    throw new InvalidOperationException(
                        $"Application route scene id '{route.Scene.Id}' is duplicated or reserved by a loading owner.");
                }

                foundInitialRoute |= ReferenceEquals(route, initialRoute);
            }

            if (playRoute != null && !Contains(playRoute))
            {
                throw new InvalidOperationException(
                    $"Play route '{playRoute.name}' is not registered in the route list.");
            }

            if (!foundInitialRoute)
            {
                throw new InvalidOperationException(
                    $"Initial route '{initialRoute.name}' is not registered in the route list.");
            }
        }

        private void ValidateRouteOverrides()
        {
            if (routeOverrides == null)
            {
                return;
            }

            HashSet<(string, string)> pairs = new HashSet<(string, string)>();
            Dictionary<string, GameScene> loadingScenes = new Dictionary<string, GameScene>(StringComparer.Ordinal);
            if (navigationLoadingScene != null)
            {
                loadingScenes.Add(navigationLoadingScene.Id, navigationLoadingScene);
            }

            for (int index = 0; index < routeOverrides.Length; index++)
            {
                ApplicationRouteTransition entry = routeOverrides[index];
                if (entry == null || !Contains(entry.FromRoute) || !Contains(entry.ToRoute))
                {
                    throw new InvalidOperationException(
                        $"Route override {index + 1} must select From and To from the registered Routes.");
                }
                if (IsSame(entry.FromRoute, entry.ToRoute) ||
                    !pairs.Add((entry.FromRoute.Id, entry.ToRoute.Id)))
                {
                    throw new InvalidOperationException(
                        $"Route override '{entry.FromRoute.Id} -> {entry.ToRoute.Id}' is self-directed or duplicated.");
                }
                if (entry.CustomTiming && !(IsDuration(entry.CoverDuration) && IsDuration(entry.RevealDuration)))
                {
                    throw new InvalidOperationException(
                        $"Route override '{entry.FromRoute.Id} -> {entry.ToRoute.Id}' needs finite, non-negative " +
                        "cover and reveal times.");
                }
                if (entry.LoadingScene == null)
                {
                    continue;
                }

                entry.LoadingScene.Validate();
                string sceneId = entry.LoadingScene.Id;
                if (string.Equals(sceneId, startupLoadingScene.Id, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("A route override cannot use the startup loading scene.");
                }
                foreach (ApplicationRoute route in routes)
                {
                    if (string.Equals(sceneId, route.Scene.Id, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Override loading scene '{sceneId}' is also owned by route '{route.Id}'.");
                    }
                }
                if (loadingScenes.TryGetValue(sceneId, out GameScene existing) &&
                    !IsSame(existing, entry.LoadingScene))
                {
                    throw new InvalidOperationException($"Loading scene id '{sceneId}' has multiple descriptors.");
                }
                loadingScenes[sceneId] = entry.LoadingScene;
            }
        }

        private static bool IsDuration(float seconds) => seconds >= 0f && !float.IsInfinity(seconds);

        private static void RequireScene(
            GameScene scene,
            string fieldName)
        {
            if (scene == null)
            {
                throw new InvalidOperationException(
                    $"Application routing scene '{fieldName}' is not assigned.");
            }

            scene.Validate();
        }

        private float GetProgressWeightTotal()
        {
            return sceneLoadProgressWeight +
                routePreparationProgressWeight +
                routeCommitProgressWeight;
        }

        private static void ValidateProgressWeight(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value <= 0f)
            {
                throw new InvalidOperationException(
                    $"Application routing progress weight '{fieldName}' " +
                    "must be a finite positive value.");
            }
        }
    }
}
