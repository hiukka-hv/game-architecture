using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    internal sealed class UnityAddressableSceneLoader :
        ISceneLoader
    {
        private readonly IServiceProvider _serviceProvider;

        public UnityAddressableSceneLoader(
            IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(
                    nameof(serviceProvider));
        }

        public Task<ISceneOperation> LoadAsync(
            SceneDefinition definition,
            CancellationToken cancellationToken = default)
        {
            return LoadInternalAsync(
                    definition,
                    cancellationToken)
                .AsTask();
        }

        private async UniTask<ISceneOperation> LoadInternalAsync(
            SceneDefinition definition,
            CancellationToken cancellationToken)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(
                    nameof(definition));
            }

            if (string.IsNullOrWhiteSpace(
                    definition.Asset))
            {
                throw new InvalidOperationException(
                    $"Scene asset for '{definition.Id}' is not configured.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            await UniTask.SwitchToMainThread(
                cancellationToken);

            AsyncOperationHandle<SceneInstance> loadHandle =
                Addressables.LoadSceneAsync(
                    definition.Asset,
                    LoadSceneMode.Additive,
                    false);

            UnitySceneOperation operation = null;

            try
            {
                await loadHandle.ToUniTask(
                    cancellationToken: cancellationToken);

                if (loadHandle.Status !=
                    AsyncOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Addressables failed to load scene '{definition.Id}'.",
                        loadHandle.OperationException);
                }

                operation =
                    new UnitySceneOperation(
                        definition.Id,
                        loadHandle,
                        _serviceProvider);

                if (cancellationToken.IsCancellationRequested)
                {
                    await operation
                        .UnloadAsync(
                            CancellationToken.None)
                        .AsUniTask();

                    cancellationToken.ThrowIfCancellationRequested();
                }

                return operation;
            }
            catch
            {
                if (operation != null)
                {
                    try
                    {
                        await operation
                            .UnloadAsync(
                                CancellationToken.None)
                            .AsUniTask();
                    }
                    catch
                    {
                        // Preserve the original load exception.
                    }
                }
                else if (loadHandle.IsValid())
                {
                    Addressables.Release(
                        loadHandle);
                }

                throw;
            }
        }
    }
}
