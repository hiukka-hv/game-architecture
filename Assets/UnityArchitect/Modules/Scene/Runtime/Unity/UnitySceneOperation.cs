using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityArchitect.Core.Application;
using UnityArchitect.Systems.Scene;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Stopwatch = System.Diagnostics.Stopwatch;
#endif
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    internal sealed class UnitySceneOperation :
        ISceneOperation
    {
        private readonly AsyncOperationHandle<SceneInstance> _loadHandle;
        private readonly SceneInstance _sceneInstance;
        private readonly IServiceProvider _serviceProvider;
        private readonly SemaphoreSlim _gate;

        private ISceneRoot _sceneRoot;

        private volatile bool _isContentActivated;
        private volatile bool _isUnloaded;

        public string SceneId { get; }

        public bool IsContentActivated =>
            _isContentActivated &&
            !_isUnloaded;

        public bool IsInitialized =>
            !_isUnloaded &&
            _sceneRoot != null &&
            _sceneRoot.IsInitialized;

        public bool IsEntered =>
            !_isUnloaded &&
            _sceneRoot != null &&
            _sceneRoot.IsEntered;

        public UnitySceneOperation(
            string sceneId,
            AsyncOperationHandle<SceneInstance> loadHandle,
            IServiceProvider serviceProvider)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                throw new ArgumentException(
                    "Scene id cannot be null or whitespace.",
                    nameof(sceneId));
            }

            if (!loadHandle.IsValid())
            {
                throw new ArgumentException(
                    $"Load handle for scene '{sceneId}' is invalid.",
                    nameof(loadHandle));
            }

            if (loadHandle.Status !=
                AsyncOperationStatus.Succeeded)
            {
                throw new ArgumentException(
                    $"Load handle for scene '{sceneId}' has not completed successfully.",
                    nameof(loadHandle));
            }

            SceneId = sceneId;
            _loadHandle = loadHandle;
            _sceneInstance = loadHandle.Result;

            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(
                    nameof(serviceProvider));

            _gate = new SemaphoreSlim(1, 1);
        }

        public Task ActivateContentAsync(
            CancellationToken cancellationToken = default)
        {
            return ActivateContentInternalAsync(
                    cancellationToken)
                .AsTask();
        }

        public Task SetAsActiveSceneAsync(
            CancellationToken cancellationToken = default)
        {
            return SetAsActiveSceneInternalAsync(
                    cancellationToken)
                .AsTask();
        }

        public Task UnloadAsync(
            CancellationToken cancellationToken = default)
        {
            return UnloadInternalAsync(
                    cancellationToken)
                .AsTask();
        }

        public Task EnterAsync(
            CancellationToken cancellationToken = default)
        {
            return EnterInternalAsync(cancellationToken)
                .AsTask();
        }

        public Task ExitAsync(
            CancellationToken cancellationToken = default)
        {
            return ExitInternalAsync(cancellationToken)
                .AsTask();
        }

        private async UniTask ActivateContentInternalAsync(
            CancellationToken cancellationToken)
        {
            ThrowIfUnloaded();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Stopwatch timing = Stopwatch.StartNew();
            string stage = "waiting-gate";
            long gateMs = 0;
            long mainThreadMs = 0;
            long activationMs = 0;
            long failedAtMs = 0;
            bool completed = false;
#endif

            try
            {
                await _gate
                    .WaitAsync(cancellationToken)
                    .AsUniTask();
            }
            catch
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SceneTiming] sceneOperation id={SceneId} " +
                          $"action=activate stage={stage} completed=false " +
                          $"totalMs={timing.ElapsedMilliseconds}");
#endif
                throw;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            gateMs = timing.ElapsedMilliseconds;
#endif

            try
            {
                ThrowIfUnloaded();

                if (IsInitialized)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    completed = true;
                    stage = "already-initialized";
#endif
                    return;
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                stage = "switch-to-main-thread";
#endif
                await UniTask.SwitchToMainThread(
                    cancellationToken);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                mainThreadMs = timing.ElapsedMilliseconds - gateMs;
                stage = "unity-activation";
#endif
                if (!_isContentActivated)
                {
                    await ActivateUnityContentAsync(
                        cancellationToken);
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                activationMs = timing.ElapsedMilliseconds - gateMs - mainThreadMs;
                stage = "scene-root-initialization";
#endif
                cancellationToken.ThrowIfCancellationRequested();

                if (_sceneRoot == null)
                {
                    _sceneRoot =
                        FindRequiredSceneRoot(
                            _sceneInstance.Scene);
                }

                await InitializeSceneRootAsync(
                    cancellationToken);

                if (!_sceneRoot.IsInitialized)
                {
                    throw new InvalidOperationException(
                        $"Scene root for scene '{SceneId}' " +
                        "did not complete initialization.");
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                completed = true;
#endif
            }
            catch (Exception initializationException)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                failedAtMs = timing.ElapsedMilliseconds;
#endif
                try
                {
                    await CleanupFailedInitializationAsync();
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        $"Scene '{SceneId}' failed during initialization " +
                        "and cleanup.",
                        initializationException,
                        cleanupException);
                }

                throw;
            }
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SceneTiming] sceneOperation id={SceneId} " +
                          $"action=activate stage={stage} completed={completed} " +
                          $"gateMs={gateMs} mainThreadMs={mainThreadMs} " +
                          $"activationMs={activationMs} " +
                          $"failedAtMs={failedAtMs} totalMs={timing.ElapsedMilliseconds}");
