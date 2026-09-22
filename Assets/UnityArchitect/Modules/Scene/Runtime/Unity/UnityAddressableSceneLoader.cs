using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    internal sealed class UnityAddressableSceneLoader :
        IProgressSceneLoader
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
                    null,
                    cancellationToken)
                .AsTask();
        }

        public Task<ISceneOperation> LoadAsync(
            SceneDefinition definition,
            IProgress<float> progress,
            CancellationToken cancellationToken = default)
        {
            return LoadInternalAsync(
                    definition,
                    progress,
                    cancellationToken)
                .AsTask();
        }

        private async UniTask<ISceneOperation> LoadInternalAsync(
            SceneDefinition definition,
            IProgress<float> progress,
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
                ReportProgress(progress, 0f);

                while (!loadHandle.IsDone)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ReportProgress(
                        progress,
                        loadHandle.PercentComplete);

                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }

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

                ReportProgress(progress, 1f);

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
            catch (Exception loadException)
            {
                Exception cleanupException = null;

                if (operation != null)
                {
                    try
                    {
                        await operation
                            .UnloadAsync(
                                CancellationToken.None)
                            .AsUniTask();
                    }
                    catch (Exception exception)
                    {
                        cleanupException = exception;
                    }
                }
                else if (loadHandle.IsValid())
                {
                    try
                    {
                        // A scene held before activation blocks Unity's scene queue.
                        // Drain and activate it before enqueueing its unload.
                        await loadHandle.ToUniTask(cancellationToken: CancellationToken.None);
                        if (loadHandle.Status == AsyncOperationStatus.Succeeded)
                        {
                            await loadHandle.Result.ActivateAsync().ToUniTask(
                                cancellationToken: CancellationToken.None);
                        }
                        await Addressables
                            .UnloadSceneAsync(loadHandle, true)
                            .ToUniTask(
                                cancellationToken:
                                CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        cleanupException = exception;
                    }
                }

                if (cleanupException != null)
                {
                    if (loadException is OperationCanceledException &&
                        cancellationToken.IsCancellationRequested)
                    {
                        Debug.LogException(
                            new InvalidOperationException(
                                $"Scene '{definition.Id}' cleanup failed " +
                                "after load cancellation.",
                                cleanupException));
                    }
                    else
                    {
                        throw new AggregateException(
                            $"Scene '{definition.Id}' failed during load " +
                            "and cleanup.",
                            loadException,
                            cleanupException);
                    }
                }

                throw;
            }
        }

        private static void ReportProgress(
            IProgress<float> progress,
            float value)
        {
            if (progress == null)
            {
                return;
            }

            try
            {
                progress.Report(Mathf.Clamp01(value));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
