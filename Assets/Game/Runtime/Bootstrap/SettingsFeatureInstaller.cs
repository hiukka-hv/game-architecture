using Game.Settings;
using Game.Startup;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Systems.Startup;

namespace Game.Bootstrap
{
    [AddComponentMenu("Unity Architect/Features/Settings")]
    [DisallowMultipleComponent]
    public sealed class SettingsFeatureInstaller :
        GameFeatureInstaller
    {
        [SerializeField]
        private GameSettingsDefaults settingsDefaults;

        protected override void ValidateFeature()
        {
            Require(settingsDefaults, nameof(settingsDefaults))
                .Validate();
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(settingsDefaults);
            builder.Services.AddSingleton(
                new GameSettings(settingsDefaults));

            builder.Services.AddSingletonToCollection<
                ICoreStartupTaskContributor,
                LoadSettingsStartupContributor>();
        }
    }
}
