using Game.Bootstrap;
using System;
using System.Collections.Generic;
using Game.Persistent.Analytics.Consent;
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
            "Project analytics adapter, usually supplied by the game's feature set. " +
            "Without one, Analytics is not installed.")]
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

        [Tooltip(
            "Optional Analytics-owned consent presentation. Leave empty " +
            "when Analytics does not collect an app-owned Privacy decision.")]
        [SerializeField]
        private AnalyticsConsentPresentationConfig consentPresentationConfig;

        public override IReadOnlyList<Type> Dependencies =>
            operationalCollectionEnabled != null
                ? privacyPurpose.IsEmpty
                    ? OperationalPolicyDependencies
                    : OperationalAndPrivacyPolicyDependencies
                : privacyPurpose.IsEmpty
                    ? BaseDependencies
                    : PrivacyPolicyDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            config = overrides.Resolve(config);
            providerFactory = overrides.Resolve(providerFactory);
            operationalCollectionEnabled = overrides.Resolve(operationalCollectionEnabled);
            consentPresentationConfig = overrides.Resolve(consentPresentationConfig);
        }

        protected override void ValidateConfiguration()
        {
            AnalyticsConfig requiredConfig =
                Require(config, nameof(config));
            requiredConfig.Validate();
            if (providerFactory != null)
            {
                providerFactory.Validate(requiredConfig);
            }

            if (!privacyPurpose.IsEmpty)
            {
                privacyPurpose.RequirePurposeId();
            }

            if (requiredConfig.ConsentMode == AnalyticsConsentMode.AlwaysAsk && privacyPurpose.IsEmpty)
            {
                throw new InvalidOperationException(
                    "Analytics consent mode AlwaysAsk requires a Privacy purpose on the Analytics installer.");
            }

            if (consentPresentationConfig != null)
            {
                if (privacyPurpose.IsEmpty)
                {
                    throw new InvalidOperationException(
                        "Analytics consent presentation requires a Privacy " +
                        "purpose.");
                }

                consentPresentationConfig.Validate();
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            // No provider: the game ships without analytics, so nothing asks for consent, and observers that ask
            // for analytics optionally skip it.
            if (providerFactory == null)
            {
                AddConsentRequirement(services, null);
                return;
            }

            bool hasPrivacyPolicy = AsksForConsent(config.ConsentMode, !privacyPurpose.IsEmpty);
            AddConsentRequirement(services, hasPrivacyPolicy ? consentPresentationConfig : null);

            new UnityAnalyticsModule(config, providerFactory)
                .ConfigureServices(services);

            ITrackingPermission trackingPermission = providerFactory.CreateTrackingPermission();
            if (trackingPermission != null)
            {
                services.AddSingleton(trackingPermission);
            }

            bool hasOperationalPolicy =
                operationalCollectionEnabled != null;

            if (!hasOperationalPolicy && !hasPrivacyPolicy)
            {
                return;
            }

            AddCollectionPolicy(services, hasOperationalPolicy, hasPrivacyPolicy);

            if (!hasOperationalPolicy)
            {
                return;
            }

            AddConnectivityRecovery(services);
        }

        /// <summary>Only AlwaysAsk gates collection on the Privacy purpose and shows the consent prompt.</summary>
        internal static bool AsksForConsent(AnalyticsConsentMode mode, bool hasPrivacyPurpose)
        {
            return mode == AnalyticsConsentMode.AlwaysAsk && hasPrivacyPurpose;
        }

        private void AddConsentRequirement(ServiceCollection services, AnalyticsConsentPresentationConfig presentation)
        {
            if (presentation != null)
            {
                services.AddSingleton(presentation);
            }

            services.AddSingleton<AnalyticsConsentRequirement>(
                provider => presentation == null
                    ? new AnalyticsConsentRequirement()
                    : new AnalyticsConsentRequirement(
                        privacyPurpose.RequirePurposeId(),
                        provider.GetRequiredService<
                            IPrivacyConsentService>(),
                        provider.GetRequiredService<
                            IPrivacyConsentDecisionService>()));
            services.AddSingleton<IAnalyticsConsentRequirement>(
                provider => provider.GetRequiredService<
                    AnalyticsConsentRequirement>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    AnalyticsConsentRequirement>());
        }

        private void AddCollectionPolicy(
            ServiceCollection services, bool hasOperationalPolicy, bool hasPrivacyPolicy)
        {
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
        }

        private static void AddConnectivityRecovery(ServiceCollection services)
        {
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
