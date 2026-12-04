using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Resource;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow.Tests
{
    public sealed class LevelDataTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = Create("Level");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object created in _created)
            {
                if (created != null)
                {
                    UnityEngine.Object.DestroyImmediate(created);
                }
            }

            _created.Clear();
        }

        [Test]
        public async Task ExportThenImport_RestoresEachParticipantFromItsOwnData()
        {
            Score score = AddScore(_root, 7);
            Timer timer = AddTimer(Create("Clock", _root), 30f);
            string json = LevelData.Export(_root);
            score.Value = 0;
            timer.Seconds = 0f;

            LevelDataImportResult result = await LevelData.ImportAsync(_root, json);

            Assert.That(result.Succeeded, Is.True, string.Join(";", result.Errors));
            Assert.That(result.Applied, Is.EqualTo(2));
            Assert.That(score.Value, Is.EqualTo(7));
            Assert.That(timer.Seconds, Is.EqualTo(30f));
        }

        [Test]
        public void Export_WhenTwoParticipantsShareAKey_NamesTheKey()
        {
            AddScore(_root, 1);
            AddScore(Create("Other", _root), 2);

            var exception = Assert.Throws<InvalidOperationException>(() => LevelData.Export(_root));

            Assert.That(exception.Message, Does.Contain(nameof(Score)));
        }

        [Test]
        public void Export_WithALevelObjectIdOnEach_GivesDistinctKeys()
        {
            AddScore(AddId(Create("A", _root), "a"), 1);
            AddScore(AddId(Create("B", _root), "b"), 2);

            string json = LevelData.Export(_root);

            Assert.That(json, Does.Contain("a:Score").And.Contain("b:Score"));
        }

        [Test]
        public async Task Import_ReportsUnknownKeysAndKeepsValuesTheFileLeavesOut()
        {
            Score score = AddScore(_root, 5);
            string json = LevelData.Export(_root);
            Timer timer = AddTimer(Create("Clock", _root), 12f);
            json = json.Replace(nameof(Score), "Gone");
            score.Value = 1;

            LevelDataImportResult result = await LevelData.ImportAsync(_root, json);

            Assert.That(result.UnknownKeys, Is.EqualTo(new[] { "Gone" }));
            Assert.That(result.NotInFile, Is.EquivalentTo(new[] { nameof(Score), nameof(Timer) }));
            Assert.That(score.Value, Is.EqualTo(1));
            Assert.That(timer.Seconds, Is.EqualTo(12f));
        }

        [Test]
        public async Task Import_WhenOneParticipantFails_ReportsItAndAppliesTheOthers()
        {
            Score score = AddScore(_root, 5);
            Timer timer = AddTimer(Create("Clock", _root), 9f);
            string json = LevelData.Export(_root);
            timer.Fail = true;
            score.Value = 0;

            LevelDataImportResult result = await LevelData.ImportAsync(_root, json);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Errors, Has.Count.EqualTo(1));
            Assert.That(result.Errors[0], Does.StartWith(nameof(Timer)));
            Assert.That(score.Value, Is.EqualTo(5));
        }

        [Test]
        public void Import_WhenTheTextIsNotLevelData_Throws()
        {
            Assert.ThrowsAsync<FormatException>(() => LevelData.ImportAsync(_root, "not json"));
        }

        [Test]
        public void Export_DoesNotVisitParticipantsInsideAContainer_SoTheirKeysCannotClash()
        {
            LevelSpawnContainer container = CreateContainer(new FakeResources(), out _);
            AddScore(Create("Child", container.gameObject), 3);
            AddScore(_root, 1);


            string json = LevelData.Export(_root);

            Assert.That(JsonUtility.FromJson<LevelDataDocument>(json).entries, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Container_ExportThenImport_RecreatesChildrenWithTheirTransformAndData()
        {
            var resources = new FakeResources();
            LevelSpawnContainer container = CreateContainer(resources, out _);
            GameObject red = await container.SpawnAsync("red", CancellationToken.None);
            red.transform.localPosition = new Vector3(1f, 2f, 0f);
            red.GetComponent<Score>().Value = 4;
            await container.SpawnAsync("blue", CancellationToken.None);
            string json = LevelData.Export(_root);
            container.Clear();
            Assert.That(container.transform.childCount, Is.EqualTo(0));

            LevelDataImportResult result = await LevelData.ImportAsync(_root, json);

            Assert.That(result.Succeeded, Is.True, string.Join(";", result.Errors));
            Assert.That(container.transform.childCount, Is.EqualTo(2));
            Transform first = container.transform.GetChild(0);
            Assert.That(first.localPosition, Is.EqualTo(new Vector3(1f, 2f, 0f)));
            Assert.That(first.GetComponent<Score>().Value, Is.EqualTo(4));
        }

        [Test]
        public async Task Container_WithAnUnknownPrefabId_ReportsItAndKeepsTheOtherChildren()
        {
            LevelSpawnContainer container = CreateContainer(new FakeResources(), out _);
            await container.SpawnAsync("red", CancellationToken.None);
            await container.SpawnAsync("blue", CancellationToken.None);
            string json = LevelData.Export(_root).Replace("red", "missing");
            container.Clear();

            LevelDataImportResult result = await LevelData.ImportAsync(_root, json);

            Assert.That(result.Errors, Has.Count.EqualTo(1));
            Assert.That(result.Errors[0], Does.Contain("missing"));
            Assert.That(container.transform.childCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Container_Clear_ReleasesEveryChild()
        {
            var resources = new FakeResources();
            LevelSpawnContainer container = CreateContainer(resources, out _);
            await container.SpawnAsync("red", CancellationToken.None);
            await container.SpawnAsync("blue", CancellationToken.None);

            container.Clear();

            Assert.That(resources.Handles.TrueForAll(handle => handle.IsReleased), Is.True);
        }

        [Test]
        public void Container_BeforeInitialize_FailsWithAClearMessage()
        {
            LevelSpawnContainer container = _root.AddComponent<LevelSpawnContainer>();

            var exception = Assert.ThrowsAsync<InvalidOperationException>(
                () => container.SpawnAsync("red", CancellationToken.None));

            Assert.That(exception.Message, Does.Contain("not initialized"));
        }

        [Test]
        public void Catalog_UsesTheAssetGuidAsTheLoaderKey()
        {
            LevelPrefabCatalog catalog = CreateCatalog(("red", "0123456789abcdef0123456789abcdef"));

            Assert.That(catalog.TryGetKey("red", out string key), Is.True);
            Assert.That(key, Is.EqualTo("0123456789abcdef0123456789abcdef"));
            Assert.That(catalog.TryGetKey("blue", out _), Is.False);
        }

        [Test]
        public void Catalog_WithARepeatedId_Throws()
        {
            LevelPrefabCatalog catalog = CreateCatalog(("red", "a"), ("red", "b"));

            Assert.Throws<InvalidOperationException>(() => catalog.TryGetKey("red", out _));
        }

        private LevelSpawnContainer CreateContainer(FakeResources resources, out LevelPrefabCatalog catalog)
        {
            catalog = CreateCatalog(("red", "guid-red"), ("blue", "guid-blue"));
            LevelSpawnContainer container = Create("Spawned", _root).AddComponent<LevelSpawnContainer>();
            container.Initialize(new LevelObjectSpawner(resources, catalog));
            return container;
        }

        private LevelPrefabCatalog CreateCatalog(params (string Id, string Guid)[] entries)
        {
            var catalog = ScriptableObject.CreateInstance<LevelPrefabCatalog>();
            _created.Add(catalog);
            var serialized = new SerializedObject(catalog);
            SerializedProperty list = serialized.FindProperty("entries");
            list.arraySize = entries.Length;
            for (int index = 0; index < entries.Length; index++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("prefabId").stringValue = entries[index].Id;
                entry.FindPropertyRelative("prefab.m_AssetGUID").stringValue = entries[index].Guid;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private GameObject Create(string name, GameObject parent = null)
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            if (parent != null)
            {
                gameObject.transform.SetParent(parent.transform, false);
            }

            return gameObject;
        }

        private static GameObject AddId(GameObject gameObject, string id)
        {
            LevelObjectId component = gameObject.AddComponent<LevelObjectId>();
            var serialized = new SerializedObject(component);
            serialized.FindProperty("id").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return gameObject;
        }

        private static Score AddScore(GameObject gameObject, int value)
        {
            Score score = gameObject.AddComponent<Score>();
            score.Value = value;
            return score;
        }

        private static Timer AddTimer(GameObject gameObject, float seconds)
        {
            Timer timer = gameObject.AddComponent<Timer>();
            timer.Seconds = seconds;
            return timer;
        }

        private sealed class Score : LevelDataBehaviour<Score.Data>
        {
            public int Value { get; set; }

            protected override Data CaptureData() => new Data { value = Value };

            protected override void RestoreData(Data data) => Value = data.value;

            [Serializable]
            public sealed class Data
            {
                public int value;
            }
        }

        private sealed class Timer : LevelDataBehaviour<Timer.Data>
        {
            public float Seconds { get; set; }
            public bool Fail { get; set; }

            protected override Data CaptureData() => new Data { seconds = Seconds };

            protected override void RestoreData(Data data)
            {
                if (Fail)
                {
                    throw new InvalidOperationException("Timer refused the data.");
                }

                Seconds = data.seconds;
            }

            [Serializable]
            public sealed class Data
            {
                public float seconds;
            }
        }

        private sealed class FakeResources : IUnityResourceService
        {
            public List<Handle> Handles { get; } = new List<Handle>();

            public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(string key, Transform parent = null,
                bool instantiateInWorldSpace = false, CancellationToken cancellationToken = default)
            {
                var instance = new GameObject(key);
                instance.AddComponent<Score>();
                instance.transform.SetParent(parent, instantiateInWorldSpace);
                var handle = new Handle(instance);
                Handles.Add(handle);
                return Task.FromResult<IUnityResourceInstanceHandle>(handle);
            }
        }

        private sealed class Handle : IUnityResourceInstanceHandle
        {
            public Handle(GameObject instance)
            {
                Instance = instance;
                Key = instance.name;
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
