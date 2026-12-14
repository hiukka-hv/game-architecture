using Game.Bootstrap;
using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using Game.Persistent.Network;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent
{
    [AddComponentMenu(
        "Game/Persistent Services/Remote Config")]
    [DisallowMultipleComponent]
    public sealed class RemoteConfigServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SaveServiceInstaller)
            };

        [SerializeField]
        private RemoteConfigConfig config;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            config = overrides.Resolve(config);
        }

        protected override void ValidateConfiguration()
        {
            Require(config, nameof(config)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityRemoteConfigModule(config)
                .ConfigureServices(services);

            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider =>
                {
                    IApplicationRouteNavigator routes =
                        provider.GetService<IApplicationRouteNavigator>();
                    ApplicationRoutingConfig routing =
                        provider.GetService<ApplicationRoutingConfig>();
                    IConnectivityGate connectivity =
                        provider.GetService<IConnectivityGate>();

                    // Safe point: settled on the initial (menu) route and
                    // online. Without routing services nothing is safe, so
                    // the refresher stays idle.
                    return new RemoteConfigResumeRefresher(
                        provider.GetRequiredService<IRemoteConfigService>(),
                        provider.GetRequiredService<IUnityLifecycle>(),
                        () => routes != null &&
                            routing != null &&
                            !routes.IsNavigating &&
                            routes.CurrentRoute == routing.InitialRoute &&
                            (connectivity == null || connectivity.Current.IsOnline),
                        provider.GetRequiredService<ILogService>());
                });
        }
    }
}
