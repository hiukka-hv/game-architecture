using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityAddressableResourceLoader :
        IResourceLoader
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly UnityResourceDiagnostics _diagnostics;

        public UnityAddressableResourceLoader(IMainThreadDispatcher dispatcher, UnityResourceDiagnostics diagnostics)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        public Task<bool> ExistsAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            return ExistsInternalAsync<TResource>(key, cancellationToken).AsTask();
        }

        private static async UniTask<bool> ExistsInternalAsync<TResource>(string key, CancellationToken cancellationToken)
        {
            UnityResourceOperations.RequireKey(key);
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            AsyncOperationHandle<IList<IResourceLocation>> handle =
                Addressables.LoadResourceLocationsAsync(key, typeof(TResource));

            try
            {
                await UnityResourceOperations.AwaitSucceededAsync(handle, key, typeof(TResource), cancellationToken);
                return handle.Result != null && handle.Result.Count > 0;
            }
            finally
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }
        }

        public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            return LoadInternalAsync<TResource>(key, cancellationToken)
                .AsTask();
        }

        private async UniTask<IResourceHandle<TResource>> LoadInternalAsync<TResource>(
            string key,
            CancellationToken cancellationToken)
        {
            UnityResourceOperations.RequireKey(key);
            cancellationToken.ThrowIfCancellationRequested();

            await UniTask.SwitchToMainThread(cancellationToken);

            AsyncOperationHandle<TResource> handle =
                Addressables.LoadAssetAsync<TResource>(key);

            bool ownershipTransferred = false;

            try
            {
                await UnityResourceOperations.AwaitSucceededAsync(handle, key, typeof(TResource), cancellationToken);

                if (handle.Result == null)
                {
                    throw new InvalidOperationException(
                        $"Addressables returned a null resource for '{key}'.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                UnityResourceHandle<TResource> resourceHandle =
                    new UnityResourceHandle<TResource>(key, handle, _dispatcher, _diagnostics);

                ownershipTransferred = true;

                return resourceHandle;
            }
            catch
            {
                if (!ownershipTransferred && handle.IsValid())
                {
                    Addressables.Release(handle);
                }

                throw;
            }
        }
    }
}
