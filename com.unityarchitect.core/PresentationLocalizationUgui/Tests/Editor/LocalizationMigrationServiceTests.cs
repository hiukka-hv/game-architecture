using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    public sealed class LocalizationMigrationServiceTests
    {
        private const string TestFolder =
            "Assets/__LocalizationMigrationServiceTests";
        private const string ConfigPath =
            TestFolder + "/LocalizationConfig.asset";
        private const string PrefabPath =
            TestFolder + "/SamplePanel.prefab";

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(TestFolder);
            AssetDatabase.CreateFolder(
                "Assets",
                "__LocalizationMigrationServiceTests");
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(TestFolder);
        }

        [Test]
        public void ScanAndApply_WhenPrefabHasLiteral_AddsFallbackAndBindingOnce()
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Welcome");

            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(
                    config,
                    new[] { PrefabPath });

            Assert.That(candidates, Has.Count.EqualTo(1));
            Assert.That(
                candidates[0].SuggestedKey,
                Is.EqualTo("ui.sample_panel.welcome_label"));
            Assert.That(candidates[0].CanApply, Is.True);

            int applied = LocalizationMigrationService.Apply(
                config,
                candidates);

            Assert.That(applied, Is.EqualTo(1));
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabPath);
            UnityLocalizedText binding =
                prefab.GetComponentInChildren<UnityLocalizedText>(true);
            Assert.That(binding, Is.Not.Null);
            Assert.That(binding.Target.text, Is.EqualTo("Welcome"));
            Assert.That(
                binding.LocalizationKey,
                Is.EqualTo("ui.sample_panel.welcome_label"));

            Assert.That(
                LocalizationMigrationService.GetFallbackValue(
                    config,
                    "ui.sample_panel.welcome_label"),
                Is.EqualTo("Welcome"));
            Assert.That(
                HasLocaleEntry(
                    config,
                    "vi",
                    "ui.sample_panel.welcome_label"),
                Is.False);
            Assert.That(
                LocalizationMigrationService.Scan(
                    config,
                    new[] { PrefabPath }),
                Is.Empty);
        }

        [Test]
        public void Scan_WhenTextLooksDynamic_RequiresManualReview()
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Coins: {0}");

            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(
                    config,
                    new[] { PrefabPath });

            Assert.That(candidates, Has.Count.EqualTo(1));
            Assert.That(candidates[0].CanApply, Is.False);
            Assert.That(candidates[0].IsSelected, Is.False);
            Assert.That(candidates[0].Warning, Does.Contain("dynamic"));
        }

        [Test]
        public void AddScopePath_WhenAssetsRootIsRequested_AddsOnce()
        {
            List<string> scopes = new List<string>();

            Assert.That(
                LocalizationMigrationWindow.AddScopePath(
                    scopes,
                    "Assets"),
                Is.True);
            Assert.That(
                LocalizationMigrationWindow.AddScopePath(
                    scopes,
                    "Assets"),
                Is.False);
            Assert.That(
                LocalizationMigrationWindow.AddScopePath(
                    scopes,
                    "Packages/example"),
                Is.False);
            Assert.That(scopes, Is.EqualTo(new[] { "Assets" }));
        }

        [Test]
        public void AddSelectionPaths_WhenProjectAssetIsSelected_AddsPath()
        {
            UnityEngine.Object folder =
                AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                    TestFolder);
            List<string> scopes = new List<string>();

            int added = LocalizationMigrationWindow.AddSelectionPaths(
                scopes,
                new[] { folder });

            Assert.That(added, Is.EqualTo(1));
            Assert.That(scopes, Is.EqualTo(new[] { TestFolder }));
        }

        [TestCase("literal")]
        [TestCase("hierarchy")]
        [TestCase("binding")]
        [TestCase("deleted")]
        public void Apply_WhenAssetChanged_RejectsWithoutChangingConfig(string change)
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Welcome");
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { PrefabPath });
            byte[] configBefore = File.ReadAllBytes(ConfigPath);
            if (change == "deleted")
            {
                AssetDatabase.DeleteAsset(PrefabPath);
            }
            else
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
                try
                {
                    TMP_Text text = root.GetComponentInChildren<TMP_Text>();
                    if (change == "literal")
                    {
                        text.text = "Changed";
                    }
                    else if (change == "hierarchy")
                    {
                        GameObject sibling = Object.Instantiate(text.gameObject, root.transform);
                        sibling.name = "Replacement";
                        sibling.transform.SetSiblingIndex(0);
                    }
                    else
                    {
                        UnityLocalizedText binding = text.gameObject.AddComponent<UnityLocalizedText>();
                        binding.SetLocalizationKey("existing.key");
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            byte[] assetBefore = File.Exists(PrefabPath) ? File.ReadAllBytes(PrefabPath) : null;
            Assert.Throws<InvalidOperationException>(() => LocalizationMigrationService.Apply(config, candidates));
            Assert.That(File.ReadAllBytes(ConfigPath), Is.EqualTo(configBefore));
            if (assetBefore != null)
            {
                Assert.That(File.ReadAllBytes(PrefabPath), Is.EqualTo(assetBefore));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Apply_WhenConfigChanged_RejectsWithoutChangingPrefab(bool save)
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Welcome");
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { PrefabPath });
            SerializedObject owner = new SerializedObject(config);
            owner.FindProperty("defaultLocale").stringValue = "vi";
            owner.ApplyModifiedPropertiesWithoutUndo();
            if (save)
            {
                AssetDatabase.SaveAssetIfDirty(config);
            }

            byte[] before = File.ReadAllBytes(PrefabPath);
            Assert.Throws<InvalidOperationException>(() => LocalizationMigrationService.Apply(config, candidates));
            Assert.That(File.ReadAllBytes(PrefabPath), Is.EqualTo(before));
            Assert.That(new SerializedObject(config).FindProperty("defaultLocale").stringValue, Is.EqualTo("vi"));
        }

        [Test]
        public void Apply_WhenDifferentConfigSelected_RejectsOldScan()
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Welcome");
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { PrefabPath });
            string otherPath = TestFolder + "/OtherConfig.asset";
            AssetDatabase.CopyAsset(ConfigPath, otherPath);
            LocalizationConfig other = AssetDatabase.LoadAssetAtPath<LocalizationConfig>(otherPath);
            Assert.Throws<InvalidOperationException>(() => LocalizationMigrationService.Apply(other, candidates));
        }

        [Test]
        public void Apply_WhenLaterCandidateIsStale_PreflightLeavesEarlierAssetUntouched()
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Welcome");
            string otherPath = TestFolder + "/SecondPanel.prefab";
            AssetDatabase.CopyAsset(PrefabPath, otherPath);
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { TestFolder });
            byte[] before = File.ReadAllBytes(PrefabPath);
            AssetDatabase.DeleteAsset(otherPath);
            Assert.Throws<InvalidOperationException>(() => LocalizationMigrationService.Apply(config, candidates));
            Assert.That(File.ReadAllBytes(PrefabPath), Is.EqualTo(before));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Apply_WhenLaterSaveFails_RestoresEarlierWrites(bool failAtConfig)
        {
            LocalizationConfig config = CreateConfig();
            CreatePrefab("Welcome");
            string otherPath = TestFolder + "/SecondPanel.prefab";
            AssetDatabase.CopyAsset(PrefabPath, otherPath);
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { TestFolder });
            byte[] before = File.ReadAllBytes(PrefabPath);
            byte[] otherBefore = File.ReadAllBytes(otherPath);
            byte[] configBefore = File.ReadAllBytes(ConfigPath);
            AggregateException failure = Assert.Throws<AggregateException>(() =>
                LocalizationMigrationService.Apply(config, candidates, path =>
                {
                    if (path == (failAtConfig ? ConfigPath : otherPath))
                    {
                        throw new IOException("Injected save failure");
                    }
                }));
            Assert.That(failure.Message, Does.Contain("Attempted writes were restored"));
            Assert.That(File.ReadAllBytes(PrefabPath), Is.EqualTo(before));
            Assert.That(File.ReadAllBytes(otherPath), Is.EqualTo(otherBefore));
            Assert.That(File.ReadAllBytes(ConfigPath), Is.EqualTo(configBefore));
            Assert.That(LocalizationMigrationService.GetFallbackValue(config,
                "ui.sample_panel.welcome_label"), Is.Null.Or.Empty);
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)
                .GetComponentInChildren<UnityLocalizedText>(), Is.Null);
            string marker = "Backups are retained at '";
            int start = failure.Message.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            string backupDirectory = failure.Message.Substring(start).Split('\'')[0];
            Assert.That(File.ReadAllBytes(Path.Combine(backupDirectory, PrefabPath)), Is.EqualTo(before));
            Directory.Delete(backupDirectory, true);
        }

        [Test]
        public void Apply_WhenSceneIsOpen_RejectsAndPreservesUnsavedText()
        {
            LocalizationConfig config = CreateConfig();
            string scenePath = TestFolder + "/Panel.unity";
            CreateSceneAsset(scenePath);
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { scenePath });
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                TMP_Text text = scene.GetRootGameObjects()[0].GetComponent<TMP_Text>();
                text.text = "Unsaved";
                EditorSceneManager.MarkSceneDirty(scene);
                Assert.Throws<InvalidOperationException>(() => LocalizationMigrationService.Apply(config, candidates));
                Assert.That(text.text, Is.EqualTo("Unsaved"));
                Assert.That(scene.isDirty, Is.True);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public void Apply_WhenClosedSceneIsCurrent_PersistsBindingAndFallback()
        {
            LocalizationConfig config = CreateConfig();
            string scenePath = TestFolder + "/Panel.unity";
            CreateSceneAsset(scenePath);
            Scene scene;
            List<LocalizationMigrationService.Candidate> candidates =
                LocalizationMigrationService.Scan(config, new[] { scenePath });
            Scene previousActive = SceneManager.GetActiveScene();
            int previousCount = SceneManager.sceneCount;
            Assert.That(LocalizationMigrationService.Apply(config, candidates), Is.EqualTo(1));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(previousActive));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(previousCount));
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                UnityLocalizedText binding = scene.GetRootGameObjects()[0].GetComponent<UnityLocalizedText>();
                Assert.That(binding, Is.Not.Null);
                Assert.That(LocalizationMigrationService.GetFallbackValue(config, binding.LocalizationKey),
                    Is.EqualTo("Welcome"));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void CreateSceneAsset(string scenePath)
        {
            // A saved empty scene allows additive editing without replacing the runner's untitled scene.
            File.WriteAllText(scenePath,
                "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" +
                "--- !u!1660057539 &9223372036854775807\n" +
                "SceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots: []\n");
            AssetDatabase.ImportAsset(scenePath);
            Scene previousActive = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                GameObject label = new GameObject("Label", typeof(TextMeshProUGUI));
                SceneManager.MoveGameObjectToScene(label, scene);
                label.GetComponent<TMP_Text>().text = "Welcome";
                Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previousActive.IsValid() && previousActive.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActive);
                }
            }
        }

        private static LocalizationConfig CreateConfig()
        {
            LocalizationConfig config =
                ScriptableObject.CreateInstance<LocalizationConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("defaultLocale").stringValue = "en";
            serialized.FindProperty("fallbackLocale").stringValue = "en";
            SerializedProperty tables = serialized.FindProperty("tables");
            tables.arraySize = 2;
            tables.GetArrayElementAtIndex(0)
                .FindPropertyRelative("locale").stringValue = "en";
            tables.GetArrayElementAtIndex(0)
                .FindPropertyRelative("entries").arraySize = 0;
            tables.GetArrayElementAtIndex(1)
                .FindPropertyRelative("locale").stringValue = "vi";
            tables.GetArrayElementAtIndex(1)
                .FindPropertyRelative("entries").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(config);
            return config;
        }

        private static bool HasLocaleEntry(
            LocalizationConfig config,
            string locale,
            string key)
        {
            SerializedProperty tables = new SerializedObject(config)
                .FindProperty("tables");
            for (int tableIndex = 0;
                 tableIndex < tables.arraySize;
                 tableIndex++)
            {
                SerializedProperty table =
                    tables.GetArrayElementAtIndex(tableIndex);
                if (table.FindPropertyRelative("locale").stringValue !=
                    locale)
                {
                    continue;
                }

                SerializedProperty entries =
                    table.FindPropertyRelative("entries");
                for (int entryIndex = 0;
                     entryIndex < entries.arraySize;
                     entryIndex++)
                {
                    if (entries.GetArrayElementAtIndex(entryIndex)
                            .FindPropertyRelative("key").stringValue == key)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void CreatePrefab(string text)
        {
            GameObject root = new GameObject(
                "SamplePanel",
                typeof(RectTransform));
            GameObject label = new GameObject(
                "WelcomeLabel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            label.transform.SetParent(root.transform, false);
            label.GetComponent<TextMeshProUGUI>().text = text;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }
    }
}
