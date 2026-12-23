using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Tracking;
using Game.ApplicationRouting;
using Game.Bootstrap;
using Game.GameDebug;
using Game.Persistent;
using Game.Rewards;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    [AddComponentMenu("Unity Architect/Features/Gameplay")]
    [DisallowMultipleComponent]
    public sealed class GameplayFeatureInstaller : GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(ApplicationRoutingFeatureInstaller),
                typeof(InputFeatureInstaller),
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private GameplayConfig gameplayConfig;

        // The config a game's feature set supplies in place of the serialized one; kept off the prefab asset.
        [NonSerialized]
        private GameplayConfig _config;

        private GameplayConfig Config => _config != null ? _config : gameplayConfig;

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            _config = overrides.Resolve(gameplayConfig);
        }

        protected override void ValidateFeature()
        {
            Require(Config, nameof(gameplayConfig))
                .Validate();
        }

        // A service of the application, else of the Persistent scene, which the application scope cannot see itself
        // (advertising, analytics, remote config).
        internal static T Shared<T>(IServiceProvider services) where T : class =>
            services.GetService<T>() ?? (services.GetService<ISharedServiceProvider>()?.GetService(typeof(T)) as T);

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(Config);
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(new LevelCampaignProgress());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new LevelCampaignDefinitions(CatalogModeIds()));
            builder.Services.AddSingleton<IGameplayModeSelector>(new GameplayModeSelector(Config.ModeCatalog));
            builder.Services.AddSingleton<ILevelAnalytics>(serviceProvider => new LevelAnalytics(
                Shared<IAnalyticsService>(serviceProvider), () => Time.realtimeSinceStartupAsDouble,
                serviceProvider.GetService<IUnityLifecycle>(),
                () => Shared<IAdvertisingService>(serviceProvider)?.Current?.IsFullScreenShowing == true));
            builder.Services.AddSingleton<ILevelWinInterstitial>(serviceProvider => new LevelWinInterstitial(
                Config.LevelWinInterstitial, RemoteIntegers(Shared<IRemoteConfigService>(serviceProvider)),
                () => Time.realtimeSinceStartupAsDouble, Shared<IAdvertisingService>(serviceProvider),
                serviceProvider.GetRequiredService<ILogService>(), Shared<AdTrackingPlacements>(serviceProvider)));
            builder.Services.AddSingleton<ILevelWinDouble>(serviceProvider => new LevelWinDouble(
                Config.LevelWinDouble, RemoteIntegers(Shared<IRemoteConfigService>(serviceProvider)),
                Shared<RewardClaims>(serviceProvider), serviceProvider.GetRequiredService<ILogService>()));
            builder.Services.AddSingleton<ILevelWinRewards>(serviceProvider =>
            {
                var rewards = Shared<RewardService>(serviceProvider);
                ILogService log = serviceProvider.GetService<ILogService>();
                return new LevelWinRewards(rewards == null ? (Func<RewardGrant, Task<bool>>)null
                        : grant => rewards.GrantAsync(grant),
                    exception => log?.For<LevelWinRewards>().Error("Paying the level win failed.", exception),
                    Config.LevelWinRewardPlacement);
            });
            builder.Services.AddSingleton<GameplayRouteContributor>(
                serviceProvider =>
                    new GameplayRouteContributor(
                        Config,
                        serviceProvider.GetRequiredService<
                            IUnityResourceService>(),
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<IUnityLifecycle>(),
                        serviceProvider.GetRequiredService<IGameClock>(),
                        serviceProvider.GetService<ILogService>(),
                        serviceProvider,
                        serviceProvider.GetRequiredService<IGameplayModeSelector>()));

            builder.Services.AddSingletonToCollection<
                IApplicationRouteContributor>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        GameplayRouteContributor>());

            builder.Services.AddSingleton<IGameplayLevels>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        GameplayRouteContributor>());

            builder.Services.AddSingletonToCollection<Game.Tracking.ITrackingUserPropertySource>(serviceProvider =>
                new LevelUserPropertySource(() =>
                    serviceProvider.GetRequiredService<GameplayRouteContributor>().NextLevelNumber));

            builder.Services.AddSingleton<ILevelContinuation>(serviceProvider =>
                serviceProvider.GetRequiredService<GameplayRouteContributor>());

            builder.Services.AddSingleton<LevelDebugSection>(serviceProvider =>
            {
                var levels = serviceProvider.GetRequiredService<GameplayRouteContributor>();
                return new LevelDebugSection(levels, () => levels.Session, levels.PlayLevelAsCurrentAsync);
            });
            builder.Services.AddSingletonToCollection<IGameDebugSection>(
                serviceProvider => serviceProvider.GetRequiredService<LevelDebugSection>());
            builder.Services.AddSingletonToCollection<GameDebugShortcut>(
                serviceProvider => serviceProvider.GetRequiredService<LevelDebugSection>().BackShortcut);
            builder.Services.AddSingletonToCollection<GameDebugShortcut>(
                serviceProvider => serviceProvider.GetRequiredService<LevelDebugSection>().NextShortcut);

            builder.Services.AddSingleton<IGameplayRouteHost>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        GameplayRouteContributor>());

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator>(
                serviceProvider =>
                    new GameplayCompositionValidator(
                        Config,
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<
                            GameplayRouteContributor>()));
        }

        // Mode ids that keep campaign progress of their own, so the save can hold one record per mode.
        private System.Collections.Generic.IReadOnlyList<string> CatalogModeIds()
        {
            var ids = new System.Collections.Generic.List<string>();
            if (Config.ModeCatalog != null)
            {
                foreach (LevelModeDefinition mode in Config.ModeCatalog.Modes)
                {
                    if (mode != null && mode.Levels != null && !ids.Contains(mode.ModeId))
                    {
                        ids.Add(mode.ModeId);
                    }
                }
            }

            return ids;
        }

        // The current integer of a remote config key; none without the service, a fetched value or an integer.
        private static Func<string, long?> RemoteIntegers(IRemoteConfigService remote) =>
            key => remote?.Current != null && remote.Current.TryGetValue(key, out RemoteConfigValue value) &&
                value.TryGetInteger(out long number) ? number : (long?)null;

        private sealed class GameplayCompositionValidator :
            IApplicationCompositionValidator
        {
            private readonly GameplayConfig _config;
            private readonly IInputService _input;

            // Mode content (settings and its input) is checked when it loads, by that mode's route content loader.
            public GameplayCompositionValidator(
                GameplayConfig config,
                IInputService input,
                GameplayRouteContributor contributor)
            {
                _config = config
                    ?? throw new ArgumentNullException(nameof(config));
                _input = input
                    ?? throw new ArgumentNullException(nameof(input));
                _ = contributor
                    ?? throw new ArgumentNullException(nameof(contributor));
            }

            public void Validate()
            {
                _config.Validate();
                _input
                    .GetMap(_config.GameplayInputMapId)
                    .GetAction(_config.ReturnToMenuActionId);
            }
        }
    }
}
