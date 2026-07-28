using System;
using System.Collections.Generic;
using Game.RemoteConfig;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.FeatureFlags;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent
{
    [AddComponentMenu(
        "Game/Persistent Services/Remote Config")]
    [DisallowMultipleComponent]
    public sealed class RemoteConfigServiceInstaller :
        UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SaveServiceInstaller),
                typeof(FeatureFlagsServiceInstaller)
            };

        [SerializeField]
        private RemoteConfigDefaults defaults;

        [Tooltip(
            "Optional provider adapter. Without one, cache and local " +
            "defaults remain active.")]
        [SerializeField]
        private RemoteConfigSourceAsset source;

        public override IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        protected override void ValidateConfiguration()
        {
            Require(defaults, nameof(defaults)).Validate();
            source?.Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new RemoteConfigModule(
                    defaults.CreateValues(),
                    defaults.CacheKey,
                    source)
                .ConfigureServices(services);

            services.AddSingleton<
                RemoteConfigFeatureFlagSynchronizer>(
                provider =>
                    new RemoteConfigFeatureFlagSynchronizer(
                        provider.GetRequiredService<
                            IFeatureFlagService>(),
                        defaults.FeatureFlagPrefix));
        }
    }
}
