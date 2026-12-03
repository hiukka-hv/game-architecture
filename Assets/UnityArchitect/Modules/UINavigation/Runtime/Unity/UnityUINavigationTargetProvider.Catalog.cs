using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    // Catalog targets: preloading, warming and acquiring Addressable instances under the operation gate.
    internal sealed partial class UnityUINavigationTargetProvider
    {
        public async Task PreloadAsync(
            CancellationToken cancellationToken = default)
        {
            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            bool ownsGate = false;

            try
            {
                await _operationGate.WaitAsync(operationSource.Token);
                ownsGate = true;

                foreach (UINavigationCatalogEntry entry
                         in _catalogEntries.Values)
                {
                    if (entry.PreloadMode == UINavigationPreloadMode.None)
                    {
                        continue;
                    }

                    TargetKey key = new TargetKey(entry.Layer, entry.Route);

                    if (entry.PreloadMode ==
                        UINavigationPreloadMode.WarmInstance)
                    {
                        if (!IsInstanceWarmed(key))
                        {
                            await WarmCatalogTargetAsync(
                                key,
                                entry,
                                operationSource.Token);
                        }

                        continue;
                    }

                    if (IsAssetPreloaded(entry.ResourceKey))
                    {
                        continue;
                    }

                    IResourceHandle<GameObject> handle = null;
                    bool ownershipTransferred = false;

                    try
                    {
                        handle = await _assetResources.LoadAsync<GameObject>(
                            entry.ResourceKey,
                            operationSource.Token);
                        operationSource.Token.ThrowIfCancellationRequested();

                        lock (_stateGate)
                        {
                            ThrowIfDisposedLocked();

                            if (!_preloadedAssets.ContainsKey(
                                    entry.ResourceKey))
                            {
                                _preloadedAssets.Add(
                                    entry.ResourceKey,
                                    handle);
                                ownershipTransferred = true;
                            }
                        }
                    }
                    finally
                    {
                        if (!ownershipTransferred)
                        {
                            ReleaseOrDefer(handle);
                        }
                    }
                }
            }
            finally
            {
                if (ownsGate)
                {
                    _operationGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private async Task WarmCatalogTargetAsync(
            TargetKey key,
            UINavigationCatalogEntry entry,
            CancellationToken cancellationToken)
        {
            IUnityResourceInstanceHandle instanceHandle = null;
            LoadedTarget loadedTarget = null;
            bool ownershipTransferred = false;

            try
            {
                instanceHandle =
                    await _instanceResources.InstantiateHandleAsync(
                        entry.ResourceKey,
                        _popupRoot,
                        false,
                        cancellationToken);
                await UniTask.SwitchToMainThread(cancellationToken);
                loadedTarget = CreateLoadedTarget(
                    instanceHandle,
                    entry);
                instanceHandle = null;

                lock (_stateGate)
                {
                    ThrowIfDisposedLocked();

                    if (!_inactiveCache.ContainsKey(key))
                    {
                        _inactiveCache.Add(key, loadedTarget);
                        _warmedTargets.Add(key);
                        ownershipTransferred = true;
                    }
                }
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    ReleaseOrDefer(
                        (IDisposable)loadedTarget ?? instanceHandle);
                }
            }
        }

        private async Task<IUINavigationTargetLease>
            AcquireCatalogTargetAsync(
            TargetKey key,
            UINavigationCatalogEntry entry,
            CancellationToken cancellationToken)
        {
            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            bool ownsGate = false;

            try
            {
                await _operationGate.WaitAsync(operationSource.Token);
                ownsGate = true;

                LoadedTarget cachedTarget = TakeCachedTarget(key);

                if (cachedTarget != null)
                {
                    await UniTask.SwitchToMainThread(operationSource.Token);

                    if (cachedTarget.Target != null)
                    {
                        try
                        {
                            return new DynamicLease(
                                this,
                                key,
                                cachedTarget,
                                entry.LoadPolicy);
                        }
                        catch
                        {
                            ReleaseOrDefer(cachedTarget);
                            throw;
                        }
                    }

                    ReleaseOrDefer(cachedTarget);
                }

                IUnityResourceInstanceHandle instanceHandle = null;
                LoadedTarget loadedTarget = null;
                bool ownershipTransferred = false;

                try
                {
                    instanceHandle =
                        await _instanceResources.InstantiateHandleAsync(
                            entry.ResourceKey,
                            _popupRoot,
                            false,
                            operationSource.Token);

                    await UniTask.SwitchToMainThread(operationSource.Token);
                    loadedTarget = CreateLoadedTarget(
                        instanceHandle,
                        entry);
                    instanceHandle = null;
                    ownershipTransferred = true;

                    return new DynamicLease(
                        this,
                        key,
                        loadedTarget,
                        entry.LoadPolicy);
                }
                finally
                {
                    if (!ownershipTransferred)
                    {
                        ReleaseOrDefer(
                            (IDisposable)loadedTarget ?? instanceHandle);
                    }
                }
            }
            finally
            {
                if (ownsGate)
                {
                    _operationGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }
    }
}
