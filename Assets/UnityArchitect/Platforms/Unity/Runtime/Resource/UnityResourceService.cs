using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceService :
        IUnityResourceService
    {
        public async Task<GameObject> InstantiateAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Resource key cannot be null or whitespace.",
                    nameof(key));
            }

            cancellationToken.ThrowIfCancellationRequested();

            AsyncOperationHandle<GameObject> handle =
                Addressables.InstantiateAsync(
                    key,
                    parent,
                    instantiateInWorldSpace,
                    true);

            try
            {
                await AddressableOperationAwaiter.WaitAsync(
                    handle);

                if (handle.Status !=
                    AsyncOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to instantiate resource '{key}'.",
                        handle.OperationException);
                }

                GameObject instance = handle.Result;

                if (instance == null)
                {
                    throw new InvalidOperationException(
                        $"Addressables returned a null instance for '{key}'.");
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    Addressables.ReleaseInstance(instance);

                    cancellationToken.ThrowIfCancellationRequested();
                }

                return instance;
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

        public void ReleaseInstance(
            GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            bool released =
                Addressables.ReleaseInstance(instance);

            if (!released)
            {
                throw new InvalidOperationException(
                    $"GameObject '{instance.name}' is not tracked by Addressables " +
                    "or has already been released.");
            }
        }
    }
}