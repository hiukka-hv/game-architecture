using System;
using System.Collections.Generic;
using Game.Bootstrap;
using Game.Persistent.ApplicationUi.Connectivity;
using Game.Persistent.ApplicationUi.InAppNotifications;
using Game.Persistent.Network;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi
{
    [AddComponentMenu("Game/Persistent Services/Application UI")]
    [DisallowMultipleComponent]
    public sealed class ApplicationUiServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(LocalizationServiceInstaller),
                typeof(NetworkServiceInstaller),
                typeof(SchedulerServiceInstaller)
            };

        [SerializeField]
        private ApplicationUiMount applicationUiMount;

        [SerializeField]
        private InAppNotificationConfig notificationConfig;

        [SerializeField]
        private ConnectivityPresentationConfig connectivityPresentationConfig;

        private UnityUIScope applicationUiScope;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            notificationConfig = overrides.Resolve(notificationConfig);
            connectivityPresentationConfig = overrides.Resolve(connectivityPresentationConfig);
            applicationUiScope = applicationUiMount != null && applicationUiMount.Instance != null
                ? applicationUiMount.Instance.GetComponent<UnityUIScope>()
                : null;
        }

        protected override void ValidateConfiguration()
        {
            Require(applicationUiMount, nameof(applicationUiMount));
            Require(applicationUiScope, "UnityUIScope on the mounted application UI");
            Require(notificationConfig, nameof(notificationConfig)).Validate();
            Require(
                connectivityPresentationConfig,
                nameof(connectivityPresentationConfig)).Validate();

            if (applicationUiScope.gameObject.scene != gameObject.scene)
            {
                throw new InvalidOperationException(
                    "Application UI scope must belong to the Persistent scene.");
            }

        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton(notificationConfig);
            services.AddSingleton(connectivityPresentationConfig);
            services.AddSingleton<InAppNotificationService>();
            services.AddSingleton<IInAppNotificationService>(
                provider => provider.GetRequiredService<
                    InAppNotificationService>());
            services.AddSingleton<ApplicationConnectivityRequirement>(
                provider => new ApplicationConnectivityRequirement(
                    provider.GetRequiredService<IConnectivityGate>()));
            services.AddSingleton<IApplicationConnectivityRequirement>(
                provider => provider.GetRequiredService<
                    ApplicationConnectivityRequirement>());
            services.AddSingleton<ApplicationUiScopeLifetime>(
                provider => new ApplicationUiScopeLifetime(
                    applicationUiScope,
                    provider));
            services.AddSingleton<ConnectivityPresentationCoordinator>(
                provider => new ConnectivityPresentationCoordinator(
                    provider.GetRequiredService<IInAppNotificationService>(),
                    provider.GetRequiredService<IConnectivityGate>(),
                    provider.GetRequiredService<IScheduler>(),
                    connectivityPresentationConfig));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    ApplicationUiScopeLifetime>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    ApplicationConnectivityRequirement>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    ConnectivityPresentationCoordinator>());
        }
    }
}
