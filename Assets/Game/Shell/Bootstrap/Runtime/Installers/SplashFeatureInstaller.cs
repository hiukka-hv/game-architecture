using System;
using System.Collections.Generic;
using Game.Splash;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Splash")]
    [DisallowMultipleComponent]
    public sealed class SplashFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(SceneFeatureInstaller),
                typeof(TransitionFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private SplashConfig splashConfig;

        protected override void ValidateFeature()
        {
            Require(splashConfig, nameof(splashConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(splashConfig);

            if (splashConfig.Enabled)
            {
                builder.Modules.Add(new SplashFlowModule());
            }
        }
    }
}
