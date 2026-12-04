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
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                new MissionPlayerProgressDefinitionContributor());
            builder.Services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(new LevelCampaignProgress());
            builder.Services.AddSingletonToCollection<IPlayerProgressLegacyImporter>(
                new MissionLegacyProgressImporter());
            builder.Services.AddSingleton(gameplayConfig.MissionConfig);
            builder.Services.AddSingleton(gameplayConfig.MissionSnapshotChannel);
            builder.Services.AddSingleton<MissionSessionFactory>(
                serviceProvider =>
                    new MissionSessionFactory(
                        gameplayConfig.MissionConfig,
                        gameplayConfig.MissionSnapshotChannel,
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
                        serviceProvider.GetRequiredService<IResourceService>(),
                        serviceProvider.GetRequiredService<
                            IUnityResourceService>(),
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<IUnityLifecycle>(),
                        serviceProvider.GetRequiredService<IGameClock>(),
                        serviceProvider.GetRequiredService<
                            MissionSessionFactory>(),
                        serviceProvider.GetService<ILogService>()));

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

        private sealed class GameplayCompositionValidator :
            IApplicationCompositionValidator
        {
            private readonly GameplayConfig _config;
            private readonly IInputService _input;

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
                    .GetValueAction<System.Numerics.Vector2>(
                        _config.MoveActionId);

                _input
                    .GetMap(_config.GameplayInputMapId)
                    .GetAction(_config.ReturnToMenuActionId);
            }
        }
    }
}
