using UnityArchitect.GameFlow;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Game Flow")]
    [DisallowMultipleComponent]
    public sealed class GameFlowFeatureInstaller :
        GameFeatureInstaller
    {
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
                            UnityArchitect.Platforms.Unity.Transition.ITransitionService>()));

            builder.Modules.Add(
                new GameFlowModule());
        }
    }
}
