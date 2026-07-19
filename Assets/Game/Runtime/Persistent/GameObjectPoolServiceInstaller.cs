using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Resource;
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
            services.AddUnityGameObjectPooling(transform);
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider =>
                    provider.GetRequiredService<IUnityGameObjectPoolService>()
                        as ISceneServiceLifetime
                    ?? throw new InvalidOperationException(
                        "Unity GameObject Pool must implement scene lifetime."));
        }
    }
}
