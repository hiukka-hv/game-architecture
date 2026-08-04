using System;
using System.Threading;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceHandle<TResource> :
        IResourceHandle<TResource>
    {
        private AsyncOperationHandle<TResource> _handle;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly UnityResourceDiagnostics _diagnostics;
        private int _releaseState;

        public string Key { get; }

        public Type ResourceType =>
            typeof(TResource);

        public bool IsReleased =>
            Volatile.Read(ref _releaseState) != 0;

        public TResource Value
        {
            get
            {
                ThrowIfReleased();

                return _handle.Result;
            }
        }

        object IResourceHandle.Value =>
            Value;

        public UnityResourceHandle(
            string key,
            AsyncOperationHandle<TResource> handle,
            IMainThreadDispatcher dispatcher,
            UnityResourceDiagnostics diagnostics)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Resource key cannot be null or whitespace.",
                    nameof(key));
            }

            if (!handle.IsValid())
            {
                throw new ArgumentException(
                    "Resource handle is invalid.",
                    nameof(handle));
            }

            Key = key;
            _handle = handle;
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
            _diagnostics.TrackAssetHandleAcquired();
        }

        public void Release()
        {
            if (Interlocked.Exchange(
                    ref _releaseState,
                    1) != 0)
            {
                return;
            }

            if (_dispatcher.IsMainThread)
            {
                ReleaseHandle();
                return;
            }

            try
            {
                _dispatcher.Post(
                    ReleaseHandle);
            }
            catch
            {
                Volatile.Write(
                    ref _releaseState,
                    0);

                throw;
            }
        }

        private void ReleaseHandle()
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

        public void Dispose()
        {
            Release();
        }

        private void ThrowIfReleased()
        {
            if (IsReleased)
            {
                throw new ObjectDisposedException(
                    GetType().FullName,
                    $"Resource '{Key}' has already been released.");
            }
        }
    }
}
