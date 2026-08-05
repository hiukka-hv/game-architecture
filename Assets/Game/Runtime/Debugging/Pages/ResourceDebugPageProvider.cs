using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Resource;

namespace Game.Debugging
{
    internal sealed class ResourceDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<IResourceHandle> _handles = new List<IResourceHandle>();
        private readonly List<IUnityResourceInstanceHandle> _instances =
            new List<IUnityResourceInstanceHandle>();
        private string _key = string.Empty;
        private string _result = "Not executed";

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
                .TextField(
                    "Key",
                    () => _key,
                    value => _key = (value ?? string.Empty).Trim())
                .Value("Result", () => _result)
                .Value(
                    "Active Asset Handles",
                    () => _services.Get<IUnityResourceDiagnostics>()
                        .ActiveAssetHandleCount.ToString())
                .Value(
                    "Active Instances",
                    () => _services.Get<IUnityResourceDiagnostics>()
                        .ActiveInstanceCount.ToString())
                .Value("Debug Held Handles", () => _handles.Count.ToString())
                .Value("Debug Instances", () => _instances.Count.ToString())
                .Value(
                    "Pool Count",
                    () => _services.Get<IUnityGameObjectPoolService>()
                        .PoolCount.ToString())
                .Value(
                    "Pool Service Instances",
                    () => _services.Get<IUnityGameObjectPoolService>()
                        .InstanceCount.ToString())
                .Button("Load Object", LoadAsync)
                .Button("Instantiate Prefab", InstantiateAsync)
                .Button("Release Handles", ReleaseHandlesAsync, true)
                .Button("Release Instances", ReleaseInstancesAsync, true)
                .Build();
        }

        private async Task LoadAsync(CancellationToken token)
        {
            IResourceHandle<UnityEngine.Object> handle =
                await _services.Get<IResourceService>()
                    .LoadAsync<UnityEngine.Object>(RequireKey(), token);

            _handles.Add(handle);
            _result = $"Loaded {handle.Value?.name ?? handle.Key}";
        }

        private async Task InstantiateAsync(CancellationToken token)
        {
            IUnityResourceInstanceHandle handle =
                await _services.Get<IUnityResourceService>()
                    .InstantiateHandleAsync(
                        RequireKey(),
                        cancellationToken: token);

            _instances.Add(handle);
            _result = $"Instantiated {handle.Instance.name}";
        }

        private Task ReleaseHandlesAsync(CancellationToken token)
        {
            for (int index = _handles.Count - 1; index >= 0; index--)
            {
                _handles[index]?.Release();
            }

            _handles.Clear();
            _result = "Handles released";
            return Task.CompletedTask;
        }

        private Task ReleaseInstancesAsync(CancellationToken token)
        {
            for (int index = _instances.Count - 1; index >= 0; index--)
            {
                _instances[index]?.Release();
            }

            _instances.Clear();
            _result = "Instances released";
            return Task.CompletedTask;
        }

        private string RequireKey()
        {
            if (string.IsNullOrWhiteSpace(_key))
            {
                throw new InvalidOperationException("Resource key is empty.");
            }

            return _key.Trim();
        }
    }

}
