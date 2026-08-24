using System.Collections.Generic;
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