#endif
                _gate.Release();
            }
        }

        private async UniTask InitializeSceneRootAsync(
            CancellationToken cancellationToken)
        {
            UnityScene targetScene =
                _sceneInstance.Scene;

            UnityScene previousScene =
                SceneManager.GetActiveScene();

            bool restorePreviousScene =
                previousScene.IsValid() &&
                previousScene.isLoaded &&
                previousScene != targetScene;

            if (restorePreviousScene &&
                !SceneManager.SetActiveScene(targetScene))
            {
                throw new InvalidOperationException(
                    $"Unity failed to make scene '{SceneId}' active " +
                    "temporarily during initialization.");
            }

            try
            {
                await _sceneRoot.InitializeAsync(
                    _serviceProvider,
                    cancellationToken);
            }
            finally
            {
                if (restorePreviousScene &&
                    previousScene.IsValid() &&
                    previousScene.isLoaded &&
                    !SceneManager.SetActiveScene(previousScene))
                {
                    Debug.LogError(
                        $"Unity failed to restore active scene " +
                        $"'{previousScene.name}' after initializing '{SceneId}'.");
                }
            }
        }

        private async UniTask EnterInternalAsync(
            CancellationToken cancellationToken)
        {
            ThrowIfUnloaded();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Stopwatch timing = Stopwatch.StartNew();
            bool completed = false;
#endif

            await _gate
                .WaitAsync(cancellationToken)
                .AsUniTask();

            try
            {
                ThrowIfUnloaded();

                if (!IsInitialized)
                {
                    throw new InvalidOperationException(
                        $"Scene '{SceneId}' must be initialized before entering.");
                }

                await _sceneRoot.EnterAsync(cancellationToken);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                completed = true;
#endif
            }
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SceneTiming] sceneOperation id={SceneId} " +
                          $"action=enter completed={completed} " +
                          $"totalMs={timing.ElapsedMilliseconds}");
