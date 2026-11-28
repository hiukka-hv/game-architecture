using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Resource.Tests")]

namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>Unloads unreferenced assets when the operating system warns about low memory.</summary>
    /// <remarks>
    /// The Resource module keeps no cache of its own: Addressables memory is
    /// released when handle owners release their handles. On a low-memory
    /// warning this still asks Unity to unload assets nothing references any
    /// more (Application Flow §7). The call can cost a frame hitch, which is
    /// preferable to the app being terminated, so it runs at most once per
    /// <see cref="MinimumIntervalSeconds"/>. Without a lifecycle service the
    /// unloader is inactive.
    /// </remarks>
    internal sealed class UnityLowMemoryAssetUnloader : IDisposable
    {
        internal const float MinimumIntervalSeconds = 30f;

        private readonly Func<float> _now;
        private readonly Action _unloadUnusedAssets;
        private IUnityLifecycle _lifecycle;
        private float _lastUnloadAt = float.NegativeInfinity;

        public UnityLowMemoryAssetUnloader(IUnityLifecycle lifecycle)
            : this(
                lifecycle,
                () => Time.realtimeSinceStartup,
                () => Resources.UnloadUnusedAssets())
        {
        }

        internal UnityLowMemoryAssetUnloader(
            IUnityLifecycle lifecycle,
            Func<float> now,
            Action unloadUnusedAssets)
        {
            _now = now ?? throw new ArgumentNullException(nameof(now));
            _unloadUnusedAssets = unloadUnusedAssets
                ?? throw new ArgumentNullException(nameof(unloadUnusedAssets));

            if (lifecycle != null)
            {
                _lifecycle = lifecycle;
                lifecycle.LowMemory += OnLowMemory;
            }
        }

        public void Dispose()
        {
            IUnityLifecycle lifecycle = _lifecycle;
            _lifecycle = null;

            if (lifecycle != null)
            {
                lifecycle.LowMemory -= OnLowMemory;
            }
        }

        private void OnLowMemory()
        {
            float now = _now();
            if (now - _lastUnloadAt < MinimumIntervalSeconds)
            {
                return;
            }

            _lastUnloadAt = now;
            _unloadUnusedAssets();
        }
    }
}
