using System;
using System.Collections.Generic;
using Game.Flow;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Logging;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Game Flow")]
    [DisallowMultipleComponent]
    public sealed class GameFlowFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(LoadingFeatureInstaller),
                typeof(SplashFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private GameFlowPipelineConfig pipelineConfig;

        protected override void ValidateFeature()
        {
            Require(pipelineConfig, nameof(pipelineConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(pipelineConfig);

            builder.Services.AddSingletonToCollection<
                IGameFlowFailureHandler>(
                serviceProvider =>
                    new UnityBootFailureHandler(
                        context,
                        serviceProvider.GetRequiredService<
                            ITransitionService>(),
                        serviceProvider.GetRequiredService<
                            ILogService>()));

            builder.Modules.Add(
                new GameFlowModule());

            builder.Modules.Add(
                new OptionalServicesStartupModule());
        }
    }
}
