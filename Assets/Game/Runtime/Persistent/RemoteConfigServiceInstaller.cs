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
            RemoteConfigDefaults requiredDefaults =
                Require(defaults, nameof(defaults));
            IReadOnlyDictionary<string, RemoteConfigValue> values =
                requiredDefaults.CreateValues();
            source?.Validate(values);
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            IReadOnlyDictionary<string, RemoteConfigValue> values =
                defaults.CreateValues();
            IRemoteConfigSource runtimeSource =
                source?.CreateSource(values);

            if (source != null && runtimeSource == null)
            {
                throw new InvalidOperationException(
                    $"Remote Config source '{source.name}' returned no " +
                    "runtime provider.");
            }

            new RemoteConfigModule(
                    values,
                    defaults.CacheKey,
                    runtimeSource)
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
