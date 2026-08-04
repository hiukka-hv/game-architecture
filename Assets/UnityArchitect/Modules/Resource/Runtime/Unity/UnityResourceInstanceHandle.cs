using System;
using System.Threading;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceInstanceHandle :
        IUnityResourceInstanceHandle
    {
        private AsyncOperationHandle<GameObject> _handle;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly UnityResourceDiagnostics _diagnostics;
        private int _releaseState;

        public string Key { get; }

        public bool IsReleased =>
            Volatile.Read(ref _releaseState) != 0;

        public GameObject Instance
        {
            get
            {
                ThrowIfReleased();

                GameObject instance = _handle.Result;
                if (instance == null)
                {
                    throw new InvalidOperationException(
                        $"Resource instance '{Key}' was destroyed outside " +
                        "its ownership handle.");
                }

                return instance;
            }
        }

        public UnityResourceInstanceHandle(
            string key,
            AsyncOperationHandle<GameObject> handle,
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
                    "Resource instance handle is invalid.",
                    nameof(handle));
            }

            if (handle.Result == null)
            {
                throw new ArgumentException(
                    "Resource instance handle has no GameObject result.",
                    nameof(handle));
            }

            Key = key;
            _handle = handle;
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
            _diagnostics.TrackInstanceAcquired();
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
                _dispatcher.Post(ReleaseHandle);
            }
            catch
            {
                Volatile.Write(ref _releaseState, 0);
                throw;
            }
        }

        public void Dispose()
        {
            Release();
        }

        private void ReleaseHandle()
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

        private void ThrowIfReleased()
        {
            if (IsReleased)
            {
                throw new ObjectDisposedException(
                    GetType().FullName,
                    $"Resource instance '{Key}' has already been released.");
            }
        }
    }
}
