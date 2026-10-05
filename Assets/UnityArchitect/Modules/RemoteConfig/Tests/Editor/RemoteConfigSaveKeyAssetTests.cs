using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Tests
{
    public sealed class RemoteConfigSaveKeyAssetTests
    {
        private const string AssetPath =
            "Assets/UnityArchitect/Modules/RemoteConfig/Tests/Editor/SaveKeyWorkflowProbe.asset";
        private const string CacheKeyProperty = "cacheKey";

        private RemoteConfigConfig _config;
        private bool _ownsAsset;
        private string _guid;

        [SetUp]
        public void SetUp()
        {
            _ownsAsset = false;
            Assert.That(File.Exists(AssetPath) || Directory.Exists(AssetPath) ||
                File.Exists(AssetPath + ".meta"), Is.False,
                "The isolated asset path must be absent; existing content will not be overwritten.");
            _config = ScriptableObject.CreateInstance<RemoteConfigConfig>();
            _ownsAsset = true;
            AssetDatabase.CreateAsset(_config, AssetPath);
            _guid = AssetDatabase.AssetPathToGUID(AssetPath);
            Assert.That(_guid, Is.Not.Empty);
            Undo.IncrementCurrentGroup();
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                Undo.ClearUndo(_config);
            }

            if (_ownsAsset)
            {
                if (!string.IsNullOrEmpty(_guid))
                {
                    Assert.That(AssetDatabase.AssetPathToGUID(AssetPath), Is.EqualTo(_guid),
                        "Do not delete an asset whose ownership changed during the test.");
                }

                Assert.That(AssetDatabase.DeleteAsset(AssetPath), Is.True);
                Assert.That(File.Exists(AssetPath), Is.False);
                Assert.That(File.Exists(AssetPath + ".meta"), Is.False);
                _ownsAsset = false;
            }

            if (_config != null && !EditorUtility.IsPersistent(_config))
            {
                Object.DestroyImmediate(_config);
            }

            _config = null;
            _guid = null;
        }

        [Test]
        public void Generate_WhenSavedAndReloaded_PreservesConsumerKeyAndAssetIdentity()
        {
            string key = SaveKeyGenerator.Generate(_config.name);
            ApplyKey(key);
            Assert.That(_config.CacheKey, Is.EqualTo(key));
            SaveAndReload();
            AssertConsumerKey(key);
            _config.name = "Different Display Name";
            EditorUtility.SetDirty(_config);
            SaveAndReload();
            AssertConsumerKey(key);
        }

        [Test]
        public void Rename_WhenSavedAndReloaded_PreservesOnlyCommittedValue()
        {
            ApplyKey("original-key");
            SaveAndReload();
            ApplyKey("renamed-key");
            SaveAndReload();
            AssertConsumerKey("renamed-key");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Rename_WhenUndoneOrRedone_PersistsSelectedHistoryState(bool redo)
        {
            ApplyKey("original-key");
            AssetDatabase.SaveAssetIfDirty(_config);
            Undo.ClearUndo(_config);
            Undo.IncrementCurrentGroup();
            ApplyKey("renamed-key");
            Undo.FlushUndoRecordObjects();
            Assert.That(Undo.GetCurrentGroupName(), Is.EqualTo("Modified Cache Key in " + _config.name));
            Undo.PerformUndo();
            AssertConsumerKey("original-key");
            if (redo)
            {
                Undo.PerformRedo();
                AssertConsumerKey("renamed-key");
            }

            SaveAndReload();
            AssertConsumerKey(redo ? "renamed-key" : "original-key");
        }

        private void ApplyKey(string key)
        {
            Assert.That(EditorUiProperty.ApplyStringToTargets(
                new Object[] { _config }, CacheKeyProperty, key, "Change Test Cache Key"), Is.EqualTo(1));
        }

        private void SaveAndReload()
        {
            AssetDatabase.SaveAssetIfDirty(_config);
            Undo.ClearUndo(_config);
            Resources.UnloadAsset(_config);
            _config = null;
            AssetDatabase.ImportAsset(AssetPath,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            _config = AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(AssetPath);
            Assert.That(_config, Is.Not.Null);
            Assert.That(AssetDatabase.AssetPathToGUID(AssetPath), Is.EqualTo(_guid));
        }

        private void AssertConsumerKey(string expected)
        {
            Assert.That(_config.CacheKey, Is.EqualTo(expected));
            using (SerializedObject serialized = new SerializedObject(_config))
            {
                Assert.That(serialized.FindProperty(CacheKeyProperty).stringValue, Is.EqualTo(expected));
            }

            Assert.DoesNotThrow(() => _config.Validate());
        }
    }
}
