using System;
using System.Collections.Generic;
using Game.Persistent.Network;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Privacy;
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

        private static readonly IReadOnlyList<Type>
            PrivacyPolicyDependencies =
                new[] { typeof(PrivacyServiceInstaller) };

        private static readonly IReadOnlyList<Type>
            OperationalAndPrivacyPolicyDependencies =
                new[]
                {
                    typeof(NetworkServiceInstaller),
                    typeof(RemoteConfigServiceInstaller),
                    typeof(PrivacyServiceInstaller)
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

        [Tooltip(
            "Optional catalog-backed Privacy purpose. When assigned, " +
            "Analytics fails closed until that purpose is collectable.")]
        [SerializeField]
        private PrivacyPurposeReference privacyPurpose;

        public override IReadOnlyList<Type> Dependencies =>
            operationalCollectionEnabled != null
                ? privacyPurpose.IsEmpty
                    ? OperationalPolicyDependencies
                    : OperationalAndPrivacyPolicyDependencies
                : privacyPurpose.IsEmpty
                    ? BaseDependencies
                    : PrivacyPolicyDependencies;

        protected override void ValidateConfiguration()
        {
            AnalyticsConfig requiredConfig =
                Require(config, nameof(config));
            requiredConfig.Validate();
            Require(providerFactory, nameof(providerFactory))
                .Validate(requiredConfig);

            if (!privacyPurpose.IsEmpty)
            {
                privacyPurpose.RequirePurposeId();
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityAnalyticsModule(config, providerFactory)
                .ConfigureServices(services);

            bool hasOperationalPolicy =
                operationalCollectionEnabled != null;
            bool hasPrivacyPolicy = !privacyPurpose.IsEmpty;

            if (!hasOperationalPolicy && !hasPrivacyPolicy)
            {
                return;
            }

            if (hasOperationalPolicy)
            {
                services.AddSingleton(operationalCollectionEnabled);
            }

            services.AddSingleton<AnalyticsCollectionPolicyCoordinator>(
                provider => new AnalyticsCollectionPolicyCoordinator(
                    config.CollectionEnabled,
                    operationalCollectionEnabled,
                    hasPrivacyPolicy
                        ? provider.GetRequiredService<
                            IPrivacyConsentService>()
                        : null,
                    hasPrivacyPolicy
                        ? privacyPurpose.RequirePurposeId()
                        : null,
                    provider.GetRequiredService<IAnalyticsService>(),
                    provider.GetRequiredService<ILogService>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    AnalyticsCollectionPolicyCoordinator>());

            if (!hasOperationalPolicy)
            {
                return;
            }

            services.AddSingleton<AnalyticsConnectivityRecoveryCoordinator>(
                provider => new AnalyticsConnectivityRecoveryCoordinator(
                    provider.GetRequiredService<
                        AnalyticsCollectionPolicyCoordinator>(),
                    provider.GetRequiredService<IAnalyticsService>(),
                    provider.GetRequiredService<IRemoteConfigService>(),
                    provider.GetRequiredService<IConnectivityGate>(),
                    provider.GetRequiredService<ILogService>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    AnalyticsConnectivityRecoveryCoordinator>());
        }
    }
}
