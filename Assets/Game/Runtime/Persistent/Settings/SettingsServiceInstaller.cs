using System;
using System.Collections.Generic;
using Game.Settings;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Settings")]
    [DisallowMultipleComponent]
    public sealed class SettingsServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveServiceInstaller) };

        [SerializeField]
        private GameSettingsDefaults settingsDefaults;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(settingsDefaults, nameof(settingsDefaults)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddSingleton(settingsDefaults);
            services.AddSingleton(new GameSettings(settingsDefaults));
            services.AddSingleton<GameSettingsSaveSchema>();
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    GameSettingsSaveSchema>());

            services.AddSingleton<GameSettingsPersistence>();
            services.AddSingleton<IGameSettingsPersistence>(
                provider => provider.GetRequiredService<
                    GameSettingsPersistence>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    GameSettingsPersistence>());
        }
    }
}
