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
        private readonly UnityResourceDiagnostics _diagnostics;

        public UnityResourceService(IMainThreadDispatcher dispatcher, UnityResourceDiagnostics diagnostics)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(
            string key,
            Transform parent = null,
            bool instantiateInWorldSpace = false,
            CancellationToken cancellationToken = default)
        {
            return InstantiateHandleInternalAsync(key, parent, instantiateInWorldSpace, cancellationToken)
                .AsTask();
        }

        private async UniTask<IUnityResourceInstanceHandle> InstantiateHandleInternalAsync(
            string key,
            Transform parent,
            bool instantiateInWorldSpace,
            CancellationToken cancellationToken)
        {
            UnityResourceOperations.RequireKey(key);
            cancellationToken.ThrowIfCancellationRequested();

            await UniTask.SwitchToMainThread(cancellationToken);

            AsyncOperationHandle<GameObject> handle =
                Addressables.InstantiateAsync(key, parent, instantiateInWorldSpace, false);

            bool ownershipTransferred = false;

            try
            {
                await UnityResourceOperations.AwaitSucceededAsync(handle, key, null, cancellationToken);

                if (handle.Result == null)
                {
                    throw new InvalidOperationException(
                        $"Addressables returned a null instance for '{key}'.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                UnityResourceInstanceHandle instanceHandle =
                    new UnityResourceInstanceHandle(key, handle, _dispatcher, _diagnostics);

                ownershipTransferred = true;
                return instanceHandle;
            }
            catch
            {
                if (!ownershipTransferred && handle.IsValid())
                {
                    Addressables.ReleaseInstance(handle);
                }

                throw;
            }
        }
    }
}
