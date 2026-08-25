using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using Game.Loading;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Application Routing")]
    [DisallowMultipleComponent]
    public sealed class ApplicationRoutingFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(InputFeatureInstaller),
                typeof(LoadingFeatureInstaller),
                typeof(SceneFeatureInstaller),
                typeof(TransitionFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private ApplicationRoutingConfig routingConfig;

        protected override void ValidateFeature()
        {
            Require(routingConfig, nameof(routingConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(routingConfig);

            builder.Services.AddSingleton<ApplicationRouteNavigator>(
                serviceProvider =>
                    new ApplicationRouteNavigator(
                        routingConfig,
                        serviceProvider.GetRequiredService<ISceneService>(),
                        serviceProvider.GetRequiredService<
                            ITransitionService>(),
                        serviceProvider.GetRequiredService<TransitionConfig>(),
                        serviceProvider.GetRequiredService<IInputService>(),
                        serviceProvider.GetRequiredService<ILoadingFlow>(),
                        serviceProvider.GetServices<
                            IApplicationRouteContributor>(),
                        serviceProvider.GetRequiredService<ILogService>()));

            builder.Services.AddSingleton<IApplicationRouteNavigator>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        ApplicationRouteNavigator>());

            builder.Services.AddSingleton<IApplicationRouteStartup>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        ApplicationRouteNavigator>());

            builder.Services.AddSingletonToCollection<
                IApplicationShutdownHandler>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        ApplicationRouteNavigator>());

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator>(
                serviceProvider =>
                    new ApplicationRoutingCompositionValidator(
                        routingConfig,
                        serviceProvider.GetRequiredService<
                            IApplicationRouteNavigator>()));
        }

        private sealed class ApplicationRoutingCompositionValidator :
            IApplicationCompositionValidator
        {
            private readonly ApplicationRoutingConfig _config;

            public ApplicationRoutingCompositionValidator(
                ApplicationRoutingConfig config,
                IApplicationRouteNavigator navigator)
            {
                _config = config
                    ?? throw new ArgumentNullException(nameof(config));
                _ = navigator
                    ?? throw new ArgumentNullException(nameof(navigator));
            }

            public void Validate()
            {
                _config.Validate();
            }
        }
    }
}
