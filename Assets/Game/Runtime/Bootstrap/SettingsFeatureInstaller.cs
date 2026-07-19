using Game.Settings;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Bootstrap
{
    [System.Obsolete("Settings are installed by Persistent.SettingsServiceInstaller.")]
    [DisallowMultipleComponent]
    internal sealed class SettingsFeatureInstaller :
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

        }
    }
}