#endif
                _gate.Release();
            }
        }

        private async UniTask ExitInternalAsync(
            CancellationToken cancellationToken)
        {
            if (_isUnloaded || _sceneRoot == null)
            {
                return;
            }

            await _gate
                .WaitAsync(cancellationToken)
                .AsUniTask();

            try
            {
                if (!_isUnloaded && _sceneRoot != null)
                {
                    await _sceneRoot.ExitAsync(cancellationToken);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        private async UniTask ActivateUnityContentAsync(
            CancellationToken cancellationToken)
        {
            await ActivateUnityContentCoreAsync();

            ValidateScene();

            cancellationToken.ThrowIfCancellationRequested();
        }

        private async UniTask ActivateUnityContentCoreAsync()
        {
            AsyncOperation activationOperation =
                _sceneInstance.ActivateAsync();

            if (activationOperation == null)
            {
                throw new InvalidOperationException(
                    $"Unity returned no activation operation " +
                    $"for scene '{SceneId}'.");
            }

            await activationOperation.ToUniTask(
                cancellationToken: CancellationToken.None);

            _isContentActivated = true;
        }

        private async UniTask SetAsActiveSceneInternalAsync(
            CancellationToken cancellationToken)
        {
            ThrowIfUnloaded();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Stopwatch timing = Stopwatch.StartNew();
            bool completed = false;
#endif

            await _gate
                .WaitAsync(cancellationToken)
                .AsUniTask();

            try
            {
                ThrowIfUnloaded();

                if (!_isContentActivated)
                {
                    throw new InvalidOperationException(
                        $"Scene '{SceneId}' content has not been activated.");
                }

                if (!IsInitialized)
                {
                    throw new InvalidOperationException(
                        $"Scene '{SceneId}' root has not been initialized.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                await UniTask.SwitchToMainThread(
                    cancellationToken);

                ValidateScene();

                bool succeeded =
                    SceneManager.SetActiveScene(
                        _sceneInstance.Scene);

                if (!succeeded)
                {
                    throw new InvalidOperationException(
                        $"Unity failed to set scene '{SceneId}' " +
                        "as the active scene.");
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                completed = true;
#endif
            }
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SceneTiming] sceneOperation id={SceneId} " +
                          $"action=set-active completed={completed} " +
                          $"totalMs={timing.ElapsedMilliseconds}");
#endif
                _gate.Release();
            }
        }

        private async UniTask UnloadInternalAsync(
            CancellationToken cancellationToken)
        {
            if (_isUnloaded)
            {
                return;
            }

            await _gate
                .WaitAsync(cancellationToken)
                .AsUniTask();

            try
            {
                if (_isUnloaded)
                {
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (_sceneRoot != null)
                {
                    bool hasPendingCleanup = false;
                    try
                    {
                        await _sceneRoot.ShutdownAsync(
                            CancellationToken.None);
                    }
                    finally
                    {
                        // A retryable root must remain owned until its scope
                        // has released pending cleanup.
                        hasPendingCleanup = HasPendingRootCleanup();
                        if (!hasPendingCleanup)
                        {
                            _sceneRoot = null;
                        }
                    }

                    if (hasPendingCleanup)
                    {
                        throw new InvalidOperationException(
                            $"Scene root for scene '{SceneId}' still owns cleanup.");
                    }
                }

                await UniTask.SwitchToMainThread();

                if (!_isContentActivated)
                {
                    await ActivateUnityContentCoreAsync();
                }

                if (!_sceneInstance.Scene.IsValid())
                {
                    // Unity already destroyed the scene (Play Mode exit or
                    // quit). The load uses ReleaseSceneWhenSceneUnloaded, so
                    // Addressables releases the handle on that unload;
                    // releasing it here would release it twice.
                    _isContentActivated = false;
                    _isUnloaded = true;
                    return;
                }

                AsyncOperationHandle<SceneInstance> unloadHandle =
                    Addressables.UnloadSceneAsync(
                        _loadHandle,
                        true);

                await unloadHandle.ToUniTask();

                if (unloadHandle.Status !=
                    AsyncOperationStatus.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Addressables failed to unload scene '{SceneId}'.",
                        unloadHandle.OperationException);
                }

                _isContentActivated = false;
                _isUnloaded = true;
            }
            finally
            {
                _gate.Release();
            }
        }

        private async UniTask CleanupFailedInitializationAsync()
        {
            if (_sceneRoot == null)
            {
                return;
            }

            try
            {
                await _sceneRoot.ShutdownAsync(
                    CancellationToken.None);
            }
            finally
            {
                if (!HasPendingRootCleanup())
                {
                    _sceneRoot = null;
                }
            }
        }

        private bool HasPendingRootCleanup()
        {
            if (_sceneRoot is UnitySceneRoot unityRoot)
            {
                return unityRoot.HasPendingCleanup;
            }

            return _sceneRoot is IShutdownCleanupState cleanup &&
                   cleanup.HasPendingCleanup;
        }

        private ISceneRoot FindRequiredSceneRoot(
            UnityScene scene)
        {
            ValidateScene();

            GameObject[] rootObjects =
                scene.GetRootGameObjects();

            ISceneRoot result = null;

            for (int rootIndex = 0;
                 rootIndex < rootObjects.Length;
                 rootIndex++)
            {
                MonoBehaviour[] behaviours =
                    rootObjects[rootIndex]
                        .GetComponentsInChildren<MonoBehaviour>(
                            true);

                for (int behaviourIndex = 0;
                     behaviourIndex < behaviours.Length;
                     behaviourIndex++)
                {
                    if (!(behaviours[behaviourIndex] is
                            ISceneRoot sceneRoot))
                    {
                        continue;
                    }

                    if (result != null)
                    {
                        throw new InvalidOperationException(
                            $"Scene '{SceneId}' contains more than one ISceneRoot.");
                    }

                    result = sceneRoot;
                }
            }

            if (result == null)
            {
                throw new InvalidOperationException(
                    $"Scene '{SceneId}' does not contain an ISceneRoot.");
            }

            return result;
        }

        private void ValidateScene()
        {
            UnityScene scene =
                _sceneInstance.Scene;

            if (!scene.IsValid())
            {
                throw new InvalidOperationException(
                    $"Unity scene for id '{SceneId}' is invalid.");
            }

            if (!scene.isLoaded)
            {
                throw new InvalidOperationException(
                    $"Unity scene for id '{SceneId}' is not loaded.");
            }
        }

        private void ThrowIfUnloaded()
        {
            if (_isUnloaded)
            {
                throw new ObjectDisposedException(
                    nameof(UnitySceneOperation),
                    $"Scene '{SceneId}' has already been unloaded.");
            }
        }
    }
}
