using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Gameplay.Editor;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.Resource;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayLevelCatalogTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            _created.ForEach(UnityEngine.Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public void Catalog_WithAnAddressFormat_NamesLevelsByNumberAndAppliesOverrides()
        {
            LevelCatalog catalog = Formatted("Level{0}", 12, 0, (3, "Boss"));

            Assert.That(catalog.Count, Is.EqualTo(12));
            Assert.That(catalog.AddressOf(1), Is.EqualTo("Level1"));
            Assert.That(catalog.AddressOf(3), Is.EqualTo("Boss"));
            Assert.That(catalog.AddressOf(12), Is.EqualTo("Level12"));
            Assert.That(catalog.Has(13), Is.False);
        }

        [Test]
        public void Catalog_WithAnAddressFormat_LoopsWithinTheLevelCount()
        {
            LevelCatalog catalog = Formatted("level-{0}", 3, 2);

            Assert.That(Enumerable.Range(1, 6).Select(catalog.AddressOf),
                Is.EqualTo(new[] { "level-1", "level-2", "level-3", "level-2", "level-3", "level-2" }));
        }

        [Test]
        public void Catalog_WithoutLoop_EndsAfterTheLastLevel()
        {
            LevelCatalog catalog = Catalog(new[] { "a", "b", "c" }, 0, LevelLoopOrder.InOrder);

            Assert.That(Enumerable.Range(1, 3).Select(catalog.AddressOf), Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(catalog.Has(4), Is.False);
        }

        [Test]
        public void Catalog_LoopingInOrder_RepeatsFromTheLoopLevel()
        {
            LevelCatalog catalog = Catalog(new[] { "a", "b", "c", "d" }, 2, LevelLoopOrder.InOrder);

            Assert.That(Enumerable.Range(1, 10).Select(catalog.AddressOf),
                Is.EqualTo(new[] { "a", "b", "c", "d", "b", "c", "d", "b", "c", "d" }));
        }

        [Test]
        public void GeneratedLoopOrder_IsTheSameForASeedOnEveryMachine()
        {
            // Pinned: the same settings must always generate the same rounds.
            int[][] rounds = LevelLoopOrderGenerator.Generate(20, 5, 2, 10);

            Assert.That(rounds, Has.Length.EqualTo(10));
            Assert.That(rounds[0], Is.EqualTo(new[] { 17, 18, 19, 16, 15, 9, 5, 10, 8, 6, 11, 12, 14, 13, 20, 7 }));
            Assert.That(rounds[1], Is.EqualTo(new[] { 18, 11, 5, 7, 19, 8, 17, 10, 9, 13, 12, 6, 15, 20, 16, 14 }));
        }

        [Test]
        public void GeneratedLoopOrder_PlaysEveryLoopLevelOncePerRoundAndNeverRepeatsAcrossRounds()
        {
            int[][] rounds = LevelLoopOrderGenerator.Generate(6, 3, 7, 50);

            for (int round = 0; round < rounds.Length; round++)
            {
                Assert.That(rounds[round], Is.EquivalentTo(new[] { 3, 4, 5, 6 }));
                if (round > 0)
                {
                    Assert.That(rounds[round][0], Is.Not.EqualTo(rounds[round - 1][3]), $"Round {round + 1}");
                }
            }
        }

        [Test]
        public void Catalog_Shuffled_PlaysTheStoredRoundsAndRepeatsThem()
        {
            LevelCatalog catalog = Catalog(new[] { "a", "b", "c", "d", "e", "f" }, 3, LevelLoopOrder.Shuffle);
            LevelLoopOrderGenerator.Apply(catalog);
            int[][] rounds = LevelLoopOrderGenerator.Generate(6, 3, catalog.ShuffleSeed, catalog.LoopRoundCount);
            string[] expected = rounds.SelectMany(round => round).Select(level => ((char)('a' + level - 1)).ToString())
                .ToArray();

            Assert.That(Enumerable.Range(1, 6).Select(catalog.AddressOf), Is.EqualTo(new[] { "a", "b", "c", "d", "e", "f" }));
            Assert.That(Enumerable.Range(7, expected.Length).Select(catalog.AddressOf), Is.EqualTo(expected));
            Assert.That(catalog.AddressOf(7 + expected.Length), Is.EqualTo(expected[0]), "Repeats from round 1.");
            Assert.That(catalog.LoopOrderMatchesSettings, Is.True);
        }

        [Test]
        public void Catalog_ShuffledWithoutALoopOrder_ThrowsAnActionableError()
        {
            LevelCatalog catalog = Catalog(new[] { "a", "b", "c" }, 2, LevelLoopOrder.Shuffle);

            Assert.That(() => catalog.AddressOf(4),
                Throws.InvalidOperationException.With.Message.Contains("Generate Loop Order"));
        }

        [Test]
        public async Task Campaign_SavesProgressPerModeAndContinuesFromTheNextLevel()
        {
            LevelCatalog catalog = Catalog(new[] { "a", "b" }, 1, LevelLoopOrder.InOrder);
            var campaign = new LevelCampaign("daily", catalog, null);

            LevelSelection first = campaign.Continue();
            Assert.That((first.ModeId, first.Number, first.ContentKey), Is.EqualTo(("daily", 1, "a")));
            LevelSelection next = await campaign.CommitWinAsync(Run(first), CancellationToken.None);

            Assert.That((next.Number, next.ContentKey), Is.EqualTo((2, "b")));
            Assert.That(campaign.Continue().Number, Is.EqualTo(2));
            Assert.That(campaign.Preview(3).ContentKey, Is.EqualTo("a"), "Looping keeps numbering upward.");
            Assert.That(LevelCampaign.DefinitionFor("daily"), Is.SameAs(LevelCampaign.DefinitionFor("daily")));
            Assert.That(LevelCampaign.DefinitionFor("daily"), Is.Not.SameAs(LevelCampaign.DefinitionFor("campaign")));
        }

        [Test]
        public async Task Campaign_SetCurrentMovesTheProgressUpAndDown()
        {
            var campaign = new LevelCampaign("jump", Catalog(new[] { "a", "b", "c" }, 0, LevelLoopOrder.InOrder), null);

            await campaign.SetCurrentAsync(3, CancellationToken.None);
            Assert.That(campaign.Continue().Number, Is.EqualTo(3));
            await campaign.SetCurrentAsync(1, CancellationToken.None);
            Assert.That(campaign.Continue().Number, Is.EqualTo(1), "a jump back lowers the progress");

            await campaign.CommitWinAsync(Run(campaign.Continue()), CancellationToken.None);
            Assert.That(campaign.Continue().Number, Is.EqualTo(2));
        }

        [Test]
        public async Task Campaign_AdvancesOnLossOnlyWhenTheCatalogSaysSo()
        {
            var keep = new LevelCampaign("keep", Catalog(new[] { "a", "b" }, 0, LevelLoopOrder.InOrder), null);
            var skip = new LevelCampaign("skip", Catalog(new[] { "a", "b" }, 0, LevelLoopOrder.InOrder, true), null);

            Assert.That(await keep.CommitLossAsync(Run(keep.Continue()), CancellationToken.None), Is.Null);
            Assert.That((await skip.CommitLossAsync(Run(skip.Continue()), CancellationToken.None)).ContentKey, Is.EqualTo("b"));
            Assert.That(skip.Continue().Number, Is.EqualTo(2));
        }

        [Test]
        public void ModeSelector_AcceptsOnlyModesOfTheCatalogAndReportsChanges()
        {
            var daily = Track(ScriptableObject.CreateInstance<LevelModeDefinition>());
            Set(daily, "modeId", "daily");
            var catalog = Track(ScriptableObject.CreateInstance<LevelModeCatalog>());
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("modes").arraySize = 1;
            serialized.FindProperty("modes").GetArrayElementAtIndex(0).objectReferenceValue = daily;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            IGameplayModeSelector selector = new GameplayModeSelector(catalog);
            string changed = null;
            selector.Changed += id => changed = id;

            selector.Select("daily");

            Assert.That(selector.SelectedModeId, Is.EqualTo("daily"));
            Assert.That(changed, Is.EqualTo("daily"));
            Assert.That(LevelModeCatalog.Resolve(catalog, selector.SelectedModeId), Is.SameAs(daily));
            Assert.Throws<ArgumentException>(() => selector.Select("missing"));
            selector.Select(null);
            Assert.That(selector.SelectedModeId, Is.Null);
        }

        [Test]
        public async Task Flow_PlaysAnyLevelSkipsALossWhenAllowedAndPreloadsTheNextLevel()
        {
            var root = Track(new GameObject("Root"));
            var instances = new FakeInstances();
            var loads = new FakeLoads();
            var services = new Services(loads);
            var campaign = new LevelCampaign("skip", Catalog(new[] { "a", "b", "c" }, 0, LevelLoopOrder.InOrder, true), null);
            var flow = new GameplayLevelFlow(new DefaultLevelMode(), campaign, instances, root.transform, null, services);

            await flow.StartAsync(campaign.Continue());
            Assert.That(loads.Loaded, Is.EqualTo(new[] { "a", "b" }), "The playing level is kept, the next preloaded.");

            Assert.That(flow.ReportLose(flow.Run.Id), Is.True);
            Assert.That(flow.CanSkip, Is.True);
            Assert.That(await flow.SkipAsync(), Is.True);
            Assert.That(flow.Run.Selection.ContentKey, Is.EqualTo("b"));
            Assert.That(loads.Loaded.Last(), Is.EqualTo("c"));
            Assert.That(loads.Handles.Take(2).All(handle => handle.IsReleased), Is.True,
                "The kept level and the used preload are replaced.");

            Assert.That(await flow.PlayLevelAsync(1), Is.True);
            Assert.That(flow.Run.Selection.ContentKey, Is.EqualTo("a"));
            Assert.That(await flow.PlayLevelAsync(9), Is.False);
            await flow.ExitAsync();
            flow.ReleasePreload();
            Assert.That(loads.Handles.All(handle => handle.IsReleased), Is.True);
            instances.ReleaseAll();
        }

        [Test]
        public async Task Retry_KeepsThePlayingLevelLoadedAndLoadsNothingAgain()
        {
            var root = Track(new GameObject("Root"));
            var instances = new FakeInstances();
            var loads = new FakeLoads();
            var campaign = new LevelCampaign("retry", Catalog(new[] { "a", "b" }, 0, LevelLoopOrder.InOrder), null);
            var flow = new GameplayLevelFlow(new DefaultLevelMode(), campaign, instances, root.transform, null,
                new Services(loads));

            await flow.StartAsync(campaign.Continue());
            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(await flow.RetryAsync(), Is.True);

            Assert.That(loads.Loaded, Is.EqualTo(new[] { "a", "b" }), "Retries reuse the kept level and the preload.");
            Assert.That(loads.Handles.Any(handle => handle.IsReleased), Is.False);
            await flow.ExitAsync();
            flow.ReleasePreload();
            Assert.That(loads.Handles.All(handle => handle.IsReleased), Is.True);
            instances.ReleaseAll();
        }

        [Test]
        public async Task Campaign_AppendsTheRemoteVariantAndTestOverridesPlayOneLevelWithoutSaving()
        {
            LevelCatalog catalog = Catalog(new[] { "a", "b" }, 0, LevelLoopOrder.InOrder);
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("remoteVariantKey").stringValue = "level_variant";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var campaign = new LevelCampaign("main", catalog, null, key => key == "level_variant" ? "_b" : null);

            Assert.That(campaign.Continue().ContentKey, Is.EqualTo("a_b"));

            ILevelCampaign test = new LevelTestCampaign("main", catalog, "b");
            LevelSelection first = test.Continue();
            Assert.That((first.Number, first.ContentKey), Is.EqualTo((2, "b")));
            Assert.That(await test.CommitWinAsync(Run(first), CancellationToken.None), Is.Null, "The last level ends the test.");
        }

        [Test]
        public void TestOverride_IsSetAndClearedInTheEditorSession()
        {
            LevelTestOverride.Set("Level1");
            try
            {
                Assert.That(LevelTestOverride.TryGet(out string address) && address == "Level1", Is.True);
            }
            finally
            {
                LevelTestOverride.Clear();
            }

            Assert.That(LevelTestOverride.TryGet(out _), Is.False);
        }

        [Test]
        public void ModeSelector_OpensAModeOnlyFromItsUnlockLevel()
        {
            var main = Track(ScriptableObject.CreateInstance<LevelModeDefinition>());
            Set(main, "modeId", "main");
            var daily = Track(ScriptableObject.CreateInstance<LevelModeDefinition>());
            Set(daily, "modeId", "daily");
            var serializedDaily = new SerializedObject(daily);
            serializedDaily.FindProperty("unlockAtLevel").intValue = 3;
            serializedDaily.ApplyModifiedPropertiesWithoutUndo();
            var catalog = Track(ScriptableObject.CreateInstance<LevelModeCatalog>());
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("modes").arraySize = 2;
            serialized.FindProperty("modes").GetArrayElementAtIndex(0).objectReferenceValue = main;
            serialized.FindProperty("modes").GetArrayElementAtIndex(1).objectReferenceValue = daily;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            IGameplayModeSelector selector = new GameplayModeSelector(catalog);

            Assert.That(selector.IsUnlocked("main", null), Is.True);
            Assert.That(selector.IsUnlocked("daily", null), Is.False, "Level 1 of the main mode has not reached 3.");
            Assert.That(selector.IsUnlocked("missing", null), Is.False);
        }

        [Test]
        public async Task Flow_RaisesTheOutcomeAfterTheConfiguredDelay()
        {
            var root = Track(new GameObject("Root"));
            var instances = new FakeInstances();
            var campaign = new LevelCampaign("main", Catalog(new[] { "a", "b" }, 0, LevelLoopOrder.InOrder), null);
            var mode = new ReportingMode();
            var delays = new List<TimeSpan>();
            var gate = new TaskCompletionSource<bool>();
            var flow = new GameplayLevelFlow(mode, campaign, instances, root.transform)
            {
                WinDelay = 0.05f,
                LoseDelay = 0f,
                WaitOutcomeDelay = delay =>
                {
                    delays.Add(delay);
                    return gate.Task;
                },
            };
            var outcomes = new List<LevelOutcome>();
            flow.OutcomeSettled += outcomes.Add;

            await flow.StartAsync(campaign.Continue());
            Assert.That(mode.Session.ReportLose(), Is.True);
            Assert.That(outcomes.Single().Won, Is.False);

            Assert.That(await flow.RetryAsync(), Is.True);
            Assert.That(await mode.Session.ReportWinAsync(), Is.True);
            Assert.That(outcomes, Has.Count.EqualTo(1), "The win waits for its delay.");
            Assert.That(delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(0.05f) }), "Only the win waits.");
            gate.SetResult(true);
            await Task.Yield();
            Assert.That(outcomes, Has.Count.EqualTo(2));
            Assert.That((outcomes[1].Won, outcomes[1].HasNext, outcomes[1].LevelNumber), Is.EqualTo((true, true, 1)));
            await flow.ExitAsync();
            instances.ReleaseAll();
        }

        [Test]
        public async Task Retry_BehindTheTransitionPrefab_ReplacesTheLevelWhileCoveredAndUncoversAfter()
        {
            const string prefabPath = "Assets/Game/LevelBase/Gameplay/Flow/Level/Prefabs/LevelTransitionFade.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<LevelTransitionFade>(prefabPath);
            Assert.That(prefab, Is.Not.Null, "The fade is a prefab.");
            Assert.That(prefab.Cover, Is.SameAs(prefab.GetComponent<CanvasGroup>()));
            Assert.That(prefab.Cover.alpha, Is.Zero, "The prefab starts uncovered.");
            var config = AssetDatabase.LoadAssetAtPath<GameplayConfig>(
                "Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset");
            Assert.That(config.LevelTransition, Is.SameAs(prefab), "The template retries behind the fade.");

            LevelTransitionFade cover = UnityEngine.Object.Instantiate(prefab);
            Track(cover.gameObject);
            var timing = new SerializedObject(cover);
            timing.FindProperty("fadeIn").floatValue = 0f;
            timing.FindProperty("fadeOut").floatValue = 0f;
            timing.ApplyModifiedPropertiesWithoutUndo();
            var root = Track(new GameObject("Root"));
            var instances = new FakeInstances();
            var mode = new CoverWatchingMode(cover);
            var campaign = new LevelCampaign("cover", Catalog(new[] { "a" }, 0, LevelLoopOrder.InOrder), null);
            var flow = new GameplayLevelFlow(mode, campaign, instances, root.transform, null, null);
            await flow.StartAsync(campaign.Continue());

            Assert.That(await GameplayRouteContributor.RetryBehindCoverAsync(flow, cover), Is.True);
            Assert.That(mode.CoverAtPrepare, Is.EqualTo(new[] { 0f, 1f }), "The retry loads while covered.");
            Assert.That(cover.Cover.alpha, Is.Zero);
            Assert.That(cover.Cover.blocksRaycasts, Is.False, "Taps reach the game again.");
            await flow.ExitAsync();
            instances.ReleaseAll();
        }

        private sealed class CoverWatchingMode : LevelMode
        {
            private readonly LevelTransitionFade _cover;

            public CoverWatchingMode(LevelTransitionFade cover) => _cover = cover;

            public List<float> CoverAtPrepare { get; } = new List<float>();

            public override Task PrepareAsync(LevelSession session, CancellationToken cancellationToken)
            {
                CoverAtPrepare.Add(_cover.Cover.alpha);
                return Task.CompletedTask;
            }
        }

        private sealed class ReportingMode : LevelMode
        {
            public LevelSession Session { get; private set; }

            public override Task PrepareAsync(LevelSession session, CancellationToken cancellationToken)
            {
                Session = session;
                return Task.CompletedTask;
            }
        }

        private LevelCatalog Formatted(string format, int count, int loopFrom,
            params (int level, string address)[] overrides)
        {
            var catalog = Track(ScriptableObject.CreateInstance<LevelCatalog>());
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("addressFormat").stringValue = format;
            serialized.FindProperty("levelCount").intValue = count;
            serialized.FindProperty("loopFrom").intValue = loopFrom;
            SerializedProperty list = serialized.FindProperty("overrides");
            list.arraySize = overrides.Length;
            for (int index = 0; index < overrides.Length; index++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("level").intValue = overrides[index].level;
                entry.FindPropertyRelative("address").stringValue = overrides[index].address;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private LevelCatalog Catalog(string[] levels, int loopFrom, LevelLoopOrder order, bool nextWhenLose = false)
        {
            var catalog = Track(ScriptableObject.CreateInstance<LevelCatalog>());
            var serialized = new SerializedObject(catalog);
            SerializedProperty list = serialized.FindProperty("levels");
            list.arraySize = levels.Length;
            for (int index = 0; index < levels.Length; index++)
            {
                list.GetArrayElementAtIndex(index).stringValue = levels[index];
            }

            serialized.FindProperty("loopFrom").intValue = loopFrom;
            serialized.FindProperty("loopOrder").enumValueIndex = (int)order;
            serialized.FindProperty("nextLevelWhenLose").boolValue = nextWhenLose;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private static void Set(UnityEngine.Object target, string field, string value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private T Track<T>(T created) where T : UnityEngine.Object
        {
            _created.Add(created);
            return created;
        }

        private static LevelRun Run(LevelSelection selection)
        {
            var flow = new RunFactory();
            return flow.Make(selection);
        }

        // Builds a LevelRun through a flow, since runs are only created by flows.
        private sealed class RunFactory : LevelFlowBase
        {
            public RunFactory() : base(new NoProgression())
            {
            }

            public LevelRun Make(LevelSelection selection)
            {
                StartAsync(selection).GetAwaiter().GetResult();
                return Run;
            }

            protected override Task PrepareLevelAsync(LevelRun run, CancellationToken token) => Task.CompletedTask;

            protected override void BeginGameplay(LevelRun run)
            {
            }

            protected override Task ReleaseGameplayAsync(LevelRun run) => Task.CompletedTask;
        }

        private sealed class NoProgression : ILevelProgression
        {
            public Task<LevelSelection> CommitWinAsync(LevelRun run, CancellationToken cancellationToken) =>
                Task.FromResult<LevelSelection>(null);
        }

        private sealed class Services : IServiceProvider
        {
            private readonly IResourceService _resources;

            public Services(IResourceService resources) => _resources = resources;

            public object GetService(Type serviceType) => serviceType == typeof(IResourceService) ? _resources : null;
        }

        private sealed class FakeLoads : IResourceService
        {
            public List<string> Loaded { get; } = new List<string>();
            public List<Handle<GameObject>> Handles { get; } = new List<Handle<GameObject>>();

            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(true);

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                Loaded.Add(key);
                var handle = new Handle<TResource>(key);
                if (handle is Handle<GameObject> gameObject)
                {
                    Handles.Add(gameObject);
                }

                return Task.FromResult<IResourceHandle<TResource>>(handle);
            }
        }

        private sealed class Handle<T> : IResourceHandle<T>
        {
            public Handle(string key) => Key = key;

            public string Key { get; }
            public Type ResourceType => typeof(T);
            public bool IsReleased { get; private set; }
            public T Value => default;
            object IResourceHandle.Value => Value;

            public void Release() => IsReleased = true;

            public void Dispose() => Release();
        }

        private sealed class FakeInstances : IUnityResourceService
        {
            private readonly List<GameObject> _made = new List<GameObject>();

            public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(string key, Transform parent = null,
                bool instantiateInWorldSpace = false, CancellationToken cancellationToken = default)
            {
                var instance = new GameObject(key);
                instance.transform.SetParent(parent, false);
                _made.Add(instance);
                return Task.FromResult<IUnityResourceInstanceHandle>(new InstanceHandle(key, instance));
            }

            public void ReleaseAll() => _made.ForEach(UnityEngine.Object.DestroyImmediate);
        }

        private sealed class InstanceHandle : IUnityResourceInstanceHandle
        {
            public InstanceHandle(string key, GameObject instance)
            {
                Key = key;
                Instance = instance;
            }

            public string Key { get; }
            public GameObject Instance { get; private set; }
            public bool IsReleased { get; private set; }

            public void Release()
            {
                if (!IsReleased)
                {
                    IsReleased = true;
                    UnityEngine.Object.DestroyImmediate(Instance);
                }
            }

            public void Dispose() => Release();
        }
    }
}
