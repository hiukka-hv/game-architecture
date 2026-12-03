using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityScene = UnityEngine.SceneManagement.Scene;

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
        public void NativeMenuLabels_RemainUniqueAfterSuffixAndReservedNameCollisions()
        {
            var paths = new System.Collections.Generic.List<string>();
            foreach (string name in new[] { "Foo (3)", "Foo", "Foo", "Foo", "Play or Stop", "Open Scene Catalog", "a/b", "a\\b" })
            {
                string path = SceneQuickAccessToolbar.GetUniqueMenuPath(name, paths);
                Assert.That(paths, Does.Not.Contain(path));
                Assert.That(path, Is.Not.EqualTo("Scenes/Play or Stop"));
                Assert.That(path, Is.Not.EqualTo("Scenes/Open Scene Catalog"));
                paths.Add(path);
            }
        }

        [Test]
        public void TryBindMenuApi_WhenInternalMenuMethodsExist_BindsThem()
        {
            Assert.That(
                SceneQuickAccessToolbar.TryBindMenuApi(typeof(UnityEditor.Menu), out MethodInfo add, out MethodInfo remove),
                Is.True,
                "Unity no longer exposes Menu.AddMenuItem/RemoveMenuItem; the dynamic Scenes menu needs a new binding.");
            Assert.That(add, Is.Not.Null);
            Assert.That(remove, Is.Not.Null);
        }

        [Test]
        public void TryBindMenuApi_WhenInternalMenuMethodsAreMissing_ReportsUnavailable()
        {
            Assert.That(
                SceneQuickAccessToolbar.TryBindMenuApi(typeof(string), out MethodInfo add, out MethodInfo remove),
                Is.False);
            Assert.That(add, Is.Null);
            Assert.That(remove, Is.Null);
        }

        [Test]
        public void ActiveSelection_PreservesGuidAcrossRenameAndDoesNotFallbackAfterDeleteOrClear()
        {
            Type utility = typeof(SceneCatalogWindow).Assembly.GetType(
                "UnityArchitect.Platforms.Unity.Scene.Editor.SceneCatalogEditorUtility", true);
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            string key = (string)utility.GetProperty("ActiveSelectionKey", flags).GetValue(null);
            bool hadKey = EditorPrefs.HasKey(key);
            string previous = EditorPrefs.GetString(key, string.Empty);
            var set = utility.GetMethod("SetActiveConfig", flags);
            var resolve = utility.GetMethod("FindDefaultCatalog", BindingFlags.Static | BindingFlags.Public);
            string firstPath = AssetDatabase.GenerateUniqueAssetPath("Assets/SceneSelectionFirst.asset");
            string secondPath = AssetDatabase.GenerateUniqueAssetPath("Assets/SceneSelectionSecond.asset");
            string movedPath = AssetDatabase.GenerateUniqueAssetPath("Assets/SceneSelectionMoved.asset");
            SceneCatalog first = ScriptableObject.CreateInstance<SceneCatalog>();
            SceneCatalog second = ScriptableObject.CreateInstance<SceneCatalog>();
            try
            {
                AssetDatabase.CreateAsset(first, firstPath);
                AssetDatabase.CreateAsset(second, secondPath);
                EditorPrefs.DeleteKey(key);
                SceneCatalogEditorUtility.InvalidateCaches();
                Assert.That(resolve.Invoke(null, null), Is.Null);
                set.Invoke(null, new object[] { first });
                Assert.That(resolve.Invoke(null, null), Is.SameAs(first));
                Assert.That(AssetDatabase.MoveAsset(firstPath, movedPath), Is.Empty);
                Assert.That(resolve.Invoke(null, null), Is.SameAs(first));
                AssetDatabase.DeleteAsset(movedPath);
                Assert.That(resolve.Invoke(null, null), Is.Null);
                set.Invoke(null, new object[] { second });
                Assert.That(resolve.Invoke(null, null), Is.SameAs(second));
                set.Invoke(null, new object[] { null });
                Assert.That(resolve.Invoke(null, null), Is.Null);
                Assert.That(EditorPrefs.HasKey(key), Is.True);
            }
            finally
            {
                if (hadKey) EditorPrefs.SetString(key, previous);
                else EditorPrefs.DeleteKey(key);
                AssetDatabase.DeleteAsset(firstPath);
                AssetDatabase.DeleteAsset(secondPath);
                AssetDatabase.DeleteAsset(movedPath);
                SceneCatalogEditorUtility.InvalidateCaches();
            }
        }

        [Test]
        public void AddressSelection_WhenValid_SupportsUndoAndRejectsStaleOwner()
        {
            _menu = CreateGameScene("Test", "old/address", false);
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_menu);
            try
            {
                SceneCatalogEditorUtility.SceneOption[] options = SceneCatalogEditorUtility.GetSceneOptions();
                Assert.That(options.Length, Is.GreaterThan(0), "Fixture requires an existing Addressable scene.");
                MethodInfo apply = editor.GetType().GetMethod("ApplyAddress",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(_menu);
                Assert.That((bool)apply.Invoke(editor, new object[] { options[0].Address, options, snapshot }), Is.True);
                Assert.That(_menu.Address, Is.EqualTo(options[0].Address));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(_menu.Address, Is.EqualTo("old/address"));

                snapshot = new EditorUiSelectionSnapshot(_menu);
                SerializedObject owner = new SerializedObject(_menu);
                owner.FindProperty("address").stringValue = "newer/address";
                owner.ApplyModifiedPropertiesWithoutUndo();
                Assert.That((bool)apply.Invoke(editor, new object[] { options[0].Address, options, snapshot }), Is.False);
                Assert.That(_menu.Address, Is.EqualTo("newer/address"));
            }
            finally
            {
                Undo.ClearUndo(_menu);
                UnityEngine.Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void AddressSelection_WhenAddressNoLongerResolves_PreservesValue()
        {
            _menu = CreateGameScene("Test", "old/address", false);
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(_menu);
            try
            {
                SceneCatalogEditorUtility.SceneOption[] current = SceneCatalogEditorUtility.GetSceneOptions();
                Assert.That(current.Length, Is.GreaterThan(0));
                SceneCatalogEditorUtility.SceneOption[] stale =
                {
                    new SceneCatalogEditorUtility.SceneOption("test/removed/address", current[0].Asset,
                        current[0].Path, current[0].GroupName)
                };
                MethodInfo apply = editor.GetType().GetMethod("ApplyAddress",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That((bool)apply.Invoke(editor, new object[]
                {
                    "test/removed/address", stale, new EditorUiSelectionSnapshot(_menu)
                }), Is.False);
                Assert.That(_menu.Address, Is.EqualTo("old/address"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(editor);
            }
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

        [Test]
        public void GameScene_WhenSelected_UsesWorkflowInspector()
        {
            _menu = CreateGameScene("Menu", "scenes/menu", true);

            UnityEditor.Editor editor =
                UnityEditor.Editor.CreateEditor(_menu);

            try
            {
                Assert.That(editor, Is.Not.Null);
                Assert.That(
                    editor.GetType().Name,
                    Is.EqualTo("GameSceneEditor"));
                Assert.That(_menu.Address, Is.EqualTo("scenes/menu"));
            }
            finally
            {
                Destroy(editor);
            }
        }

        [Test]
        public void GameScenePicker_SearchesAddressGroupAndPath()
        {
            Type pickerType = typeof(SceneCatalogEditorUtility).Assembly
                .GetType(
                    "UnityArchitect.Platforms.Unity.Scene.Editor." +
                    "GameSceneAddressPicker",
                    true);
            MethodInfo matches = pickerType.GetMethod(
                "MatchesSearch",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(
                matches.Invoke(
                    null,
                    new object[]
                    {
                        "scenes/gameplay",
                        "Gameplay",
                        "Scenes Assets/Game/Scenes/Gameplay.unity",
                        "gameplay"
                    }),
                Is.True);
            Assert.That(
                matches.Invoke(
                    null,
                    new object[]
                    {
                        "scenes/gameplay",
                        "Gameplay",
                        "Scenes",
                        "settings"
                    }),
                Is.False);
        }

        [Test]
        public void SceneTemplate_WhenLocalServices_UsesSceneOwnedNames()
        {
            UnityScene scene = EditorSceneManager.NewPreviewScene();

            try
            {
                Type editorAssemblyType =
                    typeof(SceneCatalogEditorUtility);
                Type serviceType = editorAssemblyType.Assembly.GetType(
                    "UnityArchitect.Platforms.Unity.Scene.Editor." +
                    "SceneAuthoringService",
                    true);
                Type templateType = editorAssemblyType.Assembly.GetType(
                    "UnityArchitect.Platforms.Unity.Scene.Editor." +
                    "SceneAuthoringTemplate",
                    true);
                MethodInfo ensureStructure = serviceType.GetMethod(
                    "EnsureSceneStructure",
                    BindingFlags.Static | BindingFlags.NonPublic);
                object localServices = Enum.ToObject(templateType, 1);

                Assert.That(ensureStructure, Is.Not.Null);
                ensureStructure.Invoke(
                    null,
                    new[] { scene, localServices, "Battle" });

                GameObject root = scene
                    .GetRootGameObjects()
                    .Single(value => value.name == "BattleSceneRoot");
                Assert.That(
                    root.transform.Find("BattleServices"),
                    Is.Not.Null);
                Assert.That(
                    root.transform.Find("SceneServices"),
                    Is.Null);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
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
