using System;
using System.Collections.Generic;
using Game.Settings;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Localization")]
    [DisallowMultipleComponent]
    public sealed class LocalizationServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SettingsServiceInstaller) };

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddSingleton<LocalizationSettingsSynchronizer>();
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    LocalizationSettingsSynchronizer>());
        }
    }
}
