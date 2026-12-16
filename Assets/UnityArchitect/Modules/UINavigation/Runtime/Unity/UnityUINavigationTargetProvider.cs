using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    internal sealed partial class UnityUINavigationTargetProvider :
        IUINavigationTargetProvider,
        IUINavigationPreloader,
        IDisposable
    {
        private readonly object _stateGate = new object();
        private readonly Dictionary<TargetKey, ResidentTarget>
            _residentTargets;
        private readonly ResidentTarget[] _residentLifecycleOrder;
        private readonly Dictionary<TargetKey, UINavigationCatalogEntry>
            _catalogEntries;
        private readonly Dictionary<TargetKey, LoadedTarget>
            _inactiveCache = new Dictionary<TargetKey, LoadedTarget>();
        private readonly Dictionary<string, IResourceHandle<GameObject>>
            _preloadedAssets =
                new Dictionary<string, IResourceHandle<GameObject>>(
                    StringComparer.Ordinal);
        private readonly HashSet<TargetKey> _warmedTargets =
            new HashSet<TargetKey>();
        private readonly List<IDisposable> _deferredReleases =
            new List<IDisposable>();
        private readonly IUnityResourceService _instanceResources;
        private readonly IResourceService _assetResources;
        private readonly Transform _popupRoot;
        private readonly int _popupBaseSortingOrder;
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly IServiceProvider _serviceProvider;

        private int _pendingOperationCount;
        private bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;

        public UnityUINavigationTargetProvider(
            IServiceProvider serviceProvider,
            UnityUINavigationScreen[] residentTargets,
            UINavigationCatalog[] catalogs,
            string initialScreenRoute,
            int popupBaseSortingOrder,
            Transform popupRoot,
            IUnityResourceService instanceResources,
            IResourceService assetResources,
            IUnityLifecycle lifecycle = null)
        {
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(nameof(serviceProvider));

            if (residentTargets == null)
            {
                throw new ArgumentNullException(nameof(residentTargets));
            }

            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _popupRoot = popupRoot;
            _popupBaseSortingOrder = popupBaseSortingOrder;
            _catalogEntries = BuildCatalogIndex(catalogs);
            _residentTargets = BuildResidentIndex(
                residentTargets,
                initialScreenRoute,
                popupBaseSortingOrder,
                _serviceProvider,
                out _residentLifecycleOrder);

            try
            {
                ValidateNoRouteCollisions(
                    _residentTargets,
                    _catalogEntries);
                _instanceResources = instanceResources;
                _assetResources = assetResources;

                if (_catalogEntries.Count > 0 &&
                    (_instanceResources == null || _assetResources == null))
                {
                    throw new InvalidOperationException(
                        "Addressable UI Navigation catalogs require both " +
                        "IUnityResourceService and IResourceService.");
                }

                ValidateRootCoverage();
                Validate(initialScreenRoute, UINavigationLayer.Screen);
                AttachLowMemory(lifecycle);
            }
            catch
            {
                DisposeResidentTargets(_residentLifecycleOrder);
                throw;
            }
        }

        public void Validate(
            string route,
            UINavigationLayer layer)
        {
            string requiredRoute = new UINavigationRequest(route).Route;
            TargetKey key = new TargetKey(layer, requiredRoute);

            lock (_stateGate)
            {
                ThrowIfDisposedLocked();

                if (_residentTargets.ContainsKey(key) ||
                    _catalogEntries.ContainsKey(key))
                {
                    return;
                }
            }

            throw new InvalidOperationException(
                $"UI Navigation has no {layer} target registered for " +
                $"route '{requiredRoute}'.");
        }

        public IUINavigationTargetLease AcquireInitial(
            string route,
            UINavigationLayer layer)
        {
            string requiredRoute = new UINavigationRequest(route).Route;
            TargetKey key = new TargetKey(layer, requiredRoute);

            lock (_stateGate)
            {
                ThrowIfDisposedLocked();

                if (_residentTargets.TryGetValue(
                        key,
                        out ResidentTarget target))
                {
                    return target.Acquire();
                }
            }

            throw new InvalidOperationException(
                $"UI Navigation initial {layer} route '{requiredRoute}' " +
                "must be a resident scene target.");
        }

        public Task<IUINavigationTargetLease> AcquireAsync(
            string route,
            UINavigationLayer layer,
            CancellationToken cancellationToken = default)
        {
            string requiredRoute = new UINavigationRequest(route).Route;
            TargetKey key = new TargetKey(layer, requiredRoute);
            UINavigationCatalogEntry catalogEntry;

            lock (_stateGate)
            {
                ThrowIfDisposedLocked();

                if (_residentTargets.TryGetValue(
                        key,
                        out ResidentTarget residentTarget))
                {
                    return Task.FromResult<IUINavigationTargetLease>(
                        residentTarget.Acquire());
                }

                if (!_catalogEntries.TryGetValue(key, out catalogEntry))
                {
                    throw new InvalidOperationException(
                        $"UI Navigation has no {layer} target registered " +
                        $"for route '{requiredRoute}'.");
                }

            }

            return AcquireCatalogTargetAsync(
                key,
                catalogEntry,
                cancellationToken);
        }

        private LoadedTarget CreateLoadedTarget(
            IUnityResourceInstanceHandle handle,
            UINavigationCatalogEntry entry)
        {
            GameObject instance = handle.Instance;
            UnityUINavigationPopup[] targets =
                instance.GetComponentsInChildren<UnityUINavigationPopup>(
                    true);

            if (targets.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Addressable UI Navigation resource " +
                    $"'{entry.ResourceKey}' must contain exactly one " +
                    $"UnityUINavigationPopup, but found {targets.Length}.");
            }

            UnityUINavigationPopup target = targets[0];
            target.BindRuntimeRoute(entry.Route, entry.Layer);
            target.NormalizeRuntimeRectTransform();
            target.ConfigureTransition(_serviceProvider);
            target.ValidateConfiguration();
            target.InitializeVisualState(
                false,
                _popupBaseSortingOrder);

            UnityUINavigationScopeLifecycleBridge[] bridges =
                instance.GetComponentsInChildren<
                    UnityUINavigationScopeLifecycleBridge>(true);

            if (bridges.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Addressable UI Navigation resource " +
                    $"'{entry.ResourceKey}' contains {bridges.Length} " +
                    "scope lifecycle bridges; at most one is allowed.");
            }

            UnityUINavigationScopeLifecycleBridge bridge =
                bridges.Length == 1 ? bridges[0] : null;
            bridge?.Initialize(_serviceProvider);

            return new LoadedTarget(handle, target, bridge);
        }

        private LoadedTarget TakeCachedTarget(TargetKey key)
        {
            lock (_stateGate)
            {
                ThrowIfDisposedLocked();

                if (!_inactiveCache.TryGetValue(
                        key,
                        out LoadedTarget loadedTarget))
                {
                    return null;
                }

                _inactiveCache.Remove(key);
                return loadedTarget;
            }
        }

        private void ReleaseDynamicTarget(
            TargetKey key,
            LoadedTarget loadedTarget,
            UINavigationLoadPolicy loadPolicy)
        {
            try
            {
                loadedTarget.ExitScope();
            }
            catch
            {
                ReleaseOrDefer(loadedTarget);
                throw;
            }

            bool cached = false;

            if (loadPolicy == UINavigationLoadPolicy.KeepAlive)
            {
                lock (_stateGate)
                {
                    if (!_disposed &&
                        !_inactiveCache.ContainsKey(key))
                    {
                        _inactiveCache.Add(key, loadedTarget);
                        cached = true;
                    }
                }
            }

            if (!cached)
            {
                ReleaseOrDefer(loadedTarget);
            }
        }

        private bool IsAssetPreloaded(string resourceKey)
        {
            lock (_stateGate)
            {
                return _preloadedAssets.ContainsKey(resourceKey);
            }
        }

        private bool IsInstanceWarmed(TargetKey key)
        {
            lock (_stateGate)
            {
                return _warmedTargets.Contains(key) ||
                       _inactiveCache.ContainsKey(key);
            }
        }

        private IUnityLifecycle _lifecycle;

        // KeepAlive popups and warmed instances that are not on screen are a
        // rebuildable cache: on the low-memory warning they are released and the
        // next open loads them again (Application Flow §7). Targets in use and
        // explicitly preloaded assets are kept.
        private void AttachLowMemory(IUnityLifecycle lifecycle)
        {
            if (lifecycle == null)
            {
                return;
            }

            _lifecycle = lifecycle;
            lifecycle.LowMemory += ReleaseInactiveCache;
        }

        private void DetachLowMemory()
        {
            IUnityLifecycle lifecycle = Interlocked.Exchange(ref _lifecycle, null);
            if (lifecycle != null)
            {
                lifecycle.LowMemory -= ReleaseInactiveCache;
            }
        }

        internal void ReleaseInactiveCache()
        {
            List<LoadedTarget> released;

            lock (_stateGate)
            {
                if (_disposed || _inactiveCache.Count == 0)
                {
                    return;
                }

                released = new List<LoadedTarget>(_inactiveCache.Values);
                _inactiveCache.Clear();
            }

            for (int index = 0; index < released.Count; index++)
            {
                ReleaseOrDefer(released[index]);
            }
        }
    }
}
