using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Gameplay;
using Game.Loading;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scene;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayFlowTests
    {
        private const string GameplayConfigPath =
            "Assets/Game/Features/Gameplay/Configs/GameplayConfig.asset";
        private const string TransitionConfigPath =
            "Assets/Game/Configs/Presentation/TransitionConfig.asset";

        private GameObject _contentRoot;
        private GameplayFlow _flow;

        [TearDown]
        public void TearDown()
        {
            _flow?.Dispose();

            if (_contentRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_contentRoot);
            }
        }

        [Test]
        public async Task RoundTrip_WhenSuccessful_CommitsAndReleasesOwnership()
        {
            List<string> operations = new List<string>();
            RecordingSceneService scenes =
                new RecordingSceneService(operations);
            RecordingResourceService resources =
                new RecordingResourceService();
            RecordingUnityResourceService unityResources =
                new RecordingUnityResourceService();
            RecordingTransitionService transitions =
                new RecordingTransitionService(operations);
            RecordingInputService input = new RecordingInputService();
            RecordingLoadingFlow loading = new RecordingLoadingFlow();
            _flow = CreateFlow(
                scenes,
                resources,
                unityResources,
                transitions,
                input,
                loading);
            AttachView();

            await _flow.StartGameplayAsync();

            Assert.That(_flow.IsGameplayActive, Is.True);
            Assert.That(scenes.ActiveSceneId, Is.EqualTo("gameplay"));
            Assert.That(scenes.IsLoaded("menu"), Is.False);
            Assert.That(scenes.IsLoaded("navigation-loading"), Is.False);
            Assert.That(unityResources.ActiveInstanceCount, Is.EqualTo(1));
            Assert.That(resources.ReleaseCount, Is.EqualTo(1));
            Assert.That(input.ActiveSuspensionCount, Is.Zero);
            AssertOwnerReleasedBeforeLastReveal(
                operations,
                "menu");

            operations.Clear();

            await _flow.ReturnToMenuAsync();

            Assert.That(_flow.IsGameplayActive, Is.False);
            Assert.That(scenes.ActiveSceneId, Is.EqualTo("menu"));
            Assert.That(scenes.IsLoaded("gameplay"), Is.False);
            Assert.That(scenes.IsLoaded("navigation-loading"), Is.False);
            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
            Assert.That(unityResources.ReleaseCount, Is.EqualTo(1));
            Assert.That(input.AcquireSuspensionCount, Is.EqualTo(2));
            Assert.That(input.ActiveSuspensionCount, Is.Zero);
            Assert.That(transitions.CoverCount, Is.EqualTo(4));
            Assert.That(transitions.RevealCount, Is.EqualTo(4));
            Assert.That(loading.ProgressValues, Does.Contain(0f));
            Assert.That(loading.ProgressValues, Does.Contain(1f));
            Assert.That(
                loading.Messages,
                Does.Contain("ui.loading.enter_gameplay"));
            Assert.That(
                loading.Messages,
                Does.Contain("ui.loading.return_menu"));
            AssertOwnerReleasedBeforeLastReveal(
                operations,
                "gameplay");
        }

        [Test]
        public void StartGameplay_WhenResourceLoadFails_RestoresMenuAndCleansScenes()
        {
            RecordingSceneService scenes = new RecordingSceneService();
            RecordingResourceService resources =
                new RecordingResourceService
                {
                    LoadException = new InvalidOperationException("failed")
                };
            RecordingUnityResourceService unityResources =
                new RecordingUnityResourceService();
            RecordingTransitionService transitions =
                new RecordingTransitionService();
            RecordingInputService input = new RecordingInputService();
            _flow = CreateFlow(
                scenes,
                resources,
                unityResources,
                transitions,
                input,
                new RecordingLoadingFlow());
            AttachView();

            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await _flow.StartGameplayAsync());

            Assert.That(_flow.IsGameplayActive, Is.False);
            Assert.That(scenes.ActiveSceneId, Is.EqualTo("menu"));
            Assert.That(scenes.IsLoaded("gameplay"), Is.False);
            Assert.That(scenes.IsLoaded("navigation-loading"), Is.False);
            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
            Assert.That(input.ActiveSuspensionCount, Is.Zero);
            Assert.That(transitions.IsCovered, Is.False);
        }

        [Test]
        public void StartGameplay_WhenAlreadyCancelled_DoesNotChangeOwnership()
        {
            RecordingSceneService scenes = new RecordingSceneService();
            RecordingInputService input = new RecordingInputService();
            _flow = CreateFlow(
                scenes,
                new RecordingResourceService(),
                new RecordingUnityResourceService(),
                new RecordingTransitionService(),
                input,
                new RecordingLoadingFlow());
            AttachView();
            using (CancellationTokenSource source =
                   new CancellationTokenSource())
            {
                source.Cancel();

                Assert.CatchAsync<OperationCanceledException>(async () =>
                    await _flow.StartGameplayAsync(source.Token));
            }

            Assert.That(scenes.ActiveSceneId, Is.EqualTo("menu"));
            Assert.That(scenes.IsLoaded("navigation-loading"), Is.False);
            Assert.That(input.ActiveSuspensionCount, Is.Zero);
        }

        [Test]
        public async Task Shutdown_DuringEntry_AwaitsRollbackBeforeDisposal()
        {
            RecordingSceneService scenes = new RecordingSceneService();
            CancellableResourceService resources =
                new CancellableResourceService();
            RecordingInputService input = new RecordingInputService();
            _flow = CreateFlow(
                scenes,
                resources,
                new RecordingUnityResourceService(),
                new RecordingTransitionService(),
                input,
                new RecordingLoadingFlow());
            AttachView();

            Task entryTask = _flow.StartGameplayAsync().AsTask();
            await resources.LoadStarted;

            Task shutdownTask = _flow.ShutdownAsync();

            Assert.CatchAsync<OperationCanceledException>(async () =>
                await entryTask);
            await shutdownTask;
            await _flow.ShutdownAsync();

            Assert.That(scenes.ActiveSceneId, Is.EqualTo("menu"));
            Assert.That(scenes.IsLoaded("gameplay"), Is.False);
            Assert.That(scenes.IsLoaded("navigation-loading"), Is.False);
            Assert.That(input.ActiveSuspensionCount, Is.Zero);
        }

        private GameplayFlow CreateFlow(
            ISceneService scenes,
            IResourceService resources,
            IUnityResourceService unityResources,
            ITransitionService transitions,
            IInputService input,
            ILoadingFlow loading)
        {
            GameplayConfig config =
                AssetDatabase.LoadAssetAtPath<GameplayConfig>(
                    GameplayConfigPath);
            TransitionConfig transitionConfig =
                AssetDatabase.LoadAssetAtPath<TransitionConfig>(
                    TransitionConfigPath);
            Assert.That(config, Is.Not.Null);
            Assert.That(transitionConfig, Is.Not.Null);

            return new GameplayFlow(
                config,
                scenes,
                resources,
                unityResources,
                transitions,
                transitionConfig,
                input,
                loading,
                new NoopLogService());
        }

        private void AttachView()
        {
            _contentRoot = new GameObject("ContentRoot");
            _flow.Attach(new RecordingGameplayView(_contentRoot.transform));
        }

        private static void AssertOwnerReleasedBeforeLastReveal(
            List<string> operations,
            string previousOwner)
        {
            int ownerUnload = operations.IndexOf(
                $"unload:{previousOwner}");
            int loadingUnload = operations.IndexOf(
                "unload:navigation-loading");
            int reveal = operations.LastIndexOf("reveal");

            Assert.That(ownerUnload, Is.GreaterThanOrEqualTo(0));
            Assert.That(loadingUnload, Is.GreaterThan(ownerUnload));
            Assert.That(reveal, Is.GreaterThan(loadingUnload));
        }

        private sealed class RecordingGameplayView : IGameplayView
        {
            public event Action ReturnToMenuRequested
            {
                add { }
                remove { }
            }

            public Transform ContentRoot { get; }

            public RecordingGameplayView(Transform contentRoot)
            {
                ContentRoot = contentRoot;
            }

            public void SetReturnToMenuBusy(bool isBusy)
            {
            }

            public void SetReturnToMenuInteractable(bool isInteractable)
            {
            }
        }

        private sealed class RecordingSceneService : ISceneService
        {
            private readonly List<string> _operations;
            private readonly HashSet<string> _loaded =
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "menu"
                };
            private readonly HashSet<string> _initialized =
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "menu"
                };

            public string ActiveSceneId { get; private set; } = "menu";

            public RecordingSceneService(
                List<string> operations = null)
            {
                _operations = operations;
            }

            public bool IsLoaded(string sceneId) =>
                _loaded.Contains(sceneId);

            public bool IsContentActivated(string sceneId) =>
                _initialized.Contains(sceneId);

            public bool IsInitialized(string sceneId) =>
                _initialized.Contains(sceneId);

            public bool IsEntered(string sceneId) =>
                string.Equals(
                    ActiveSceneId,
                    sceneId,
                    StringComparison.Ordinal);

            public Task LoadAsync(
                SceneRequest request,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _loaded.Add(request.SceneId);
                request.Progress?.Report(1f);
                if (request.ActivateOnLoad)
                {
                    _initialized.Add(request.SceneId);
                }

                if (request.SetActiveScene)
                {
                    ActiveSceneId = request.SceneId;
                }

                return Task.CompletedTask;
            }

            public Task ActivateContentAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _initialized.Add(sceneId);
                return Task.CompletedTask;
            }

            public Task SetAsActiveSceneAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!_initialized.Contains(sceneId))
                {
                    throw new InvalidOperationException();
                }

                ActiveSceneId = sceneId;
                return Task.CompletedTask;
            }

            public Task PrepareAsync(
                string sceneId,
                bool setAsActiveScene,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _initialized.Add(sceneId);
                if (setAsActiveScene)
                {
                    ActiveSceneId = sceneId;
                }

                return Task.CompletedTask;
            }

            public Task UnloadAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _operations?.Add($"unload:{sceneId}");
                _loaded.Remove(sceneId);
                _initialized.Remove(sceneId);
                if (ActiveSceneId == sceneId)
                {
                    ActiveSceneId = null;
                }

                return Task.CompletedTask;
            }
        }

        private sealed class RecordingResourceService : IResourceService
        {
            public Exception LoadException { get; set; }
            public int ReleaseCount { get; private set; }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
                string key,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (LoadException != null)
                {
                    return Task.FromException<IResourceHandle<TResource>>(
                        LoadException);
                }

                TResource value = default;
                if (typeof(TResource) == typeof(GameObject))
                {
                    value = (TResource)(object)new GameObject("PreloadedLevel");
                }

                return Task.FromResult<IResourceHandle<TResource>>(
                    new RecordingResourceHandle<TResource>(
                        key,
                        value,
                        () =>
                        {
                            ReleaseCount++;
                            if (value is GameObject gameObject)
                            {
                                UnityEngine.Object.DestroyImmediate(gameObject);
                            }
                        }));
            }
        }

        private sealed class CancellableResourceService : IResourceService
        {
            private readonly TaskCompletionSource<bool> _loadStarted =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public Task LoadStarted => _loadStarted.Task;

            public async Task<IResourceHandle<TResource>>
                LoadAsync<TResource>(
                    string key,
                    CancellationToken cancellationToken = default)
            {
                _loadStarted.TrySetResult(true);
                await Task.Delay(
                    Timeout.Infinite,
                    cancellationToken);
                throw new InvalidOperationException(
                    "The cancellable load unexpectedly completed.");
            }
        }

        private sealed class RecordingResourceHandle<TResource> :
            IResourceHandle<TResource>
        {
            private readonly Action _onRelease;

            public string Key { get; }
            public Type ResourceType => typeof(TResource);
            public bool IsReleased { get; private set; }
            public TResource Value { get; }
            object IResourceHandle.Value => Value;

            public RecordingResourceHandle(
                string key,
                TResource value,
                Action onRelease)
            {
                Key = key;
                Value = value;
                _onRelease = onRelease;
            }

            public void Release()
            {
                if (IsReleased)
                {
                    return;
                }

                IsReleased = true;
                _onRelease();
            }

            public void Dispose() => Release();
        }

        private sealed class RecordingUnityResourceService :
            IUnityResourceService
        {
            public int ActiveInstanceCount { get; private set; }
            public int ReleaseCount { get; private set; }

            public Task<IUnityResourceInstanceHandle>
                InstantiateHandleAsync(
                    string key,
                    Transform parent = null,
                    bool instantiateInWorldSpace = false,
                    CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                GameObject instance = new GameObject("GameplayLevel");
                instance.transform.SetParent(parent, instantiateInWorldSpace);
                ActiveInstanceCount++;
                return Task.FromResult<IUnityResourceInstanceHandle>(
                    new RecordingInstanceHandle(this, key, instance));
            }

            public async Task<GameObject> InstantiateAsync(
                string key,
                Transform parent = null,
                bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                IUnityResourceInstanceHandle handle =
                    await InstantiateHandleAsync(
                        key,
                        parent,
                        instantiateInWorldSpace,
                        cancellationToken);
                return handle.Instance;
            }

            public void ReleaseInstance(GameObject instance)
            {
                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            private sealed class RecordingInstanceHandle :
                IUnityResourceInstanceHandle
            {
                private readonly RecordingUnityResourceService _owner;

                public string Key { get; }
                public GameObject Instance { get; private set; }
                public bool IsReleased { get; private set; }

                public RecordingInstanceHandle(
                    RecordingUnityResourceService owner,
                    string key,
                    GameObject instance)
                {
                    _owner = owner;
                    Key = key;
                    Instance = instance;
                }

                public void Release()
                {
                    if (IsReleased)
                    {
                        return;
                    }

                    IsReleased = true;
                    if (Instance != null)
                    {
                        UnityEngine.Object.DestroyImmediate(Instance);
                        Instance = null;
                    }

                    _owner.ActiveInstanceCount--;
                    _owner.ReleaseCount++;
                }

                public void Dispose() => Release();
            }
        }

        private sealed class RecordingTransitionService : ITransitionService
        {
            private readonly List<string> _operations;

            public bool IsCovered { get; private set; }
            public bool IsTransitioning => false;
            public int CoverCount { get; private set; }
            public int RevealCount { get; private set; }

            public RecordingTransitionService(
                List<string> operations = null)
            {
                _operations = operations;
            }

            public UniTask CoverAsync(
                CancellationToken cancellationToken = default)
            {
                return CoverAsync(0f, cancellationToken);
            }

            public UniTask CoverAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IsCovered = true;
                CoverCount++;
                return UniTask.CompletedTask;
            }

            public UniTask RevealAsync(
                CancellationToken cancellationToken = default)
            {
                return RevealAsync(0f, cancellationToken);
            }

            public UniTask RevealAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IsCovered = false;
                RevealCount++;
                _operations?.Add("reveal");
                return UniTask.CompletedTask;
            }

            public void SetCoveredImmediate()
            {
                IsCovered = true;
            }

            public void SetRevealedImmediate()
            {
                IsCovered = false;
            }
        }

        private sealed class RecordingInputService : IInputService
        {
            public IReadOnlyList<IInputMap> Maps =>
                Array.Empty<IInputMap>();
            public bool IsSuspended => ActiveSuspensionCount > 0;
            public int AcquireSuspensionCount { get; private set; }
            public int ActiveSuspensionCount { get; private set; }

            public bool ContainsMap(string mapId) => false;

            public bool TryGetMap(string mapId, out IInputMap map)
            {
                map = null;
                return false;
            }

            public IInputMap GetMap(string mapId) =>
                throw new InvalidOperationException();
            public IInputMapHandle AcquireMap(string mapId) =>
                throw new InvalidOperationException();

            public IInputSuspensionHandle AcquireSuspension()
            {
                AcquireSuspensionCount++;
                ActiveSuspensionCount++;
                return new RecordingSuspensionHandle(this);
            }

            public void EnableMap(string mapId)
            {
            }

            public void DisableMap(string mapId)
            {
            }

            public void DisableAll()
            {
            }

            private sealed class RecordingSuspensionHandle :
                IInputSuspensionHandle
            {
                private RecordingInputService _owner;

                public bool IsActive => _owner != null;

                public RecordingSuspensionHandle(
                    RecordingInputService owner)
                {
                    _owner = owner;
                }

                public void Dispose()
                {
                    if (_owner == null)
                    {
                        return;
                    }

                    _owner.ActiveSuspensionCount--;
                    _owner = null;
                }
            }
        }

        private sealed class RecordingLoadingFlow : ILoadingFlow
        {
            public List<float> ProgressValues { get; } = new List<float>();
            public List<string> Messages { get; } = new List<string>();

            public UniTask WaitUntilReadyAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return UniTask.CompletedTask;
            }

            public UniTask ShowAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return UniTask.CompletedTask;
            }

            public void ReportProgress(
                float progress,
                string message = null)
            {
                ProgressValues.Add(progress);
                if (!string.IsNullOrWhiteSpace(message))
                {
                    Messages.Add(message);
                }
            }

            public async UniTask RunAsync(
                Func<CancellationToken, UniTask> operation,
                CancellationToken cancellationToken = default)
            {
                await operation(cancellationToken);
            }
        }

        private sealed class NoopLogService : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => false;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }
    }
}
