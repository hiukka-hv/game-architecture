using System;
using System.Collections.Generic;
using Game.Settings;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Localization;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Localization")]
    [DisallowMultipleComponent]
    public sealed class LocalizationServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SettingsServiceInstaller) };

        [SerializeField]
        private LocalizationConfig localizationConfig;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(localizationConfig, nameof(localizationConfig)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddLocalization(
                localizationConfig.CreateTables(),
                localizationConfig.DefaultLocale,
                localizationConfig.FallbackLocale);

            services.AddSingleton<LocalizationSettingsSynchronizer>();
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    LocalizationSettingsSynchronizer>());
        }
    }
}
