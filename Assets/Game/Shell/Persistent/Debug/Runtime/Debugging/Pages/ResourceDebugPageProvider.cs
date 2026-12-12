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

        public ResourceDebugPageProvider(
            DebugServiceAccessor services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Addressables")
                .Value(
                    "Active Asset Handles",
                    () => _services
                        .GetApplication<IUnityResourceDiagnostics>()
                        .ActiveAssetHandleCount
                        .ToString())
                .Value(
                    "Active Instances",
                    () => _services
                        .GetApplication<IUnityResourceDiagnostics>()
                        .ActiveInstanceCount
                        .ToString())
                .Header("GameObject Pool")
                .Value(
                    "Pool Count",
                    () => _services
                        .GetApplication<IUnityGameObjectPoolService>()
                        .PoolCount
                        .ToString())
                .Value(
                    "Owned Instances",
                    () => _services
                        .GetApplication<IUnityGameObjectPoolService>()
                        .InstanceCount
                        .ToString())
                .Build();
        }
    }
}
