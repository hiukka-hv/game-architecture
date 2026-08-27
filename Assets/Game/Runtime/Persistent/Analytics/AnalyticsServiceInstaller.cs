using System;
using System.Collections.Generic;
using Game.Persistent.Network;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Analytics")]
    [DisallowMultipleComponent]
    public sealed class AnalyticsServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> BaseDependencies =
            Array.Empty<Type>();

        private static readonly IReadOnlyList<Type>
            OperationalPolicyDependencies =
                new[]
                {
                    typeof(NetworkServiceInstaller),
                    typeof(RemoteConfigServiceInstaller)
                };

        [SerializeField]
        private AnalyticsConfig config;

        [Tooltip(
            "Project analytics adapter. Collection follows the assigned " +
            "Analytics Config and is enabled by default.")]
        [SerializeField]
        private UnityAnalyticsProviderFactoryAsset providerFactory;

        [Tooltip(
            "Optional Game-owned operational collection switch. When " +
            "assigned, Network and Remote Config update Analytics without " +
            "coupling their reusable modules.")]
        [SerializeField]
        private BoolVariable operationalCollectionEnabled;

        public override IReadOnlyList<Type> Dependencies =>
            operationalCollectionEnabled == null
                ? BaseDependencies
                : OperationalPolicyDependencies;

        protected override void ValidateConfiguration()
        {
            AnalyticsConfig requiredConfig =
                Require(config, nameof(config));
            requiredConfig.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredConfig);
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityAnalyticsModule(config, providerFactory)
                .ConfigureServices(services);

            if (operationalCollectionEnabled == null)
            {
                return;
            }

            services.AddSingleton(operationalCollectionEnabled);
            services.AddSingleton<AnalyticsCollectionPolicyCoordinator>(
                provider => new AnalyticsCollectionPolicyCoordinator(
                    config.CollectionEnabled,
                    operationalCollectionEnabled,
                    provider.GetRequiredService<IAnalyticsService>(),
                    provider.GetRequiredService<IRemoteConfigService>(),
                    provider.GetRequiredService<IConnectivityGate>(),
                    provider.GetRequiredService<ILogService>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    AnalyticsCollectionPolicyCoordinator>());
        }
    }
}
