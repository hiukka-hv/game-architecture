using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using Game.Bootstrap;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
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

        protected override void ValidateFeature()
        {
            Require(gameplayConfig, nameof(gameplayConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(gameplayConfig);
            // Route-only data and the services built from it load with the gameplay route, not at boot.
            builder.Services.AddSingleton<GameplayContentLoader>(
                serviceProvider => new GameplayContentLoader(gameplayConfig, serviceProvider));
            builder.Services.AddSingleton<IGameplayContent>(
                serviceProvider => serviceProvider.GetRequiredService<GameplayContentLoader>());
            builder.Services.AddSingletonToCollection<IApplicationRouteContentLoader>(
                serviceProvider => serviceProvider.GetRequiredService<GameplayContentLoader>());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new MissionPlayerProgressDefinitionContributor());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(new LevelCampaignProgress());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new LevelCampaignDefinitions(CatalogModeIds()));
            builder.Services.AddSingleton<IGameplayModeSelector>(new GameplayModeSelector(gameplayConfig.ModeCatalog));
            builder.Services.AddSingletonToCollection<IPlayerProgressLegacyImporter>(
                new MissionLegacyProgressImporter());
            builder.Services.AddSingleton<GameplayRouteContributor>(
                serviceProvider =>
                    new GameplayRouteContributor(
                        gameplayConfig,
                        serviceProvider.GetRequiredService<GameplayContentLoader>(),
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

            builder.Services.AddSingleton<IGameplayRouteHost>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        GameplayRouteContributor>());

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator>(
                serviceProvider =>
                    new GameplayCompositionValidator(
                        gameplayConfig,
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<
                            GameplayRouteContributor>()));
        }

        // Mode ids that keep campaign progress of their own, so the save can hold one record per mode.
        private System.Collections.Generic.IReadOnlyList<string> CatalogModeIds()
        {
            var ids = new System.Collections.Generic.List<string>();
            if (gameplayConfig.ModeCatalog != null)
            {
                foreach (LevelModeDefinition mode in gameplayConfig.ModeCatalog.Modes)
                {
                    if (mode != null && mode.Levels != null && !ids.Contains(mode.ModeId))
                    {
                        ids.Add(mode.ModeId);
                    }
                }
            }

            return ids;
        }

        private sealed class GameplayCompositionValidator :
            IApplicationCompositionValidator
        {
            private readonly GameplayConfig _config;
            private readonly IInputService _input;

            // Route content (mission settings and its input) is checked when it loads, by GameplayContentLoader.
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
