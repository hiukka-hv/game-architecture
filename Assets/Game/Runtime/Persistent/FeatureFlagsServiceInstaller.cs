using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.FeatureFlags;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.FeatureFlags;

namespace Game.Persistent
{
    [UnityEngine.AddComponentMenu(
        "Game/Persistent Services/Feature Flags")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class FeatureFlagsServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private FeatureFlagConfig featureFlagConfig;

        protected override void ValidateConfiguration()
        {
            featureFlagConfig?.Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddFeatureFlags(
                featureFlagConfig?.CreateDefaults());
        }
    }
}
