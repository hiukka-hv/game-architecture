using Game.Startup;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Systems.Startup;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Startup")]
    [DisallowMultipleComponent]
    public sealed class StartupFeatureInstaller :
        GameFeatureInstaller
    {
        [SerializeField]
        private GameStartupConfig startupConfig;

        protected override void ValidateFeature()
        {
            Require(startupConfig, nameof(startupConfig))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(startupConfig);
            builder.Services.AddSingletonToCollection<
                ICoreStartupTaskContributor,
                LoadSettingsStartupContributor>();

            builder.Services.AddSingletonToCollection<
                ICoreStartupTaskContributor,
                LoadPersistentSceneStartupContributor>();

            builder.Modules.Add(
                new StartupModule());
        }
    }
}
