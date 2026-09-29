using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityArchitect.Systems.Scene;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Stopwatch = System.Diagnostics.Stopwatch;
#endif

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Scene.Tests")]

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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Stopwatch timing = Stopwatch.StartNew();
            string stage = "addressables-load";
            long loadElapsedMs = 0;
            bool completed = false;
#endif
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                loadElapsedMs = timing.ElapsedMilliseconds;
                stage = "operation-creation";
#endif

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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    stage = "canceled-load-cleanup";
#endif
                    await operation
                        .UnloadAsync(
                            CancellationToken.None)
                        .AsUniTask();

                    cancellationToken.ThrowIfCancellationRequested();
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                stage = "complete";
                completed = true;
#endif
                return operation;
            }
            catch (Exception loadException)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                string failedStage = stage;
                if (loadElapsedMs == 0)
                {
                    loadElapsedMs = timing.ElapsedMilliseconds;
                }
                stage = $"cleanup-after-{failedStage}";
#endif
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
                        await CleanupUncommittedLoadAsync(loadHandle);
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
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SceneTiming] addressableScene id={definition.Id} " +
                          $"stage={stage} completed={completed} " +
                          $"loadMs={loadElapsedMs} totalMs={timing.ElapsedMilliseconds}");
#endif
            }
        }

        internal static async UniTask CleanupUncommittedLoadAsync(
            AsyncOperationHandle<SceneInstance> loadHandle)
        {
            await CleanupUncommittedLoadAsync(
                loadHandle,
                Addressables.Release);
        }

        internal static async UniTask CleanupUncommittedLoadAsync(
            AsyncOperationHandle<SceneInstance> loadHandle,
            Action<AsyncOperationHandle<SceneInstance>> releaseHandle)
        {
            if (releaseHandle == null)
            {
                throw new ArgumentNullException(nameof(releaseHandle));
            }

            if (!loadHandle.IsValid())
            {
                return;
            }

            Exception completionException = null;

            if (!loadHandle.IsDone)
            {
                try
                {
                    await loadHandle.ToUniTask(
                        cancellationToken: CancellationToken.None);
                }
                catch (Exception exception)
                {
                    completionException = exception;
                }
            }

            if (!loadHandle.IsValid())
            {
                if (completionException != null)
                {
                    throw completionException;
                }

                return;
            }

            if (loadHandle.Status != AsyncOperationStatus.Succeeded)
            {
                releaseHandle(loadHandle);
                return;
            }

            if (completionException != null)
            {
                throw completionException;
            }

            // A scene held before activation blocks Unity's scene queue. Drain
            // and activate it before enqueueing its unload.
            await loadHandle.Result.ActivateAsync().ToUniTask(
                cancellationToken: CancellationToken.None);
            await Addressables
                .UnloadSceneAsync(loadHandle, true)
                .ToUniTask(
                    cancellationToken: CancellationToken.None);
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
