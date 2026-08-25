using System;
using System.Collections.Generic;
using Game.Persistent.ApplicationUi.InAppNotifications;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Network;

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
        private UnityUIScope applicationUiScope;

        [SerializeField]
        private InAppNotificationConfig notificationConfig;

        [LocalizationKey]
        [SerializeField]
        private string noNetworkInterfaceMessageKey =
            "ui.system.network.no_connection";

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(applicationUiScope, nameof(applicationUiScope));
            Require(notificationConfig, nameof(notificationConfig)).Validate();

            if (applicationUiScope.gameObject.scene != gameObject.scene)
            {
                throw new InvalidOperationException(
                    "Application UI scope must belong to the Persistent scene.");
            }

            if (string.IsNullOrWhiteSpace(noNetworkInterfaceMessageKey))
            {
                throw new InvalidOperationException(
                    "No-network localization key is required.");
            }
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton(notificationConfig);
            services.AddSingleton<InAppNotificationService>();
            services.AddSingleton<IInAppNotificationService>(
                provider => provider.GetRequiredService<
                    InAppNotificationService>());
            services.AddSingleton<ApplicationUiScopeLifetime>(
                provider => new ApplicationUiScopeLifetime(
                    applicationUiScope,
                    provider));
            services.AddSingleton<ConnectivityNotificationSynchronizer>(
                provider => new ConnectivityNotificationSynchronizer(
                    provider.GetRequiredService<IInAppNotificationService>(),
                    provider.GetRequiredService<INetworkStatus>(),
                    noNetworkInterfaceMessageKey));
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    ApplicationUiScopeLifetime>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    ConnectivityNotificationSynchronizer>());
        }
    }
}
