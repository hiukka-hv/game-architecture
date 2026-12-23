using Game.Bootstrap;
using System;
using Game.GameDebug;
using Game.Persistent.IAP;
using Game.Persistent.Network;
using Game.Rewards;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Advertising")]
    [DisallowMultipleComponent]
    public sealed class AdvertisingServiceInstaller :
        UnitySceneServiceInstaller
    {
        [Tooltip("Usually supplied by the game's feature set. Without one, Advertising is not installed.")]
        [SerializeField]
        private AdvertisingConfiguration configuration;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            configuration = overrides.Resolve(configuration);
        }

        protected override void ValidateConfiguration()
        {
            if (configuration != null)
            {
                configuration.Validate();
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            // No configuration: the game ships without ads, and consumers that ask for them optionally skip them.
            if (configuration == null)
            {
                return;
            }

            var module = new UnityAdvertisingModule(
                configuration,
                presentationGuardFactory: provider =>
                    new GameAdvertisingPresentationGuard(
                        provider.GetRequiredService<
                            IMainThreadDispatcher>(),
                        provider.GetRequiredService<IGameClock>(),
                        provider.GetService<IInputService>(),
                        provider.GetService<IAudioSuspension>()));

            module.ConfigureServices(services);

            // Removed ad formats; the access policy blocks them only when the configuration uses AdRemovalPolicyFactory.
            services.AddSingleton(new AdRemoval());
            services.AddSingleton(provider => new GameRewardedAds(
                provider.GetRequiredService<IAdvertisingService>(),
                provider.GetRequiredService<IAdvertisingCatalog>(),
                provider.GetRequiredService<AdRemoval>()));
            services.AddSingletonToCollection<IGameDebugSection>(provider => new AdsDebugSection(
                provider.GetRequiredService<AdRemoval>(), provider.GetRequiredService<IAdvertisingCatalog>()));
            if (configuration.AccessPolicyFactory is AdRemovalPolicyFactory removal)
            {
                services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new AdRemovalEntitlementSync(
                    provider.GetRequiredService<AdRemoval>(),
                    provider.GetService<GameIAPEntitlementRepository>(),
                    removal.RemovedByPurchase,
                    provider.GetRequiredService<IMainThreadDispatcher>(),
                    provider.GetRequiredService<ILogService>()));

                // A pack can remove ads too: its remove_ads reward is saved and applied like the entitlement.
                var rewardHandler = new AdRemovalRewardHandler();
                services.AddSingletonToCollection<IRewardHandler>(provider => rewardHandler);
                services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(provider => rewardHandler);
                services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new AdRemovalProgressSync(
                    provider.GetRequiredService<AdRemoval>(),
                    provider.GetService<GamePlayerProgressService>(),
                    removal.RemovedByPurchase));
            }

            services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new AdvertisingFailureLog(
                provider.GetRequiredService<IAdvertisingService>(), provider.GetRequiredService<ILogService>()));

            // Same dependency shape as Analytics recovery: Persistent always
            // installs Network, so the connectivity gate is required.
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => new AdvertisingRecoveryCoordinator(
                    provider.GetRequiredService<IAdvertisingService>(),
                    provider.GetRequiredService<IAdvertisingCatalog>(),
                    provider.GetRequiredService<IConnectivityGate>(),
                    provider.GetService<IUnityLifecycle>(),
                    provider.GetRequiredService<ILogService>()));
        }

    }
}
