using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [UnityEngine.AddComponentMenu(
        "Game/Persistent Services/GameObject Pool")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class GameObjectPoolServiceInstaller :
        UnitySceneServiceInstaller
    {
        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddSceneScopedUnityGameObjectPooling(transform);
        }
    }
}
