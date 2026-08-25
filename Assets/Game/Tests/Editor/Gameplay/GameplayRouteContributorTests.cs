using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Resource;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayRouteContributorTests
    {
        private const string GameplayConfigPath =
            "Assets/Game/Features/Gameplay/Configs/GameplayConfig.asset";

        private GameObject _contentRoot;

        [TearDown]
        public void TearDown()
        {
            if (_contentRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_contentRoot);
            }
        }

        [Test]
        public void AppliesTo_OnlyAcceptsConfiguredGameplayRoute()
        {
            GameplayConfig config = LoadConfig();
            GameplayRouteContributor contributor = CreateContributor(
                config,
                new RecordingResourceService(),
                new RecordingUnityResourceService());

            Assert.That(contributor.AppliesTo(config.Route), Is.True);
            Assert.That(contributor.AppliesTo(config.ReturnRoute), Is.False);
            Assert.That(contributor.AppliesTo(null), Is.False);
        }

        [Test]
        public async Task PrepareAsync_WhenReleased_OwnsContentExactlyOnce()
        {
            GameplayConfig config = LoadConfig();
            RecordingResourceService resources =
                new RecordingResourceService();
            RecordingUnityResourceService unityResources =
                new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(
                config,
                resources,
                unityResources);
            Attach(contributor);

            IApplicationRouteLease lease =
                await contributor.PrepareAsync(config.Route);

            Assert.That(resources.LoadedKey, Is.EqualTo(config.LevelAddress));
            Assert.That(resources.ReleaseCount, Is.EqualTo(1));
            Assert.That(unityResources.ActiveInstanceCount, Is.EqualTo(1));
            Assert.That(
                unityResources.LastParent,
                Is.EqualTo(_contentRoot.transform));

            await lease.ReleaseAsync();
            await lease.ReleaseAsync();

            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
            Assert.That(unityResources.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public void PrepareAsync_WhenInstantiationFails_ReleasesPreload()
        {
            GameplayConfig config = LoadConfig();
            RecordingResourceService resources =
                new RecordingResourceService();
            RecordingUnityResourceService unityResources =
                new RecordingUnityResourceService
                {
                    InstantiateException =
                        new InvalidOperationException("failed")
                };
            GameplayRouteContributor contributor = CreateContributor(
                config,
                resources,
                unityResources);
            Attach(contributor);

            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await contributor.PrepareAsync(config.Route));

            Assert.That(resources.ReleaseCount, Is.EqualTo(1));
            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
        }

        [Test]
        public void PrepareAsync_ForDifferentRoute_IsRejectedBeforeLoading()
        {
            GameplayConfig config = LoadConfig();
            RecordingResourceService resources =
                new RecordingResourceService();
            GameplayRouteContributor contributor = CreateContributor(
                config,
                resources,
                new RecordingUnityResourceService());
            Attach(contributor);

            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await contributor.PrepareAsync(config.ReturnRoute));
            Assert.That(resources.LoadedKey, Is.Null);
        }

        private static GameplayConfig LoadConfig()
        {
            GameplayConfig config =
                AssetDatabase.LoadAssetAtPath<GameplayConfig>(
                    GameplayConfigPath);
            Assert.That(config, Is.Not.Null);
            Assert.DoesNotThrow(config.Validate);
            return config;
        }

        private static GameplayRouteContributor CreateContributor(
            GameplayConfig config,
            IResourceService resources,
            IUnityResourceService unityResources)
        {
            return new GameplayRouteContributor(
                config,
                resources,
                unityResources);
        }

        private void Attach(GameplayRouteContributor contributor)
        {
            _contentRoot = new GameObject("ContentRoot");
            contributor.Attach(
                new RecordingGameplayView(_contentRoot.transform));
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

        private sealed class RecordingResourceService : IResourceService
        {
            public string LoadedKey { get; private set; }
            public int ReleaseCount { get; private set; }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
                string key,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LoadedKey = key;
                return Task.FromResult<IResourceHandle<TResource>>(
                    new RecordingResourceHandle<TResource>(
                        key,
                        () => ReleaseCount++));
            }
        }

        private sealed class RecordingResourceHandle<TResource> :
            IResourceHandle<TResource>
        {
            private readonly Action _onRelease;

            public string Key { get; }
            public Type ResourceType => typeof(TResource);
            public bool IsReleased { get; private set; }
            public TResource Value => default;
            object IResourceHandle.Value => Value;

            public RecordingResourceHandle(
                string key,
                Action onRelease)
            {
                Key = key;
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
            public Exception InstantiateException { get; set; }
            public int ActiveInstanceCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public Transform LastParent { get; private set; }

            public Task<IUnityResourceInstanceHandle>
                InstantiateHandleAsync(
                    string key,
                    Transform parent = null,
                    bool instantiateInWorldSpace = false,
                    CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (InstantiateException != null)
                {
                    return Task.FromException<IUnityResourceInstanceHandle>(
                        InstantiateException);
                }

                LastParent = parent;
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
    }
}
