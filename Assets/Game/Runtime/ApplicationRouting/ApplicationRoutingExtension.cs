using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.ApplicationRouting
{
    /// <summary>
    /// Routes and overrides a game adds to the shell's routing, and the shell defaults it replaces.
    /// A null replacement keeps the shell's value.
    /// </summary>
    public sealed class ApplicationRoutingExtension
    {
        public ApplicationRoutingExtension(
            IReadOnlyList<ApplicationRoute> routes,
            IReadOnlyList<ApplicationRouteTransition> routeOverrides,
            ApplicationRoute playRoute = null,
            GameScene startupLoadingScene = null,
            GameScene navigationLoadingScene = null,
            ApplicationRoute initialRoute = null)
        {
            Routes = routes ?? throw new ArgumentNullException(nameof(routes));
            RouteOverrides = routeOverrides ?? throw new ArgumentNullException(nameof(routeOverrides));
            PlayRoute = playRoute;
            StartupLoadingScene = startupLoadingScene;
            NavigationLoadingScene = navigationLoadingScene;
            InitialRoute = initialRoute;
        }

        public IReadOnlyList<ApplicationRoute> Routes { get; }

        public IReadOnlyList<ApplicationRouteTransition> RouteOverrides { get; }

        public ApplicationRoute PlayRoute { get; }

        public GameScene StartupLoadingScene { get; }

        public GameScene NavigationLoadingScene { get; }

        public ApplicationRoute InitialRoute { get; }

        public bool IsEmpty =>
            Routes.Count == 0 && RouteOverrides.Count == 0 && PlayRoute == null &&
            StartupLoadingScene == null && NavigationLoadingScene == null && InitialRoute == null;
    }
}
