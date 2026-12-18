using System;
using System.Collections.Generic;
using Game.Configuration;
using Game.Persistent;
using Game.Persistent.IAP;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Scene;
using Game.Bootstrap;
using UnityArchitect.Platforms.Unity.Save;

namespace Game.Tracking
{
    /// <summary>
    /// Turns what the shell's services already report into analytics events: ads, purchases, start-up loading and
    /// user properties. Rewards tracks its own earns and spends. Each observer is skipped when the game has no
    /// analytics or lacks the service it listens to. Templates add level tracking and features add user
    /// properties with <c>services.AddSingletonToCollection&lt;ITrackingUserPropertySource&gt;(…)</c>.
    /// </summary>
    [AddComponentMenu("Game/Persistent Services/Tracking")]
    [DisallowMultipleComponent]
    public sealed class TrackingServiceInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> InstallerDependencies = new[]
        {
            typeof(AnalyticsServiceInstaller), typeof(AdvertisingServiceInstaller), typeof(IAPServiceInstaller),
            typeof(PlayerProgressInstaller),
        };

        [SerializeField, Tooltip("Scenes that do not end the start-up loading: the shell's own scenes.")]
        private string[] shellScenes = { "bootstrap", "persistent", "splash", "loading", "navigation-loading" };

        [SerializeField, Tooltip("Placements, resource types and earn reasons; a game supplies its own through its " +
            "feature set's Configs. Empty uses the defaults.")]
        private TrackingConfig configuration;

        [SerializeField, SaveKey, Tooltip("Where feature open counts and first shows are saved.")]
        private string featureSaveKey = "tracking_features";

        public override IReadOnlyList<Type> Dependencies => InstallerDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            configuration = GameConfigOverrides.From(parentProvider).Resolve(configuration);
            if (configuration == null)
            {
                configuration = ScriptableObject.CreateInstance<TrackingConfig>();
            }
        }

        protected override void ValidateConfiguration()
        {
            configuration.Validate();
            SaveKeyValidator.Validate(featureSaveKey);
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton(configuration);
            services.AddSingleton(provider => new IapPromotionTracking(provider.GetService<IAnalyticsService>()));
            services.AddSingleton(_ => new AdTrackingPlacements());
            services.AddSingleton(provider => new FeatureTracking(provider.GetService<IAnalyticsService>(),
                provider.GetService<IVersionedSaveService>(), featureSaveKey, provider.GetService<ILogService>()));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                provider.GetRequiredService<FeatureTracking>());
            services.AddSingletonToCollection<ITrackingUserPropertySource>(provider =>
                new DebugUserPropertySource(provider.GetService<GameRuntimeOptions>()?.IsDebugEnabled == true));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                Observe(provider, analytics => new UserPropertyTrackingObserver(analytics,
                    provider.GetServicesFromAllScopes<ITrackingUserPropertySource>(),
                    provider.GetService<GamePlayerProgressService>())));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                Observe<IAdvertisingService>(provider, (ads, analytics) =>
                    new AdTrackingObserver(ads, analytics, provider.GetService<GameRewardedAds>(),
                        provider.GetService<AdTrackingPlacements>())));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                Observe<IIAPService>(provider, (iap, analytics) =>
                    new IapTrackingObserver(iap, analytics, provider.GetService<IapPromotionTracking>(),
                        provider.GetService<IAPPackFulfillments>())));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
                Observe<ISceneService>(provider,
                    (scenes, analytics) => new LoadingTrackingObserver(scenes, analytics, shellScenes,
                        configuration.StartupLoadingPlacement)));
        }

        private static ISceneServiceLifetime Observe(IServiceProvider provider,
            Func<IAnalyticsService, ISceneServiceLifetime> create)
        {
            IAnalyticsService analytics = provider.GetService<IAnalyticsService>();
            return analytics == null ? NoTracking.Instance : create(analytics);
        }

        private static ISceneServiceLifetime Observe<TService>(IServiceProvider provider,
            Func<TService, IAnalyticsService, ISceneServiceLifetime> create) where TService : class
        {
            TService service = provider.GetService<TService>();
            return service == null ? NoTracking.Instance : Observe(provider, analytics => create(service, analytics));
        }
    }
}
