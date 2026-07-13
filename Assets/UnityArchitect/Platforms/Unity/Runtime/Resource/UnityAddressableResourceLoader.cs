using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityAddressableResourceLoader :
        IResourceLoader
    {
        private readonly IMainThreadDispatcher _dispatcher;

        public UnityAddressableResourceLoader(
            IMainThreadDispatcher dispatcher)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            return LoadInternalAsync<TResource>(
                    key,
                    cancellationToken)
                .AsTask();
        }

        private async UniTask<IResourceHandle<TResource>>
            LoadInternalAsync<TResource>(
                string key,
                CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Resource key cannot be null or whitespace.",
                    nameof(key));
            }

            cancellationToken.ThrowIfCancellationRequested();

            await UniTask.SwitchToMainThread(
                cancellationToken);

            AsyncOperationHandle<TResource> handle =
                Addressables.LoadAssetAsync<TResource>(key);

            bool ownershipTransferred = false;

            try
            {
                await handle.ToUniTask();

                if (handle.Status !=
                    AsyncOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to load resource '{key}' as " +
                        $"'{typeof(TResource).FullName}'.",
                        handle.OperationException);
                }

                if (handle.Result == null)
                {
                    throw new InvalidOperationException(
                        $"Addressables returned a null resource for '{key}'.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                UnityResourceHandle<TResource> resourceHandle =
                    new UnityResourceHandle<TResource>(
                        key,
                        handle,
                        _dispatcher);

                ownershipTransferred = true;

                return resourceHandle;
            }
            catch
            {
                if (!ownershipTransferred &&
                    handle.IsValid())
                {
                    Addressables.Release(handle);
                }

                throw;
            }
        }
    }
}
