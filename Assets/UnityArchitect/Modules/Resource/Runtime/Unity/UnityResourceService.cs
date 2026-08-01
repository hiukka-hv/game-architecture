using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityResourceService :
        IUnityResourceService
    {
        private readonly IMainThreadDispatcher _dispatcher;

        public UnityResourceService(
            IMainThreadDispatcher dispatcher)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public Task<GameObject> InstantiateAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default)
        {
            return InstantiateInternalAsync(
                    key,
                    parent,
                    instantiateInWorldSpace,
                    cancellationToken)
                .AsTask();
        }

        private async UniTask<GameObject> InstantiateInternalAsync(
            string key,
            Transform parent,
            bool instantiateInWorldSpace,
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

            AsyncOperationHandle<GameObject> handle =
                Addressables.InstantiateAsync(
                    key,
                    parent,
                    instantiateInWorldSpace,
                    true);

            GameObject instance = null;

            try
            {
                await handle.ToUniTask();

                if (handle.Status !=
                    AsyncOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to instantiate resource '{key}'.",
                        handle.OperationException);
                }

                instance = handle.Result;

                if (instance == null)
                {
                    throw new InvalidOperationException(
                        $"Addressables returned a null instance for '{key}'.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                return instance;
            }
            catch
            {
                if (instance != null)
                {
                    Addressables.ReleaseInstance(instance);
                }
                else if (handle.IsValid())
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

            if (!_dispatcher.IsMainThread)
            {
                _dispatcher.Post(
                    () => ReleaseInstance(instance));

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
