using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    public sealed class SceneAuthoringTests
    {
        private GameScene _menu;
        private GameScene _gameplay;
        private SceneCatalog _catalog;

        [TearDown]
        public void TearDown()
        {
            Destroy(_catalog);
            Destroy(_gameplay);
            Destroy(_menu);
            _catalog = null;
            _gameplay = null;
            _menu = null;
        }

        [Test]
        public void Catalog_WhenConfigured_CreatesValidatedRegistry()
        {
            _menu = CreateGameScene("Menu", "scenes/menu", true);
            _gameplay = CreateGameScene("Gameplay", "scenes/gameplay", false);
            _catalog = ScriptableObject.CreateInstance<SceneCatalog>();
            SerializedObject serializedCatalog = new SerializedObject(_catalog);
            SerializedProperty scenes = serializedCatalog.FindProperty("scenes");
            scenes.arraySize = 2;
            scenes.GetArrayElementAtIndex(0).objectReferenceValue = _menu;
            scenes.GetArrayElementAtIndex(1).objectReferenceValue = _gameplay;
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

            SceneRegistry registry = _catalog.CreateRegistry();

            Assert.That(registry.Count, Is.EqualTo(2));
            Assert.That(registry.Get("Menu").Persistent, Is.True);
            Assert.That(_gameplay.CreateDefinition().Asset, Is.EqualTo("scenes/gameplay"));
        }

        [Test]
        public void Catalog_WhenEntriesDuplicate_FailsWithActionableIdentity()
        {
            _menu = CreateGameScene("Menu", "scenes/menu", false);
            _gameplay = CreateGameScene("Menu", "scenes/gameplay", false);
            _catalog = ScriptableObject.CreateInstance<SceneCatalog>();
            SerializedObject serializedCatalog = new SerializedObject(_catalog);
            SerializedProperty scenes = serializedCatalog.FindProperty("scenes");
            scenes.arraySize = 2;
            scenes.GetArrayElementAtIndex(0).objectReferenceValue = _menu;
            scenes.GetArrayElementAtIndex(1).objectReferenceValue = _gameplay;
            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(
                () => _catalog.Validate(),
                Throws.InvalidOperationException.With.Message.Contains("Menu"));
        }

        [Test]
        public void EditorDiscovery_WhenProjectIsConfigured_FindsBootstrapAndCatalog()
        {
            SceneAsset bootstrap =
                SceneCatalogEditorUtility.FindBootstrapScene(out string path);
            SceneCatalog catalog = SceneCatalogEditorUtility.FindDefaultCatalog();

            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(path, Does.EndWith("Bootstrap.unity"));
            Assert.That(catalog, Is.Not.Null);
            Assert.That(SceneCatalogEditorUtility.IsCatalogScenePath(null), Is.False);
        }

        private static GameScene CreateGameScene(
            string id,
            string address,
            bool persistent)
        {
            GameScene scene = ScriptableObject.CreateInstance<GameScene>();
            SerializedObject serializedScene = new SerializedObject(scene);
            serializedScene.FindProperty("id").stringValue = id;
            serializedScene.FindProperty("address").stringValue = address;
            serializedScene.FindProperty("persistent").boolValue = persistent;
            serializedScene.ApplyModifiedPropertiesWithoutUndo();
            return scene;
        }

        private static void Destroy(UnityEngine.Object value)
        {
            if (value != null)
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
