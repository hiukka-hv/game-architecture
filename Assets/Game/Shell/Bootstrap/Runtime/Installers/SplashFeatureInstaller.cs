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

        // The config in use: a feature set's replacement or splashConfig. Not serialized: installers run on the
        // prefab asset.
        private SplashConfig _config;

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            _config = overrides.Resolve(splashConfig);
        }

        protected override void ValidateFeature()
        {
            Require(_config ?? splashConfig, nameof(splashConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            SplashConfig config = _config ?? splashConfig;
            builder.Services.AddSingleton(config);

            if (config.Enabled)
            {
                builder.Modules.Add(new SplashFlowModule());
            }
        }
    }
}
