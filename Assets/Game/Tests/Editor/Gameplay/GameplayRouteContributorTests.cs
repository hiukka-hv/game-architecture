using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Time;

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
            Assert.That(unityResources.ActiveInstanceCount, Is.EqualTo(2));
            Assert.That(
                unityResources.ParentByKey[config.LevelAddress],
                Is.EqualTo(_contentRoot.transform));

            await lease.ReleaseAsync();
            await lease.ReleaseAsync();

            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
            Assert.That(unityResources.ReleaseCount, Is.EqualTo(2));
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
                unityResources,
                new RecordingInputService(config),
                new RecordingLifecycle(),
                new RecordingGameClock());
        }

        private void Attach(GameplayRouteContributor contributor)
        {
            _contentRoot = new GameObject(
                "ContentRoot",
                typeof(RectTransform),
                typeof(GameplaySceneContext));
            RectTransform root = (RectTransform)_contentRoot.transform;
            RectTransform playerRoot = CreateRoot("PlayerRoot", root);
            RectTransform runtimeEntitiesRoot = CreateRoot(
                "RuntimeEntities",
                root);
            GameplaySceneContext context =
                _contentRoot.GetComponent<GameplaySceneContext>();
            SetField(context, "levelRoot", root);
            SetField(context, "playerRoot", playerRoot);
            SetField(context, "runtimeEntitiesRoot", runtimeEntitiesRoot);
            SetField(context, "movementBounds", root);
            contributor.Attach(
                new RecordingGameplayView(root),
                context);
        }

        private static RectTransform CreateRoot(
            string name,
            Transform parent)
        {
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            return (RectTransform)root.transform;
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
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
            public Dictionary<string, Transform> ParentByKey { get; } =
                new Dictionary<string, Transform>();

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

                ParentByKey[key] = parent;
                GameObject instance = key.Contains("players/")
                    ? CreatePlayer()
                    : new GameObject("GameplayLevel");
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

            private static GameObject CreatePlayer()
            {
                GameObject player = new GameObject(
                    "GameplayPlayer",
                    typeof(RectTransform),
                    typeof(GameplayPlayerMotor));
                GameplayPlayerMotor motor =
                    player.GetComponent<GameplayPlayerMotor>();
                SetField(motor, "body", player.transform);
                return player;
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

        private sealed class RecordingInputService : IInputService
        {
            private readonly RecordingInputMap _map;

            public IReadOnlyList<IInputMap> Maps => new[] { _map };
            public bool IsSuspended => false;

            public RecordingInputService(GameplayConfig config)
            {
                _map = new RecordingInputMap(
                    config.GameplayInputMapId,
                    config.MoveActionId);
            }

            public bool ContainsMap(string mapId) =>
                string.Equals(mapId, _map.Id, StringComparison.Ordinal);

            public bool TryGetMap(string mapId, out IInputMap map)
            {
                map = ContainsMap(mapId) ? _map : null;
                return map != null;
            }

            public IInputMap GetMap(string mapId)
            {
                if (!TryGetMap(mapId, out IInputMap map))
                {
                    throw new InvalidOperationException();
                }

                return map;
            }

            public IInputMapHandle AcquireMap(string mapId) =>
                throw new NotSupportedException();

            public IInputSuspensionHandle AcquireSuspension() =>
                throw new NotSupportedException();

            public void EnableMap(string mapId) => GetMap(mapId).Enable();
            public void DisableMap(string mapId) => GetMap(mapId).Disable();
            public void DisableAll() => _map.Disable();
        }

        private sealed class RecordingInputMap : IInputMap
        {
            private readonly RecordingValueAction _move;

            public string Id { get; }
            public bool IsEnabled { get; private set; }
            public IReadOnlyList<IInputAction> Actions => new[] { _move };

            public RecordingInputMap(string id, string moveActionId)
            {
                Id = id;
                _move = new RecordingValueAction(moveActionId);
            }

            public void Enable() => IsEnabled = true;
            public void Disable() => IsEnabled = false;
            public bool ContainsAction(string actionId) =>
                string.Equals(actionId, _move.Id, StringComparison.Ordinal);

            public bool TryGetAction(
                string actionId,
                out IInputAction action)
            {
                action = ContainsAction(actionId) ? _move : null;
                return action != null;
            }

            public IInputAction GetAction(string actionId)
            {
                if (!TryGetAction(actionId, out IInputAction action))
                {
                    throw new InvalidOperationException();
                }

                return action;
            }

            public bool TryGetValueAction<TValue>(
                string actionId,
                out IInputValueAction<TValue> action)
            {
                action = ContainsAction(actionId) &&
                         typeof(TValue) == typeof(Vector2)
                    ? (IInputValueAction<TValue>)(object)_move
                    : null;
                return action != null;
            }

            public IInputValueAction<TValue> GetValueAction<TValue>(
                string actionId)
            {
                if (!TryGetValueAction(
                        actionId,
                        out IInputValueAction<TValue> action))
                {
                    throw new InvalidOperationException();
                }

                return action;
            }
        }

        private sealed class RecordingValueAction :
            IInputValueAction<Vector2>
        {
            public string Id { get; }
            public bool IsEnabled => true;
            public InputActionPhase Phase => InputActionPhase.Waiting;
            public Vector2 Value => Vector2.zero;

            public event Action Started
            {
                add { }
                remove { }
            }

            public event Action Performed
            {
                add { }
                remove { }
            }

            public event Action Canceled
            {
                add { }
                remove { }
            }

            public event Action<Vector2> ValueChanged
            {
                add { }
                remove { }
            }

            public RecordingValueAction(string id)
            {
                Id = id;
            }
        }

        private sealed class RecordingLifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;

            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }
        }

        private sealed class RecordingGameClock : IGameClock
        {
            public float DeltaTime => 0f;
            public float UnscaledDeltaTime => 0f;
            public float FixedDeltaTime => 0f;
            public float TimeScale => 1f;
            public float DesiredTimeScale => 1f;
            public bool IsPaused => false;

            public event Action<float> TimeScaleChanged
            {
                add { }
                remove { }
            }

            public void SetTimeScale(float value)
            {
            }

            public IGamePauseHandle AcquirePause() =>
                throw new NotSupportedException();
        }
    }
}
