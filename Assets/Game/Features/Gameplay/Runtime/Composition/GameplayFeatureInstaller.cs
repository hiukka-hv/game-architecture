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
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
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

        [SerializeField]
        private MissionModeConfig missionModeConfig;

        protected override void ValidateFeature()
        {
            Require(gameplayConfig, nameof(gameplayConfig))
                .Validate();
            Require(missionModeConfig, nameof(missionModeConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(gameplayConfig);
            builder.Services.AddSingleton(missionModeConfig);
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new MissionPlayerProgressDefinitionContributor());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(new LevelCampaignProgress());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new LevelCampaignDefinitions(CatalogModeIds()));
            builder.Services.AddSingleton<IGameplayModeSelector>(new GameplayModeSelector(gameplayConfig.ModeCatalog));
            builder.Services.AddSingletonToCollection<IPlayerProgressLegacyImporter>(
                new MissionLegacyProgressImporter());
            builder.Services.AddSingleton(missionModeConfig.MissionConfig);
            builder.Services.AddSingleton(missionModeConfig.MissionSnapshotChannel);
            builder.Services.AddSingleton<MissionSessionFactory>(
                serviceProvider =>
                    new MissionSessionFactory(
                        missionModeConfig.MissionConfig,
                        missionModeConfig.MissionSnapshotChannel,
                        serviceProvider.GetRequiredService<
                            IUnityGameObjectPoolService>(),
                        serviceProvider.GetRequiredService<IUnityLifecycle>(),
                        serviceProvider.GetRequiredService<IScheduler>(),
                        serviceProvider.GetRequiredService<IGameClock>(),
                        serviceProvider.GetRequiredService<
                            IMainThreadDispatcher>()));

            builder.Services.AddSingleton<GameplayRouteContributor>(
                serviceProvider =>
                    new GameplayRouteContributor(
                        gameplayConfig,
                        missionModeConfig,
                        serviceProvider.GetRequiredService<
                            IUnityResourceService>(),
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<IUnityLifecycle>(),
                        serviceProvider.GetRequiredService<IGameClock>(),
                        serviceProvider.GetRequiredService<
                            MissionSessionFactory>(),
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
                        missionModeConfig,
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
            private readonly MissionModeConfig _mission;
            private readonly IInputService _input;

            public GameplayCompositionValidator(
                GameplayConfig config,
                MissionModeConfig mission,
                IInputService input,
                GameplayRouteContributor contributor)
            {
                _config = config
                    ?? throw new ArgumentNullException(nameof(config));
                _mission = mission
                    ?? throw new ArgumentNullException(nameof(mission));
                _input = input
                    ?? throw new ArgumentNullException(nameof(input));
                _ = contributor
                    ?? throw new ArgumentNullException(nameof(contributor));
            }

            public void Validate()
            {
                _config.Validate();
                _mission.Validate();

                _input
                    .GetMap(_mission.InputMapId)
                    .GetValueAction<System.Numerics.Vector2>(
                        _mission.MoveActionId);

                _input
                    .GetMap(_config.GameplayInputMapId)
                    .GetAction(_config.ReturnToMenuActionId);
            }
        }
    }
}
