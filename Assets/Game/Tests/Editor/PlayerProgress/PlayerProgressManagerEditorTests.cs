using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Editor;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Authentication;

namespace Game.Tests
{
    public sealed class PlayerProgressManagerEditorTests
    {
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = "Assets/PlayerProgressEditorTests" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(_folder));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object item in _objects)
            {
                if (item != null)
                {
                    UnityEngine.Object.DestroyImmediate(item);
                }
            }
            _objects.Clear();
            AssetDatabase.DeleteAsset(_folder);
        }

        [Test]
        public void CreateAsset_WhenPathExists_PreservesOriginalAssetAndGuid()
        {
            string path = _folder + "/PlayerCloudConfig.asset";
            ScriptableObject original = PlayerProgressEditorUtility.CreateAsset(typeof(PlayerCloudConfig), path);
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.Throws<IOException>(() => PlayerProgressEditorUtility.CreateAsset(typeof(PlayerCloudConfig), path));
            Assert.That(AssetDatabase.LoadAssetAtPath<PlayerCloudConfig>(path), Is.SameAs(original));
            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
        }

        [Test]
        public void CreateAsset_WhenBackendChosen_CreatesPersistentTypedAsset()
        {
            string path = _folder + "/CloudConfig.asset";
            ScriptableObject created = PlayerProgressEditorUtility.CreateAsset(
                typeof(UnityPlayerProgressCloudConfig), path);
            Assert.That(AssetDatabase.LoadAssetAtPath<UnityPlayerProgressCloudConfig>(path), Is.SameAs(created));
        }

        [TestCase("../Outside.asset")]
        [TestCase("Assets/../Outside.asset")]
        [TestCase("Assets/MissingFolder/Config.asset")]
        [TestCase("Assets/Invalid.txt")]
        public void CreateAsset_WhenPathInvalid_RejectsBeforeCreating(string path)
        {
            Assert.Throws<ArgumentException>(() => PlayerProgressEditorUtility.CreateAsset(
                typeof(PlayerCloudConfig), path));
        }

        [Test]
        public void CreateAsset_WhenTypeIsUnrelatedOrAbstract_RejectsBeforeCreating()
        {
            string path = _folder + "/Config.asset";
            Assert.Throws<ArgumentException>(() => PlayerProgressEditorUtility.CreateAsset(
                typeof(UnityPlayerAuthenticationConfig), path));
            Assert.Throws<ArgumentException>(() => PlayerProgressEditorUtility.CreateAsset(
                typeof(PlayerProgressCloudConfig), path));
            Assert.That(File.Exists(path), Is.False);
        }

        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, false)]
        public void CanAuthor_WhenEditorBusy_LocksChanges(bool play, bool compile, bool import, bool expected)
        {
            Assert.That(PlayerProgressEditorUtility.CanAuthor(play, compile, import), Is.EqualTo(expected));
        }

        [Test]
        public void Selection_WhenWindowCreated_DoesNotGuessApplicationConfig()
        {
            PlayerProgressManagerWindow window = Asset<PlayerProgressManagerWindow>();
            Assert.That(window.SelectedConfig, Is.Null);
            Assert.That(window.SelectedCloud, Is.Null);
        }

        [Test]
        public void Selection_WhenCloudAssigned_UndoRestoresApplicationReference()
        {
            PlayerCloudConfig config = Asset<PlayerCloudConfig>();
            UnityPlayerProgressCloudConfig cloud = Asset<UnityPlayerProgressCloudConfig>();
            PlayerProgressManagerWindow window = Asset<PlayerProgressManagerWindow>();
            window.SelectConfig(config);
            Undo.IncrementCurrentGroup();
            window.AssignCloud(cloud);
            Undo.FlushUndoRecordObjects();
            Assert.That(config.SelectedCloud, Is.SameAs(cloud));
            Undo.PerformUndo();
            Assert.That(config.SelectedCloud, Is.Null);
        }

        [Test]
        public void Validation_WhenCloudMissing_ReportsLocalOnly()
        {
            using (PlayerProgressEditorUtility cache = new PlayerProgressEditorUtility())
            {
                Assert.That(cache.ValidationError, Is.Null);
                Assert.That(cache.Summary, Does.Contain("Local only"));
                Assert.That(cache.CloudTypes, Does.Contain(typeof(UnityPlayerProgressCloudConfig)));
            }
        }

        [Test]
        public void Validation_WhenRequiredReferenceMissing_ReportsActionableError()
        {
            using (PlayerProgressEditorUtility cache = new PlayerProgressEditorUtility())
            {
                cache.SelectCloud(Asset<UnityPlayerProgressCloudConfig>());
                Assert.That(cache.ValidationError, Is.Not.Null.And.Not.Empty);
                Assert.That(cache.Summary, Does.Contain("needs attention"));
            }
        }

        [UnityTest]
        public IEnumerator Cache_WhenExplicitRefreshRequested_FindsNewAssetAndReusesSnapshot()
        {
            using (PlayerProgressEditorUtility cache = new PlayerProgressEditorUtility())
            {
                PlayerCloudConfig[] original = cache.Configs;
                int changes = 0;
                cache.Changed += () => changes++;
                PlayerCloudConfig created = (PlayerCloudConfig)PlayerProgressEditorUtility.CreateAsset(
                    typeof(PlayerCloudConfig), _folder + "/Config.asset");
                Assert.That(AssetDatabase.FindAssets("t:PlayerCloudConfig", new[] { _folder }), Is.Not.Empty,
                    "The temporary authoring asset must be indexed before deferred cache refresh is observed.");
                cache.Invalidate();
                cache.Invalidate();
                Assert.That(cache.Configs, Is.SameAs(original));
                // The Test Runner host does not deliver Editor delayCall during this coroutine.
                // Exercise the owned refresh explicitly without invoking global Editor callbacks.
                cache.Refresh();
                Assert.That(cache.Configs, Does.Contain(created));
                Assert.That(changes, Is.EqualTo(1));
                yield return null;
                yield return null;
                Assert.That(changes, Is.GreaterThanOrEqualTo(1));
                PlayerCloudConfig[] refreshed = cache.Configs;
                Assert.That(cache.Configs, Is.SameAs(refreshed));
            }
        }

        [UnityTest]
        public IEnumerator Cache_WhenDisposedWithPendingRefresh_DropsCallback()
        {
            PlayerProgressEditorUtility cache = new PlayerProgressEditorUtility();
            int changes = 0;
            cache.Changed += () => changes++;
            cache.Invalidate();
            cache.Dispose();
            cache.Dispose();
            yield return null;
            Assert.That(changes, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Validation_WhenReferencedConfigEdited_RefreshesAfterUndoModification()
        {
            UnityPlayerProgressCloudConfig cloud = Asset<UnityPlayerProgressCloudConfig>();
            using (SerializedObject serialized = new SerializedObject(cloud))
            {
                serialized.FindProperty("authentication").objectReferenceValue =
                    Asset<UnityPlayerAuthenticationConfig>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            using (PlayerProgressEditorUtility cache = new PlayerProgressEditorUtility())
            {
                cache.SelectCloud(cloud);
                Assert.That(cache.ValidationError, Is.Null);
                using (SerializedObject serialized = new SerializedObject(cloud))
                {
                    SerializedProperty autoSave = serialized.FindProperty("autoSave");
                    autoSave.FindPropertyRelative("isEnabled").boolValue = true;
                    autoSave.FindPropertyRelative("intervalSeconds").floatValue = 0f;
                    serialized.ApplyModifiedProperties();
                }
                Undo.FlushUndoRecordObjects();
                yield return null;
                yield return null;
                Assert.That(cache.ValidationError, Is.Not.Null.And.Not.Empty);
            }
        }

        [UnityTest]
        public IEnumerator Configuration_WhenWindowShown_CloudSelectionRendersWithoutLookup()
        {
            PlayerProgressManagerWindow window = Asset<PlayerProgressManagerWindow>();
            window.Show();
            window.Repaint();
            yield return null;
            yield return null;
            PlayerCloudConfig selected = Asset<PlayerCloudConfig>();
            window.SelectConfig(selected);
            Assert.That(window.SelectedConfig, Is.SameAs(selected));
            using (SerializedObject serialized = new SerializedObject(window))
            {
                Assert.That(serialized.FindProperty("playerId"), Is.Null);
            }
            window.Close();
        }

        [Test]
        public void ProjectConfiguration_WhenLoaded_ReferencesValidUnityLookupAsset()
        {
            UnityPlayerProgressCloudConfig cloud = AssetDatabase.LoadAssetAtPath<UnityPlayerProgressCloudConfig>(
                "Assets/Game/Configs/Services/Identity/UnityCloudConfig.asset");
            UnityCloudCodeProgressLookupConfig lookup =
                AssetDatabase.LoadAssetAtPath<UnityCloudCodeProgressLookupConfig>(
                    "Assets/Game/Configs/Services/Identity/UnityCloudCodeLookupConfig.asset");
            Assert.That(cloud, Is.Not.Null);
            Assert.That(lookup, Is.Not.Null);
            Assert.That(cloud.LookupProvider, Is.SameAs(lookup));
            Assert.That(File.Exists("Tools/UnityArchitect.PlayerProgressQa/Module/" + lookup.ModuleName + ".csproj"), Is.True);
            Assert.DoesNotThrow(() => lookup.Validate(cloud));
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _objects.Add(value);
            return value;
        }
    }
}
