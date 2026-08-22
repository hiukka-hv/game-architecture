using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Network;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Network;

namespace Game.Persistent
{
    [UnityEngine.AddComponentMenu(
        "Game/Persistent Services/Network")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class NetworkServiceInstaller :
        UnitySceneServiceInstaller
    {
        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services
                .AddNetworkServices()
                .AddUnityNetworkStatus();
        }
    }
}
