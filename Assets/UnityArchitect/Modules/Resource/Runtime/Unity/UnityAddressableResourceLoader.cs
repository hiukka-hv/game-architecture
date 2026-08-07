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
        private readonly UnityResourceDiagnostics _diagnostics;

        public UnityAddressableResourceLoader(
            IMainThreadDispatcher dispatcher,
            UnityResourceDiagnostics diagnostics)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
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
                try
                {
                    await handle.ToUniTask(
                        cancellationToken: cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Failed to load resource '{key}' as " +
                        $"'{typeof(TResource).FullName}'.",
                        handle.OperationException ?? exception);
                }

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
                        _dispatcher,
                        _diagnostics);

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
