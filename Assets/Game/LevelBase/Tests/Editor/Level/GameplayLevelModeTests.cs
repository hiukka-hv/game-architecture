using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayLevelModeTests
    {
        private static readonly LevelSelection First = new LevelSelection("campaign", 1, "Level1");
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();
        private GameObject _root;
        private FakeResources _resources;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("LevelRoot");
            _created.Add(_root);
            _resources = new FakeResources();
        }

        [TearDown]
        public void TearDown()
        {
            _resources.ReleaseAll();
            foreach (UnityEngine.Object created in _created)
            {
                if (created != null)
                {
                    UnityEngine.Object.DestroyImmediate(created);
                }
            }
        }

        [Test]
        public async Task Start_LoadsTheLevelUnderTheRootThenPreparesAndBeginsTheMode()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);

            Assert.That(await flow.StartAsync(First), Is.True);

            Assert.That(mode.Calls, Is.EqualTo(new[] { "prepare", "begin" }));
            Assert.That(mode.Session.Level.transform.parent, Is.SameAs(_root.transform));
            Assert.That(mode.Session.ModeId, Is.EqualTo("campaign"));
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            await flow.ExitAsync();
            Assert.That(mode.Calls[mode.Calls.Count - 1], Is.EqualTo("release"));
        }

        [Test]
        public async Task WorldSpaceLevel_WithoutARoot_IsPlacedAtTheSceneRoot()
        {
            var mode = new RecordingMode();
            var flow = new GameplayLevelFlow(mode, new Progression(), _resources, null);

            Assert.That(await flow.StartAsync(First), Is.True);

            Assert.That(mode.Session.Level.transform.parent, Is.Null);
            await flow.ExitAsync();
        }

        [Test]
        public async Task WorldSpaceLevel_IsMovedIntoTheGameplayScene()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene gameplay = EditorSceneManager.NewPreviewScene();
            try
            {
                var contextObject = new GameObject("Context");
                SceneManager.MoveGameObjectToScene(contextObject, gameplay);
                GameplaySceneContext context = contextObject.AddComponent<GameplaySceneContext>();
                var mode = new RecordingMode();
                var flow = new GameplayLevelFlow(mode, new Progression(), _resources, null, context);

                Assert.That(await flow.StartAsync(First), Is.True);

                Assert.That(mode.Session.Level.scene, Is.EqualTo(gameplay));
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active));
                await flow.ExitAsync();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(gameplay);
            }
        }

        [Test]
        public async Task ModeReportsWin_SavesProgressAndOffersTheNextLevel()
        {
            var mode = new RecordingMode();
            var progression = new Progression();
            GameplayLevelFlow flow = CreateFlow(mode, progression);
            await flow.StartAsync(First);

            Assert.That(await mode.Session.ReportWinAsync(), Is.True);

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Won));
            Assert.That(progression.Commits, Is.EqualTo(1));
            Assert.That(flow.HasNext, Is.True);
            await flow.ExitAsync();
        }

        [Test]
        public async Task ModeReportsLose_WithoutRevival_EndsLostAndRetryPreparesAFreshAttempt()
        {
            var mode = new RecordingMode();
            GameplayLevelFlow flow = CreateFlow(mode);
            await flow.StartAsync(First);
            LevelSession first = mode.Session;

            Assert.That(first.ReportLose(), Is.True);
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Lost));
            Assert.That(await flow.RetryAsync(), Is.True);

            Assert.That(mode.Session, Is.Not.SameAs(first));
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
            Assert.That(mode.Calls, Is.EqualTo(new[] { "prepare", "begin", "release", "prepare", "begin" }));
            await flow.ExitAsync();
        }

        [Test]
        public async Task ModeThatRevives_KeepsTheSameSessionAndResumes()
        {
            var mode = new RecordingMode { Revives = true };
            GameplayLevelFlow flow = CreateFlow(mode);
            await flow.StartAsync(First);
            LevelSession session = mode.Session;

            session.ReportLose();
            Assert.That(flow.State, Is.EqualTo(LevelFlowState.AwaitingRevive));
            Assert.That(await flow.ReviveAsync(), Is.True);

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(mode.Session, Is.SameAs(session));
            await flow.ExitAsync();
        }

        [Test]
        public async Task DefaultMode_LetsALevelComponentReportTheOutcome()
        {
            _resources.AddComponent = level => level.AddComponent<GoalReceiver>();
            GameplayLevelFlow flow = CreateFlow(new DefaultLevelMode());
            await flow.StartAsync(First);
            var goal = _resources.Handles[0].Instance.GetComponent<GoalReceiver>();

            Assert.That(await goal.Session.ReportWinAsync(), Is.True);

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.Won));
            await flow.ExitAsync();
            Assert.That(goal.Session, Is.Null);
        }

        [Test]
        public void Prepare_WhenTheModeFails_ReleasesTheLevelAndRetryRecovers()
        {
            var mode = new RecordingMode { FailPrepare = true };
            GameplayLevelFlow flow = CreateFlow(mode);

            Assert.ThrowsAsync<InvalidOperationException>(() => flow.StartAsync(First));

            Assert.That(flow.State, Is.EqualTo(LevelFlowState.LoadFailed));
            Assert.That(_resources.Handles[0].IsReleased, Is.True);
        }

        [Test]
        public void Catalog_ResolvesById_DefaultsAndFallsBackWhenEmpty()
        {
            LevelModeDefinition daily = CreateDefinition("daily");
            LevelModeDefinition campaign = CreateDefinition("campaign");
            LevelModeCatalog catalog = CreateCatalog(campaign, daily);

            Assert.That(LevelModeCatalog.Resolve(catalog, "daily"), Is.SameAs(daily));
            Assert.That(LevelModeCatalog.Resolve(catalog), Is.SameAs(campaign));
            Assert.Throws<ArgumentException>(() => LevelModeCatalog.Resolve(catalog, "missing"));

            LevelModeDefinition fallback = Track(LevelModeCatalog.Resolve(CreateCatalog()));
            Assert.That(fallback.ModeId, Is.EqualTo(LevelModeCatalog.FallbackModeId));
            Assert.That(fallback.Mode, Is.TypeOf<DefaultLevelMode>());
            Assert.That(Track(LevelModeCatalog.Resolve(null)).Mode, Is.TypeOf<DefaultLevelMode>());
        }

        [Test]
        public void Definition_EmptyPopupRoutesUseTheGameplayDefaults()
        {
            LevelModeDefinition definition = CreateDefinition("campaign");
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("winPopupRoute").stringValue = "custom.win";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(definition.WinPopupRoute("gameplay.win"), Is.EqualTo("custom.win"));
            Assert.That(definition.LosePopupRoute("gameplay.lose"), Is.EqualTo("gameplay.lose"));
        }

        private GameplayLevelFlow CreateFlow(LevelMode mode, Progression progression = null)
        {
            return new GameplayLevelFlow(mode, progression ?? new Progression(), _resources, _root.transform);
        }

        private LevelModeDefinition CreateDefinition(string id)
        {
            var definition = Track(ScriptableObject.CreateInstance<LevelModeDefinition>());
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("modeId").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        private LevelModeCatalog CreateCatalog(params LevelModeDefinition[] modes)
        {
            var catalog = Track(ScriptableObject.CreateInstance<LevelModeCatalog>());
            var serialized = new SerializedObject(catalog);
            SerializedProperty list = serialized.FindProperty("modes");
            list.arraySize = modes.Length;
            for (int index = 0; index < modes.Length; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = modes[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private T Track<T>(T created) where T : UnityEngine.Object
        {
            _created.Add(created);
            return created;
        }

        private sealed class RecordingMode : LevelMode
        {
            public List<string> Calls { get; } = new List<string>();
            public LevelSession Session { get; private set; }
            public bool FailPrepare { get; set; }
            public bool Revives { get; set; }
            public bool Opening { get; set; }

            public override bool IsOpening(LevelSession session) => Opening;

            public override Task PrepareAsync(LevelSession session, CancellationToken cancellationToken)
            {
                Calls.Add("prepare");
                Session = session;
                return FailPrepare
                    ? Task.FromException(new InvalidOperationException("Prepare failed."))
                    : Task.CompletedTask;
            }

            public override void Begin(LevelSession session) => Calls.Add("begin");

            public override bool CanRevive(LevelSession session) => Revives;

            public override Task<bool> TryReviveAsync(LevelSession session, CancellationToken cancellationToken)
            {
                return Task.FromResult(Revives);
            }

            public override Task ReleaseAsync(LevelSession session)
            {
                Calls.Add("release");
                return Task.CompletedTask;
            }
        }

        private sealed class GoalReceiver : MonoBehaviour, ILevelSessionReceiver
        {
            public LevelSession Session { get; private set; }

            public void Bind(LevelSession session) => Session = session;

            public void Unbind(LevelSession session) => Session = null;
        }

        private sealed class Progression : ILevelProgression
        {
            public int Commits { get; private set; }
            public int Failures { get; set; }

            public Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken)
            {
                Commits++;
                if (Failures-- > 0)
                {
                    throw new InvalidOperationException("Progress is busy.");
                }

                return Task.FromResult(new LevelSelection(run.Selection.ModeId, run.Selection.Number + 1, "next"));
            }
        }

        private sealed class FakeResources : IUnityResourceService
        {
            public List<Handle> Handles { get; } = new List<Handle>();
            public Action<GameObject> AddComponent { get; set; }

            public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(string key, Transform parent = null,
                bool instantiateInWorldSpace = false, CancellationToken cancellationToken = default)
            {
                var instance = new GameObject(key);
                instance.transform.SetParent(parent, instantiateInWorldSpace);
                AddComponent?.Invoke(instance);
                var handle = new Handle(key, instance);
                Handles.Add(handle);
                return Task.FromResult<IUnityResourceInstanceHandle>(handle);
            }

            public void ReleaseAll() => Handles.ForEach(handle => handle.Release());
        }

        private sealed class Handle : IUnityResourceInstanceHandle
        {
            public Handle(string key, GameObject instance)
            {
                Key = key;
                Instance = instance;
            }

            public string Key { get; }
            public GameObject Instance { get; private set; }
            public bool IsReleased { get; private set; }

            public void Release()
            {
                if (IsReleased)
                {
                    return;
                }

                IsReleased = true;
                UnityEngine.Object.DestroyImmediate(Instance);
                Instance = null;
            }

            public void Dispose() => Release();
        }
    }
}
