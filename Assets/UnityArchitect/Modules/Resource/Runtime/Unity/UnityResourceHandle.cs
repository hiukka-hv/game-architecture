using System;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceHandle<TResource> :
        UnityOwnedHandle,
        IResourceHandle<TResource>
    {
        private readonly UnityResourceDiagnostics _diagnostics;
        private AsyncOperationHandle<TResource> _handle;

        public UnityResourceHandle(
            string key,
            AsyncOperationHandle<TResource> handle,
            IMainThreadDispatcher dispatcher,
            UnityResourceDiagnostics diagnostics)
            : base(key, dispatcher)
        {
            if (!handle.IsValid())
            {
                throw new ArgumentException("Resource handle is invalid.", nameof(handle));
            }

            _handle = handle;
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
            _diagnostics.TrackAssetHandleAcquired();
        }

        public Type ResourceType =>
            typeof(TResource);

        public TResource Value
        {
            get
            {
                ThrowIfReleased("Resource");

                return _handle.Result;
            }
        }

        object IResourceHandle.Value =>
            Value;

        protected override void ReleaseOnMainThread()
        {
            try
            {
                if (_handle.IsValid())
                {
                    Addressables.Release(_handle);
                }
            }
            finally
            {
                _handle = default;
                _diagnostics.TrackAssetHandleReleased();
            }
        }
    }
}
