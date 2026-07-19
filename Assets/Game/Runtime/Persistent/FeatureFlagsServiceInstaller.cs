using UnityArchitect.Core.DependencyInjection;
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
        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddFeatureFlags();
        }
    }
}
