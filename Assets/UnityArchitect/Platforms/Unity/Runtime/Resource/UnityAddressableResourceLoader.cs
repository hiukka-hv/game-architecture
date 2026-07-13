using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityAddressableResourceLoader :
        IResourceLoader
    {
        public async Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Resource key cannot be null or whitespace.",
                    nameof(key));
            }

            cancellationToken.ThrowIfCancellationRequested();

            AsyncOperationHandle<TResource> handle =
                Addressables.LoadAssetAsync<TResource>(key);

            try
            {
                await AddressableOperationAwaiter.WaitAsync(
                    handle);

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
                    Addressables.Release(handle);

                    throw new InvalidOperationException(
                        $"Addressables returned a null resource for '{key}'.");
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    Addressables.Release(handle);

                    cancellationToken.ThrowIfCancellationRequested();
                }

                return new UnityResourceHandle<TResource>(
                    key,
                    handle);
            }
            catch
            {
                if (handle.IsValid() &&
                    handle.Status == AsyncOperationStatus.Failed)
                {
                    Addressables.Release(handle);
                }

                throw;
            }
        }
    }
}