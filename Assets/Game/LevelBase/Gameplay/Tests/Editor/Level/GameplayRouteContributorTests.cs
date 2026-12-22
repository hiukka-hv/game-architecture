using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Cysharp.Threading.Tasks;
using Game.Gameplay;
using Game.Mission;
using Game.PlayerProgress.Tests;
using NUnit.Framework;
using UnityArchitect.Systems.LevelFlow;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scheduling;
using InputVector2 = System.Numerics.Vector2;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayRouteContributorTests
    {
        private const string MissionModePath = "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionMode.asset";

        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();

        private const string MissionConfigPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionModeConfig.asset";

        private static MissionModeConfig Mission =>
            AssetDatabase.LoadAssetAtPath<MissionModeConfig>(MissionConfigPath);

        private const string MissionGameplayConfigPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionGameplayConfig.asset";
        private const string GameplayConfigPath =
            "Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset";

        private GameObject _contentRoot;
        private readonly List<RecordingGameObjectPoolService> _pools =
            new List<RecordingGameObjectPoolService>();

        private GamePlayerProgressIntegrationTests.Context _progress;
        private readonly List<IApplicationRouteLease> _contentLeases = new List<IApplicationRouteLease>();

        [SetUp]
        public async Task SetUp()
        {
            _progress = await MissionProgressFixture.CreateAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            foreach (IApplicationRouteLease lease in _contentLeases)
            {
                await lease.ReleaseAsync();
            }

            _contentLeases.Clear();
            if (_progress != null)
            {
                await _progress.DisposeAsync();
                _progress = null;
            }

            foreach (RecordingGameObjectPoolService pool in _pools)
            {
                await pool.ReleaseAllAsync();
            }
            _pools.Clear();
            if (_contentRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_contentRoot);
            }

            _assets.ForEach(UnityEngine.Object.DestroyImmediate);
            _assets.Clear();
        }

        [Test]
        public void NextLevelNumber_WithoutOpenProgress_IsZero()
        {
            GameplayRouteContributor contributor = CreateContributor(LoadConfig(), new RecordingUnityResourceService());

            Assert.That(contributor.NextLevelNumber, Is.EqualTo(0));
        }

        [Test]
        public async Task NextLevelNumber_ForANewPlayer_IsTheFirstLevelWithoutAGameplayScene()
        {
            // The application registers the campaign data through GameplayFeatureInstaller.
            await _progress.DisposeAsync();
            _progress = await GamePlayerProgressIntegrationTests.Context.CreateAsync(configure: catalog =>
            {
                Game.Mission.MissionProgressDefinitions.Register(catalog);
                new LevelCampaignProgress().RegisterDefinitions(catalog);
            });
            GameplayRouteContributor contributor = CreateContributor(LoadConfig(), new RecordingUnityResourceService(),
                null, _progress.Owner);

            Assert.That(contributor.NextLevelNumber, Is.EqualTo(1));
        }

        [Test]
        public void PausePopupRoute_WhenTheModeNamesNone_IsTheFallback()
        {
            GameplayRouteContributor contributor = CreateContributor(LoadConfig(), new RecordingUnityResourceService());

            Assert.That(((IGameplayRouteHost)contributor).PausePopupRoute("gameplay.pause"),
                Is.EqualTo("gameplay.pause"));
        }

        [Test]
        public void AppliesTo_OnlyAcceptsConfiguredGameplayRoute()
        {
            GameplayConfig config = LoadConfig();
            GameplayRouteContributor contributor = CreateContributor(
                config,
                new RecordingUnityResourceService());

            Assert.That(contributor.AppliesTo(config.Route), Is.True);
            Assert.That(contributor.AppliesTo(config.ResolveReturnRoute(ShellRouting())), Is.False);
            Assert.That(contributor.AppliesTo(null), Is.False);
        }

        [Test]
        public async Task PrepareAsync_WhenReleased_OwnsContentExactlyOnce()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService unityResources =
                new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(
                config,
                unityResources);
            Attach(contributor);

            IApplicationRouteLease lease =
                await contributor.PrepareAsync(config.Route);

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
        public async Task Level_WhenMissionFailsAndIsRetried_StartsANewAttemptAndReleasesTheOldOne()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService unityResources = new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(
                config, unityResources);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);
            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Playing));

            Mission.MissionSnapshotChannel.Raise(new MissionSnapshot(0, 3, 0f, false, true, false));

            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Lost));
            Assert.That(contributor.HasNext, Is.False);
            Assert.That(await contributor.RetryAsync(), Is.True);
            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(unityResources.ActiveInstanceCount, Is.EqualTo(2),
                "A retry owns one attempt at a time: the failed attempt's level and player are gone.");

            await lease.ReleaseAsync();

            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Idle));
            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
        }

        [Test]
        public async Task Level_WhenMissionSucceeds_WinsTheLastLevelOfTheCampaign()
        {
            GameplayConfig config = LoadConfig();
            GameplayRouteContributor contributor = CreateContributor(
                config, new RecordingUnityResourceService());
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);

            Mission.MissionSnapshotChannel.Raise(new MissionSnapshot(3, 3, 5f, false, true, true));
            await Task.Yield();

            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Won));
            Assert.That(contributor.HasNext, Is.False, "The template ships one level.");
            Assert.That(await contributor.NextAsync(), Is.False);
            await lease.ReleaseAsync();
        }

        [Test]
        public async Task PrepareAsync_WhenInstantiationFails_LeavesNothingInstantiated()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService unityResources =
                new RecordingUnityResourceService
                {
                    InstantiateException =
                        new InvalidOperationException("failed")
                };
            GameplayRouteContributor contributor = CreateContributor(
                config,
                unityResources);
            Attach(contributor);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await contributor.PrepareAsync(config.Route));

            Assert.That(unityResources.ActiveInstanceCount, Is.Zero);
        }

        [Test]
        public async Task PrepareAsync_ForDifferentRoute_IsRejectedBeforeLoading()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService resources = new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(config, resources);
            Attach(contributor);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await contributor.PrepareAsync(config.ResolveReturnRoute(ShellRouting())));
            Assert.That(resources.ParentByKey, Is.Empty);
        }

        [Test]
        public async Task ReleaseAsync_WhenMissionStopFails_ReleasesContentAndRemembersFailure()
        {
            GameplayConfig config = LoadConfig();
            RecordingGameObjectPoolService pool = new RecordingGameObjectPoolService();
            RecordingUnityResourceService resources = new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(
                config, resources, pool);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);
            pool.ReturnException = new InvalidOperationException("mission pool return failed");

            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await lease.ReleaseAsync());
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(resources.ReleaseCount, Is.EqualTo(2));
            Assert.That(pool.ReturnAttempts, Is.EqualTo(Mission.MissionConfig.ActiveOrbCount));
            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await lease.ReleaseAsync());
            Assert.That(resources.ReleaseCount, Is.EqualTo(2));
            Assert.That(pool.ReturnAttempts, Is.EqualTo(Mission.MissionConfig.ActiveOrbCount));
        }

        [Test]
        public async Task ReleaseAsync_WhenPlayerReleaseFails_StillReleasesLevelExactlyOnce()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService resources = new RecordingUnityResourceService
            {
                ReleaseFailureKey = Mission.PlayerAddress
            };
            GameplayRouteContributor contributor = CreateContributor(
                config, resources);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);

            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await lease.ReleaseAsync());
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(resources.ReleaseCount, Is.EqualTo(2));
            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await lease.ReleaseAsync());
            Assert.That(resources.ReleaseAttempts[Mission.PlayerAddress], Is.EqualTo(1));
            Assert.That(resources.ReleaseAttempts[config.LevelAddress], Is.EqualTo(1));
        }

        [Test]
        public async Task ReleaseAsync_WhenPlayerReleaseIsPending_RetainsContentUntilRetry()
        {
            GameplayConfig config = LoadConfig();
            RecordingGameObjectPoolService pool = new RecordingGameObjectPoolService();
            RecordingUnityResourceService resources = new RecordingUnityResourceService
            {
                PendingReleaseKey = Mission.PlayerAddress,
                PendingReleaseFailures = 1
            };
            GameplayRouteContributor contributor = CreateContributor(
                config, resources, pool);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);
            IShutdownCleanupState cleanup = (IShutdownCleanupState)lease;

            Assert.That(cleanup.HasPendingCleanup, Is.False);
            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await lease.ReleaseAsync());
            Assert.That(cleanup.HasPendingCleanup, Is.True);
            Assert.That(pool.ReturnAttempts, Is.EqualTo(Mission.MissionConfig.ActiveOrbCount));
            int returnAttempts = pool.ReturnAttempts;
            Assert.That(resources.ActiveInstanceCount, Is.EqualTo(2));
            Assert.That(resources.ReleaseAttempts[Mission.PlayerAddress], Is.EqualTo(1));
            Assert.That(resources.ReleaseAttempts.ContainsKey(config.LevelAddress), Is.False);

            await lease.ReleaseAsync();
            await lease.ReleaseAsync();

            Assert.That(cleanup.HasPendingCleanup, Is.False);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(resources.ReleaseAttempts[Mission.PlayerAddress], Is.EqualTo(2));
            Assert.That(resources.ReleaseAttempts[config.LevelAddress], Is.EqualTo(1));
            Assert.That(pool.ReturnAttempts, Is.EqualTo(returnAttempts));
        }

        [Test]
        public async Task ReleaseAsync_WhenLevelReleaseIsPending_RetriesOnlyLevel()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService resources = new RecordingUnityResourceService
            {
                PendingReleaseKey = config.LevelAddress,
                PendingReleaseFailures = 1
            };
            GameplayRouteContributor contributor = CreateContributor(
                config, resources);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);
            IShutdownCleanupState cleanup = (IShutdownCleanupState)lease;

            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await lease.ReleaseAsync());
            Assert.That(cleanup.HasPendingCleanup, Is.True);
            Assert.That(resources.ActiveInstanceCount, Is.EqualTo(1));

            await lease.ReleaseAsync();

            Assert.That(cleanup.HasPendingCleanup, Is.False);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(resources.ReleaseAttempts[Mission.PlayerAddress], Is.EqualTo(1));
            Assert.That(resources.ReleaseAttempts[config.LevelAddress], Is.EqualTo(2));
        }

        [Test]
        public async Task ReleaseAsync_WhenTerminalFailurePrecedesPendingRelease_ReportsItAfterRetry()
        {
            GameplayConfig config = LoadConfig();
            RecordingGameObjectPoolService pool = new RecordingGameObjectPoolService();
            RecordingUnityResourceService resources = new RecordingUnityResourceService
            {
                PendingReleaseKey = Mission.PlayerAddress,
                PendingReleaseFailures = 1
            };
            GameplayRouteContributor contributor = CreateContributor(
                config, resources, pool);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);
            IShutdownCleanupState cleanup = (IShutdownCleanupState)lease;
            InvalidOperationException returnFailure =
                new InvalidOperationException("mission pool return failed");
            pool.ReturnException = returnFailure;

            AggregateException pending = await AsyncAssert.ThrowsAsync<AggregateException>(
                async () => await lease.ReleaseAsync());
            Assert.That(pending.Flatten().InnerExceptions, Does.Contain(returnFailure));
            Assert.That(cleanup.HasPendingCleanup, Is.True);
            int returnAttempts = pool.ReturnAttempts;

            AggregateException terminal = await AsyncAssert.ThrowsAsync<AggregateException>(
                async () => await lease.ReleaseAsync());

            Assert.That(terminal.Flatten().InnerExceptions, Does.Contain(returnFailure));
            Assert.That(cleanup.HasPendingCleanup, Is.False);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(pool.ReturnAttempts, Is.EqualTo(returnAttempts));
            Assert.That(resources.ReleaseAttempts[Mission.PlayerAddress], Is.EqualTo(2));
            Assert.That(resources.ReleaseAttempts[config.LevelAddress], Is.EqualTo(1));
        }

        [Test]
        public async Task PrepareAsync_WhenPlayerFailsAndLevelReleaseFails_PreservesBothFailures()
        {
            GameplayConfig config = LoadConfig();
            InvalidOperationException playerFailure = new InvalidOperationException("player failed");
            RecordingUnityResourceService resources = new RecordingUnityResourceService
            {
                InstantiateFailureKey = Mission.PlayerAddress,
                InstantiateException = playerFailure,
                ReleaseFailureKey = config.LevelAddress
            };
            GameplayRouteContributor contributor = CreateContributor(config, resources);
            Attach(contributor);

            AggregateException failure = await AsyncAssert.ThrowsAsync<AggregateException>(
                async () => await contributor.PrepareAsync(config.Route));
            Assert.That(failure.Flatten().InnerExceptions, Does.Contain(playerFailure));
            Assert.That(failure.Flatten().InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(resources.ReleaseAttempts[config.LevelAddress], Is.EqualTo(1));
        }

        [Test]
        public async Task ReleaseAsync_WhenInstanceReleaseReenters_UsesOneCleanup()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService resources = new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(config, resources);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);
            Task nested = null;
            resources.OnRelease = key =>
            {
                if (key == Mission.PlayerAddress)
                {
                    nested = lease.ReleaseAsync().AsTask();
                }
            };
            await lease.ReleaseAsync();
            Assert.That(nested, Is.Not.Null);
            await nested;
            Assert.That(resources.ReleaseAttempts[Mission.PlayerAddress], Is.EqualTo(1));
            Assert.That(resources.ReleaseAttempts[config.LevelAddress], Is.EqualTo(1));
        }

        [Test]
        public async Task PrepareAsync_WhenCallerCancelsDuringLoad_InstantiatesNothing()
        {
            GameplayConfig config = LoadConfig();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                RecordingUnityResourceService resources = new RecordingUnityResourceService { OnInstantiate = _ => source.Cancel() };
                GameplayRouteContributor contributor = CreateContributor(config, resources);
                Attach(contributor);
                await AsyncAssert.CatchAsync<OperationCanceledException>(async () => await contributor.PrepareAsync(config.Route, source.Token));
                Assert.That(resources.ParentByKey, Is.Empty);
                Assert.That(resources.ActiveInstanceCount, Is.Zero);
            }
        }

        [Test]
        public async Task PrepareAsync_WhenBindingIsDestroyedDuringLoad_RejectsAndReleases()
        {
            GameplayConfig config = LoadConfig();
            RecordingUnityResourceService resources = new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(config, resources);
            Attach(contributor);
            resources.OnInstantiate = _ => UnityEngine.Object.DestroyImmediate(_contentRoot);
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await contributor.PrepareAsync(config.Route));
            Assert.That(resources.ParentByKey.ContainsKey(Mission.PlayerAddress), Is.False);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
        }

        [Test]
        public async Task Route_WhenLevelsAreRetried_EntersAndExitsTheModeOnce()
        {
            GameplayConfig config = LoadConfig();
            var mode = new RouteRecordingMode();
            var definition = ScriptableObject.CreateInstance<LevelModeDefinition>();
            SetField(definition, "mode", mode);
            _assets.Add(definition);
            SetField(config.ModeCatalog, "modes", new[] { definition });
            RecordingUnityResourceService unityResources = new RecordingUnityResourceService();
            GameplayRouteContributor contributor = CreateContributor(config, unityResources);
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);

            Assert.That(mode.Entered, Is.EqualTo(1));
            Assert.That(mode.HudRoot, Is.Not.Null, "The route gives the mode the screen's shared HUD root.");
            Assert.That(mode.Session.ReportLose(), Is.True);
            Assert.That(await contributor.RetryAsync(), Is.True);
            Assert.That(mode.Prepared, Is.EqualTo(2));
            Assert.That(mode.Entered, Is.EqualTo(1), "A retry keeps the route's HUD.");
            Assert.That(mode.Exited, Is.Zero);

            await lease.ReleaseAsync();

            Assert.That(mode.Exited, Is.EqualTo(1));
            Assert.That(mode.ExitedAfterLastRelease, Is.True);
        }

        [Test]
        public void MissionModeAsset_DefinesTheMissionModeAndIsListedInTheMissionCatalogOnly()
        {
            LevelModeDefinition definition = LoadMissionMode();
            GameplayConfig shipped = AssetDatabase.LoadAssetAtPath<GameplayConfig>(GameplayConfigPath);
            GameplayConfig mission = AssetDatabase.LoadAssetAtPath<GameplayConfig>(MissionGameplayConfigPath);

            Assert.That(definition.Mode, Is.TypeOf<MissionMode>());
            Assert.That(definition.ModeId, Is.EqualTo("campaign"));
            Assert.That(LevelModeCatalog.Resolve(mission.ModeCatalog, "campaign"), Is.SameAs(definition));
            Assert.That(mission.LevelAddress, Is.EqualTo("MissionLevel1"));
            Assert.That(shipped.ModeCatalog.Modes, Is.Empty, "the template's package ships no example mode");
        }

        // Counts the route and level hooks the gameplay route calls.
        private sealed class RouteRecordingMode : LevelMode
        {
            private int _released;

            public int Entered { get; private set; }
            public int Exited { get; private set; }
            public int Prepared { get; private set; }
            public bool ExitedAfterLastRelease { get; private set; }
            public Transform HudRoot { get; private set; }
            public LevelSession Session { get; private set; }

            public override Task EnterAsync(LevelModeRoute route, CancellationToken cancellationToken)
            {
                Entered++;
                HudRoot = route.Scene.ModeHudRoot;
                return Task.CompletedTask;
            }

            public override Task ExitAsync(LevelModeRoute route)
            {
                Exited++;
                ExitedAfterLastRelease = _released == Prepared;
                return Task.CompletedTask;
            }

            public override Task PrepareAsync(LevelSession session, CancellationToken cancellationToken)
            {
                Prepared++;
                Session = session;
                return Task.CompletedTask;
            }

            public override Task ReleaseAsync(LevelSession session)
            {
                _released++;
                return Task.CompletedTask;
            }
        }

        // A copy of the shipped config that always opens the mission mode, so these tests keep working when a
        // project makes another mode the default.
        private GameplayConfig LoadConfig()
        {
            GameplayConfig shipped =
                AssetDatabase.LoadAssetAtPath<GameplayConfig>(
                    GameplayConfigPath);
            Assert.That(shipped, Is.Not.Null);
            Assert.DoesNotThrow(shipped.Validate);
            GameplayConfig config = UnityEngine.Object.Instantiate(shipped);
            LevelModeCatalog catalog = ScriptableObject.CreateInstance<LevelModeCatalog>();
            SetField(catalog, "modes", new[] { LoadMissionMode() });
            SetField(config, "modeCatalog", catalog);
            _assets.Add(config);
            _assets.Add(catalog);
            return config;
        }

        private static LevelModeDefinition LoadMissionMode() =>
            AssetDatabase.LoadAssetAtPath<LevelModeDefinition>(MissionModePath);

        private GameplayRouteContributor CreateContributor(
            GameplayConfig config,
            IUnityResourceService unityResources,
            RecordingGameObjectPoolService pool = null,
            params object[] extraServices)
        {
            pool ??= new RecordingGameObjectPoolService();
            _pools.Add(pool);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock gameClock = new RecordingGameClock();
            var input = new RecordingInputService(config);
            // The mission's route content, loaded as the navigator would before the gameplay scene opens.
            var application = new GameplayServices(null, new RecordingContentResources(Mission), input, pool,
                lifecycle, new RecordingScheduler(), gameClock, new RecordingDispatcher(), _progress.Owner,
                new Game.Tests.Mission.MissionPresenterLifecycleTests.RecordingAdvertisingService());
            var content = new MissionContentLoader(config, application, "MissionModeConfig",
                new MissionCommitRetryConfig());
            _contentLeases.Add(content.LoadContentAsync(config.Route).AsTask().GetAwaiter().GetResult());
            return new GameplayRouteContributor(
                config,
                unityResources,
                input,
                lifecycle,
                gameClock,
                services: new GameplayServices(null, new object[] { content }.Concat(extraServices).ToArray()));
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
            SetField(context, "modeHudRoot", CreateRoot("ModeHudRoot", root));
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
            public Transform ContentRoot { get; }

            public RecordingGameplayView(Transform contentRoot)
            {
                ContentRoot = contentRoot;
            }
        }

        private sealed class RecordingUnityResourceService :
            IUnityResourceService
        {
            public Exception InstantiateException { get; set; }
            public string InstantiateFailureKey { get; set; }
            public Action<string> OnInstantiate { get; set; }
            public Action<string> OnRelease { get; set; }
            public string ReleaseFailureKey { get; set; }
            public string PendingReleaseKey { get; set; }
            public int PendingReleaseFailures { get; set; }
            public Dictionary<string, int> ReleaseAttempts { get; } = new Dictionary<string, int>();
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
                OnInstantiate?.Invoke(key);
                cancellationToken.ThrowIfCancellationRequested();
                if (InstantiateException != null && (InstantiateFailureKey == null || InstantiateFailureKey == key))
                {
                    return Task.FromException<IUnityResourceInstanceHandle>(
                        InstantiateException);
                }

                ParentByKey[key] = parent;
                GameObject instance = key == Mission.PlayerAddress
                    ? CreatePlayer()
                    : new GameObject("GameplayLevel");
                instance.transform.SetParent(parent, instantiateInWorldSpace);
                ActiveInstanceCount++;
                return Task.FromResult<IUnityResourceInstanceHandle>(
                    new RecordingInstanceHandle(this, key, instance));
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
                    _owner.ReleaseAttempts.TryGetValue(Key, out int attempts);
                    _owner.ReleaseAttempts[Key] = attempts + 1;
                    _owner.OnRelease?.Invoke(Key);
                    if (IsReleased)
                    {
                        return;
                    }

                    if (Key == _owner.PendingReleaseKey &&
                        _owner.PendingReleaseFailures > 0)
                    {
                        _owner.PendingReleaseFailures--;
                        throw new InvalidOperationException(
                            "instance release could not be scheduled");
                    }

                    IsReleased = true;
                    if (Instance != null)
                    {
                        UnityEngine.Object.DestroyImmediate(Instance);
                        Instance = null;
                    }

                    _owner.ActiveInstanceCount--;
                    _owner.ReleaseCount++;
                    if (Key == _owner.ReleaseFailureKey)
                    {
                        throw new InvalidOperationException("instance release failed after ownership ended");
                    }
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
                    Mission.MoveActionId);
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
                         typeof(TValue) == typeof(InputVector2)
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
            IInputValueAction<InputVector2>
        {
            public string Id { get; }
            public bool IsEnabled => true;
            public InputActionPhase Phase => InputActionPhase.Waiting;
            public InputVector2 Value => InputVector2.Zero;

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

            public event Action<InputVector2> ValueChanged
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
                new RecordingPauseHandle();
        }

        private sealed class RecordingPauseHandle : IGamePauseHandle
        {
            public bool IsActive { get; private set; } = true;

            public void Dispose()
            {
                IsActive = false;
            }
        }

        private sealed class RecordingDispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;

            public bool TryPost(Action action)
            {
                action();
                return true;
            }

            public void Post(Action action) => action();

            public Task InvokeAsync(
                Action action,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(
                Func<TResult> function,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(function());
            }
        }

        private sealed class RecordingScheduler : IScheduler
        {
            public int ScheduledCount => 0;

            public IScheduledTask Schedule(
                TimeSpan delay,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled)
            {
                return new RecordingScheduledTask();
            }

            public IScheduledTask ScheduleRepeating(
                TimeSpan initialDelay,
                TimeSpan interval,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled,
                ScheduledCallbackFailurePolicy failurePolicy =
                    ScheduledCallbackFailurePolicy.CancelTask)
            {
                return new RecordingScheduledTask();
            }
        }

        private sealed class RecordingScheduledTask : IScheduledTask
        {
            public bool IsActive { get; private set; } = true;

            public void Dispose()
            {
                IsActive = false;
            }
        }

        private sealed class RecordingGameObjectPoolService :
            IUnityGameObjectPoolService
        {
            public Exception ReturnException { get; set; }
            public int ReturnAttempts { get; private set; }
            private readonly Queue<GameObject> _inactive =
                new Queue<GameObject>();
            private readonly HashSet<GameObject> _instances =
                new HashSet<GameObject>();

            public int PoolCount => _instances.Count > 0 ? 1 : 0;
            public int InstanceCount => _instances.Count;

            public Task PreloadAsync(
                string key,
                int count,
                int maximumRetained = 32,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                while (_instances.Count < count)
                {
                    GameObject orb = CreateOrb();
                    orb.SetActive(false);
                    _instances.Add(orb);
                    _inactive.Enqueue(orb);
                }

                return Task.CompletedTask;
            }

            public Task<GameObject> RentAsync(
                string key,
                Transform parent = null,
                int maximumRetained = 32,
                CancellationToken cancellationToken = default)
            {
                return Rent(key, parent, true, cancellationToken);
            }

            public Task<GameObject> RentInactiveAsync(
                string key,
                Transform parent = null,
                int maximumRetained = 32,
                CancellationToken cancellationToken = default)
            {
                return Rent(key, parent, false, cancellationToken);
            }

            public bool TryRent(
                string key,
                out GameObject instance,
                Transform parent = null,
                int maximumRetained = 32,
                bool activateOnRent = true)
            {
                if (_inactive.Count == 0)
                {
                    instance = null;
                    return false;
                }

                instance = _inactive.Dequeue();
                instance.transform.SetParent(parent, false);
                instance.SetActive(activateOnRent);
                return true;
            }

            public bool TryReturn(GameObject instance)
            {
                ReturnAttempts++;
                if (instance == null ||
                    !_instances.Contains(instance) ||
                    _inactive.Contains(instance))
                {
                    return false;
                }

                instance.SetActive(false);
                instance.transform.SetParent(null, false);
                _inactive.Enqueue(instance);
                if (ReturnException != null)
                {
                    throw ReturnException;
                }
                return true;
            }

            public Task ReturnAsync(
                GameObject instance,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryReturn(instance))
                {
                    throw new InvalidOperationException();
                }

                return Task.CompletedTask;
            }

            public Task ClearInactiveAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                while (_inactive.Count > 0)
                {
                    GameObject instance = _inactive.Dequeue();
                    _instances.Remove(instance);
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                return Task.CompletedTask;
            }

            public Task ReleaseAllAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (GameObject instance in _instances)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                _instances.Clear();
                _inactive.Clear();
                return Task.CompletedTask;
            }

            private Task<GameObject> Rent(
                string key,
                Transform parent,
                bool activate,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryRent(key, out GameObject instance, parent, 32, activate))
                {
                    throw new InvalidOperationException();
                }

                return Task.FromResult(instance);
            }

            private static GameObject CreateOrb()
            {
                GameObject orb = new GameObject(
                    "EnergyOrb",
                    typeof(RectTransform),
                    typeof(EnergyOrbView));
                SetField(
                    orb.GetComponent<EnergyOrbView>(),
                    "body",
                    orb.transform);
                return orb;
            }
        }

        private static ApplicationRoutingConfig ShellRouting() =>
            AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                "Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset");
    }
}
