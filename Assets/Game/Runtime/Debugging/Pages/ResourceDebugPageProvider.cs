using System;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;

namespace Game.Debugging
{
    internal sealed class ResourceDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "resource";
        public string DisplayName => "Resources";
        public int Order => 40;

        public ResourceDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Addressables")
                .Value(
                    "Active Asset Handles",
                    () => _services.Get<IUnityResourceDiagnostics>()
                        .ActiveAssetHandleCount.ToString())
                .Value(
                    "Active Instances",
                    () => _services.Get<IUnityResourceDiagnostics>()
                        .ActiveInstanceCount.ToString())
                .Header("GameObject Pool")
                .Value(
                    "Pool Count",
                    () => _services.Get<IUnityGameObjectPoolService>()
                        .PoolCount.ToString())
                .Value(
                    "Owned Instances",
                    () => _services.Get<IUnityGameObjectPoolService>()
                        .InstanceCount.ToString())
                .Build();
        }
    }
}
