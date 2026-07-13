using System;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceHandle<TResource> :
        IResourceHandle<TResource>
    {
        private AsyncOperationHandle<TResource> _handle;
        private bool _isReleased;

        public string Key { get; }

        public Type ResourceType =>
            typeof(TResource);

        public bool IsReleased =>
            _isReleased;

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
            AsyncOperationHandle<TResource> handle)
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
        }

        public void Release()
        {
            if (_isReleased)
            {
                return;
            }

            if (_handle.IsValid())
            {
                Addressables.Release(_handle);
            }

            _isReleased = true;
        }

        public void Dispose()
        {
            Release();
        }

        private void ThrowIfReleased()
        {
            if (_isReleased)
            {
                throw new ObjectDisposedException(
                    GetType().FullName,
                    $"Resource '{Key}' has already been released.");
            }
        }
    }
}