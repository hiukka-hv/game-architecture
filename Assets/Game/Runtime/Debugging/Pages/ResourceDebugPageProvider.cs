using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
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
        private readonly List<GameObject> _pooledInstances =
            new List<GameObject>();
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
                .Value("Debug Rented Instances", () => _pooledInstances.Count.ToString())
                .Button("Load Object", LoadAsync)
                .Button("Instantiate Prefab", InstantiateAsync)
                .Button("Preload 2 Pooled Prefabs", PreloadPoolAsync)
                .Button("Rent Pooled Prefab", RentPooledAsync)
                .Button("Return Last Pooled Prefab", ReturnPooledAsync)
                .Button("Clear Inactive Pool", ClearInactivePoolAsync, true)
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

        private Task PreloadPoolAsync(CancellationToken token)
        {
            return _services.Get<IUnityGameObjectPoolService>()
                .PreloadAsync(RequireKey(), 2, 8, token);
        }

        private async Task RentPooledAsync(CancellationToken token)
        {
            GameObject instance = await _services
                .Get<IUnityGameObjectPoolService>()
                .RentAsync(RequireKey(), maximumRetained: 8, cancellationToken: token);
            _pooledInstances.Add(instance);
            _result = $"Rented pooled {instance.name}";
        }

        private async Task ReturnPooledAsync(CancellationToken token)
        {
            if (_pooledInstances.Count == 0)
            {
                throw new InvalidOperationException(
                    "No debug pooled instance is currently rented.");
            }

            int lastIndex = _pooledInstances.Count - 1;
            GameObject instance = _pooledInstances[lastIndex];
            await _services.Get<IUnityGameObjectPoolService>()
                .ReturnAsync(instance, token);
            _pooledInstances.RemoveAt(lastIndex);
            _result = "Returned pooled instance";
        }

        private Task ClearInactivePoolAsync(CancellationToken token)
        {
            return _services.Get<IUnityGameObjectPoolService>()
                .ClearInactiveAsync(RequireKey(), token);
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
