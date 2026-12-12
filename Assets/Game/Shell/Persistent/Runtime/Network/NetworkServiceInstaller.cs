using Game.Bootstrap;
using System;
using Game.Persistent.Network;
using UnityEngine;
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
        [SerializeField]
        private UnityNetworkConfig networkConfig;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            networkConfig = overrides.Resolve(networkConfig);
        }

        protected override void ValidateConfiguration()
        {
            Require(networkConfig, nameof(networkConfig)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityNetworkModule(networkConfig).ConfigureServices(services);
            services.AddSingleton<ConnectivityGate>(
                provider => new ConnectivityGate(
                    provider.GetRequiredService<INetworkStatus>(),
                    provider.GetService<IConnectivityMonitor>()));
            services.AddSingleton<IConnectivityGate>(
                provider => provider.GetRequiredService<ConnectivityGate>());
        }
    }
}
