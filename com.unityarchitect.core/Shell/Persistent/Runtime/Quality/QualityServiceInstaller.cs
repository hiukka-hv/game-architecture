using Game.Bootstrap;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Quality;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Quality")]
    [DisallowMultipleComponent]
    public sealed class QualityServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SettingsServiceInstaller) };

        [SerializeField]
        private QualityConfig config;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            config = overrides.Resolve(config);
        }

        protected override void ValidateConfiguration()
        {
            Require(config, nameof(config)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddUnityQuality(config);

            services.AddSingleton<QualitySettingsSynchronizer>();
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider => provider.GetRequiredService<
                    QualitySettingsSynchronizer>());
        }
    }
}
