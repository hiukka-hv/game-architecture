using Game.Bootstrap;
using System;
using System.Collections.Generic;
using Game.Settings;
using Game.Debugging;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Settings")]
    [DisallowMultipleComponent]
    public sealed class SettingsServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveServiceInstaller), typeof(PlayerProgressInstaller) };

        [SerializeField]
        private GameSettingsDefaults settingsDefaults;

        [SerializeField]
        private GameSettingsPersistenceConfig persistence = new GameSettingsPersistenceConfig();

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            settingsDefaults = overrides.Resolve(settingsDefaults);
        }

        protected override void ValidateConfiguration()
        {
            Require(settingsDefaults, nameof(settingsDefaults)).Validate();
            (persistence ?? new GameSettingsPersistenceConfig()).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            GameSettingsPersistenceConfig source = persistence ?? new GameSettingsPersistenceConfig();
            GameSettingsPersistenceConfig captured = new GameSettingsPersistenceConfig(source.SaveDebounce.TotalSeconds);
            services.AddSingleton(settingsDefaults);
            services.AddSingleton(new GameSettings(settingsDefaults));
            services.AddSingleton<GameSettingsSaveSchema>();
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    GameSettingsSaveSchema>());

            services.AddSingleton<GameSettingsProgressSynchronizer>(provider =>
                new GameSettingsProgressSynchronizer(
                    provider.GetRequiredService<GameSettings>(),
                    provider.GetRequiredService<GamePlayerProgressService>()));
            services.AddSingleton<GameSettingsPersistence>(provider => new GameSettingsPersistence(
                provider.GetRequiredService<GameSettings>(),
                provider.GetRequiredService<IVersionedSaveService>(),
                provider.GetRequiredService<ILogService>(),
                provider.GetService(typeof(DebugDataEditorRegistry)) as DebugDataEditorRegistry,
                provider.GetRequiredService<GameSettingsProgressSynchronizer>(), captured,
                provider.GetService<IUnityLifecycle>()));
            services.AddSingleton<IGameSettingsPersistence>(
                provider => provider.GetRequiredService<
                    GameSettingsPersistence>());
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    GameSettingsPersistence>());
        }
    }
}
