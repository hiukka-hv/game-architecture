using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceInstanceHandle :
        UnityOwnedHandle,
        IUnityResourceInstanceHandle
    {
        private readonly UnityResourceDiagnostics _diagnostics;
        private AsyncOperationHandle<GameObject> _handle;

        public UnityResourceInstanceHandle(
            string key,
            AsyncOperationHandle<GameObject> handle,
            IMainThreadDispatcher dispatcher,
            UnityResourceDiagnostics diagnostics)
            : base(key, dispatcher)
        {
            if (!handle.IsValid())
            {
                throw new ArgumentException("Resource instance handle is invalid.", nameof(handle));
            }

            if (handle.Result == null)
            {
                throw new ArgumentException("Resource instance handle has no GameObject result.", nameof(handle));
            }

            _handle = handle;
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
            _diagnostics.TrackInstanceAcquired();
        }

        public GameObject Instance
        {
            get
            {
                ThrowIfReleased("Resource instance");

                GameObject instance = _handle.Result;
                if (instance == null)
                {
                    throw new InvalidOperationException(
                        $"Resource instance '{Key}' was destroyed outside its ownership handle.");
                }

                return instance;
            }
        }

        protected override void ReleaseOnMainThread()
        {
            try
            {
                if (_handle.IsValid())
                {
                    Addressables.ReleaseInstance(_handle);
                }
            }
            finally
            {
                _handle = default;
                _diagnostics.TrackInstanceReleased();
            }
        }
    }
}
