using System;
using System.Collections.Generic;
using Game.Loading;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Loading")]
    [DisallowMultipleComponent]
    public sealed class LoadingFeatureInstaller :
        GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[]
            {
                typeof(LocalizationFeatureInstaller),
                typeof(SceneFeatureInstaller),
                typeof(TransitionFeatureInstaller)
            };

        public override IReadOnlyList<Type> InstallAfter =>
            InstallationDependencies;

        [SerializeField]
        private LoadingConfig loadingConfig;

        // The config in use: a feature set's replacement or loadingConfig. Not serialized: installers run on the
        // prefab asset.
        private LoadingConfig _config;

        protected override void PrepareConfiguration(GameConfigOverrides overrides)
        {
            _config = overrides.Resolve(loadingConfig);
        }

        protected override void ValidateFeature()
        {
            Require(_config ?? loadingConfig, nameof(loadingConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            LoadingConfig config = _config ?? loadingConfig;
            builder.Services.AddSingleton(config);

            builder.Modules.Add(
                new LoadingFlowModule(config));
        }
    }
}
