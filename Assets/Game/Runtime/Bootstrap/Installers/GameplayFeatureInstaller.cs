using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Loading;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scene;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Gameplay")]
    [DisallowMultipleComponent]
    public sealed class GameplayFeatureInstaller : GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(InputFeatureInstaller),
                typeof(LoadingFeatureInstaller)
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

            builder.Services.AddSingleton<GameplayFlow>(
                serviceProvider =>
                    new GameplayFlow(
                        gameplayConfig,
                        serviceProvider.GetRequiredService<ISceneService>(),
                        serviceProvider.GetRequiredService<IResourceService>(),
                        serviceProvider.GetRequiredService<IUnityResourceService>(),
                        serviceProvider.GetRequiredService<ITransitionService>(),
                        serviceProvider.GetRequiredService<TransitionConfig>(),
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<ILoadingFlow>(),
                        serviceProvider.GetRequiredService<ILogService>()));

            builder.Services.AddSingleton<IGameplayFlow>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<GameplayFlow>());

            builder.Services.AddSingleton<IGameplayFlowHost>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<GameplayFlow>());

            builder.Services.AddSingletonToCollection<
                IApplicationShutdownHandler>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<GameplayFlow>());

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator>(
                serviceProvider =>
                    new GameplayCompositionValidator(
                        gameplayConfig,
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<IGameplayFlow>()));
        }

        private sealed class GameplayCompositionValidator :
            IApplicationCompositionValidator
        {
            private readonly GameplayConfig _config;
            private readonly IInputService _input;

            public GameplayCompositionValidator(
                GameplayConfig config,
                IInputService input,
                IGameplayFlow flow)
            {
                _config = config
                    ?? throw new ArgumentNullException(nameof(config));
                _input = input
                    ?? throw new ArgumentNullException(nameof(input));
                _ = flow
                    ?? throw new ArgumentNullException(nameof(flow));
            }

            public void Validate()
            {
                _config.Validate();

                _input
                    .GetMap(_config.MenuInputMapId)
                    .GetAction(_config.StartActionId);

                _input
                    .GetMap(_config.GameplayInputMapId)
                    .GetAction(_config.ReturnToMenuActionId);
            }
        }
    }
}
