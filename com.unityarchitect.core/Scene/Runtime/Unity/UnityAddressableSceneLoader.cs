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

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Scene.Tests")]

namespace UnityArchitect.Platforms.Unity.Scene
{
    internal sealed class UnityAddressableSceneLoader :
        IProgressSceneLoader
    {
        private readonly IServiceProvider _serviceProvider;

        public UnityAddressableSceneLoader(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        public Task<ISceneOperation> LoadAsync(
            SceneDefinition definition,
            CancellationToken cancellationToken = default)
        {
            return LoadInternalAsync(definition, null, cancellationToken)
                .AsTask();
        }

        public Task<ISceneOperation> LoadAsync(
            SceneDefinition definition,
            IProgress<float> progress,
            CancellationToken cancellationToken = default)
        {
            return LoadInternalAsync(definition, progress, cancellationToken)
                .AsTask();
        }

        private async UniTask<ISceneOperation> LoadInternalAsync(
            SceneDefinition definition,
            IProgress<float> progress,
            CancellationToken cancellationToken)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (string.IsNullOrWhiteSpace(definition.Asset))
            {
                throw new InvalidOperationException($"Scene asset for '{definition.Id}' is not configured.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            AsyncOperationHandle<SceneInstance> loadHandle =
                Addressables.LoadSceneAsync(definition.Asset, LoadSceneMode.Additive, false);
            UnitySceneOperation operation = null;

            using (SceneTimingTrace trace = SceneTimingTrace.Start($"addressableScene id={definition.Id}", "addressables-load"))
            {
                try
                {
                    await WaitForLoadAsync(loadHandle, progress, cancellationToken);
                    trace.Stage("operation-creation");

                    if (loadHandle.Status != AsyncOperationStatus.Succeeded)
                    {
                        throw new InvalidOperationException(
                            $"Addressables failed to load scene '{definition.Id}'.",
                            loadHandle.OperationException);
                    }

                    operation = new UnitySceneOperation(definition.Id, loadHandle, _serviceProvider);
                    ReportProgress(progress, 1f);

                    if (cancellationToken.IsCancellationRequested)
                    {
                        trace.Stage("canceled-load-cleanup");
                        await operation.UnloadAsync(CancellationToken.None).AsUniTask();
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    trace.Complete();
                    return operation;
                }
                catch (Exception loadException)
                {
                    trace.Stage("cleanup-after-failure");
                    Exception failure = await CleanupAfterFailureAsync(
                        definition,
                        operation,
                        loadHandle,
                        loadException,
                        cancellationToken);

                    if (failure != null)
                    {
                        throw failure;
                    }

                    throw;
                }
            }
        }

        private static async UniTask WaitForLoadAsync(
            AsyncOperationHandle<SceneInstance> loadHandle,
            IProgress<float> progress,
            CancellationToken cancellationToken)
        {
            ReportProgress(progress, 0f);

            while (!loadHandle.IsDone)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReportProgress(progress, loadHandle.PercentComplete);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }

            await loadHandle.ToUniTask(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Releases what the failed load still holds. Returns an aggregate to throw when cleanup also failed
        /// (null when the original exception should simply be rethrown).
        /// </summary>
        private static async UniTask<Exception> CleanupAfterFailureAsync(
            SceneDefinition definition,
            UnitySceneOperation operation,
            AsyncOperationHandle<SceneInstance> loadHandle,
            Exception loadException,
            CancellationToken cancellationToken)
        {
            Exception cleanupException = null;

            try
            {
                if (operation != null)
                {
                    await operation.UnloadAsync(CancellationToken.None).AsUniTask();
                }
                else if (loadHandle.IsValid())
                {
                    await CleanupUncommittedLoadAsync(loadHandle);
                }
            }
            catch (Exception exception)
            {
                cleanupException = exception;
            }

            if (cleanupException == null)
            {
                return null;
            }

            if (loadException is OperationCanceledException && cancellationToken.IsCancellationRequested)
            {
                Debug.LogException(
                    new InvalidOperationException(
                        $"Scene '{definition.Id}' cleanup failed after load cancellation.",
                        cleanupException));
                return null;
            }

            return new AggregateException(
                $"Scene '{definition.Id}' failed during load and cleanup.",
                loadException,
                cleanupException);
        }

        internal static async UniTask CleanupUncommittedLoadAsync(AsyncOperationHandle<SceneInstance> loadHandle)
        {
            await CleanupUncommittedLoadAsync(loadHandle, Addressables.Release);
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
                    await loadHandle.ToUniTask(cancellationToken: CancellationToken.None);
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
            await loadHandle.Result.ActivateAsync().ToUniTask(cancellationToken: CancellationToken.None);
            await Addressables
                .UnloadSceneAsync(loadHandle, true)
                .ToUniTask(cancellationToken: CancellationToken.None);
        }

        private static void ReportProgress(IProgress<float> progress, float value)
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
