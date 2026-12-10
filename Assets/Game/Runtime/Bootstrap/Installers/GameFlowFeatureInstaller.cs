using System;
using System.Collections.Generic;
using Game.Flow;
using UnityEngine;
using UnityEngine.UIElements;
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

        [Tooltip("Full-screen startup error shown when the flow cannot continue.")]
        [SerializeField]
        private VisualTreeAsset failureOverlayView;

        protected override void ValidateFeature()
        {
            Require(pipelineConfig, nameof(pipelineConfig))
                .Validate();
            Require(failureOverlayView, nameof(failureOverlayView));
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(pipelineConfig);
            builder.Services.AddSingleton(new UnityBootFailureView(failureOverlayView));

            builder.Services.AddSingletonToCollection<
                IGameFlowFailureHandler>(
                serviceProvider =>
                    new UnityBootFailureHandler(
                        context,
                        serviceProvider.GetRequiredService<
                            ITransitionService>(),
                        serviceProvider.GetRequiredService<
                            ILogService>(),
                        serviceProvider.GetRequiredService<
                            UnityBootFailureView>()));

            builder.Modules.Add(
                new GameFlowModule());

            builder.Modules.Add(
                new OptionalServicesStartupModule());
        }
    }
}
