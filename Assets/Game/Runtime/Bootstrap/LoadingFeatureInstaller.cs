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
        [SerializeField]
        private LoadingConfig loadingConfig;

        protected override void ValidateFeature()
        {
            Require(loadingConfig, nameof(loadingConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(loadingConfig);

            builder.Modules.Add(
                new LoadingFlowModule(loadingConfig));
        }
    }
}
