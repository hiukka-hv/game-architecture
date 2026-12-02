using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal static partial class LocalizationMigrationService
    {
        public static int Apply(
            LocalizationConfig config,
            IReadOnlyList<Candidate> candidates,
            Action<string> afterSave = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            List<Candidate> selected = candidates?
                .Where(value => value != null && value.IsSelected && value.CanApply)
                .ToList() ?? new List<Candidate>();

            if (selected.Count == 0)
            {
                return 0;
            }

            EnsureIdle();
            EnsureSavedConfig(config);
            ValidateSelected(config, selected);
            BuildFallbackDocument(config, selected);
            List<IGrouping<string, Candidate>> groups = selected
                .GroupBy(value => value.AssetPath, StringComparer.Ordinal)
                .ToList();

            foreach (IGrouping<string, Candidate> group in groups)
            {
                ValidateAsset(config, group.ToList());
            }

            string configPath = AssetDatabase.GetAssetPath(config);
            var backup = new LocalizationMigrationBackup();

            try
            {
                backup.Capture(groups.Select(value => value.Key).Concat(new[] { configPath }));
                WriteAll(config, selected, groups, configPath, backup, afterSave);
            }
            catch (Exception failure)
            {
                throw backup.RestoreAfterFailure(failure);
            }

            backup.DeleteQuietly();
            return selected.Count;
        }

        private static void WriteAll(
            LocalizationConfig config,
            List<Candidate> selected,
            List<IGrouping<string, Candidate>> groups,
            string configPath,
            LocalizationMigrationBackup backup,
            Action<string> afterSave)
        {
            foreach (IGrouping<string, Candidate> group in groups)
            {
                EnsureIdle();
                ValidateAsset(config, group.ToList());
                backup.MarkAttempted(group.Key);

                if (group.First().IsScene)
                {
                    ApplyScene(group.Key, group.ToList());
                }
                else
                {
                    ApplyPrefab(group.Key, group.ToList());
                }

                afterSave?.Invoke(group.Key);
            }

            EnsureIdle();
            EnsureSavedConfig(config);
            selected[0].Snapshot.ValidateConfig(config);
            backup.MarkAttempted(configPath);
            ApplyFallbackEntries(config, selected);
            afterSave?.Invoke(configPath);
        }

        private static void ValidateSelected(LocalizationConfig config, IReadOnlyList<Candidate> selected)
        {
            LocalizationEditorDocument document =
                LocalizationConfigEditorUtility.ReadDocument(config);
            Dictionary<string, string> known =
                BuildFallbackKeyLookup(document);
            Dictionary<string, string> batch =
                new Dictionary<string, string>(StringComparer.Ordinal);

            for (int index = 0; index < selected.Count; index++)
            {
                Candidate candidate = selected[index];
                candidate.SuggestedKey = candidate.SuggestedKey?.Trim();
                if (string.IsNullOrEmpty(candidate.SuggestedKey))
                {
                    throw new InvalidOperationException(
                        $"{candidate.AssetPath}: localization key is empty.");
                }

                if ((known.TryGetValue(
                         candidate.SuggestedKey,
                         out string knownValue) &&
                     !string.Equals(
                         knownValue,
                         candidate.CurrentText,
                         StringComparison.Ordinal)) ||
                    (batch.TryGetValue(
                         candidate.SuggestedKey,
                         out string batchValue) &&
                     !string.Equals(
                         batchValue,
                         candidate.CurrentText,
                         StringComparison.Ordinal)))
                {
                    throw new InvalidOperationException(
                        $"Key '{candidate.SuggestedKey}' has conflicting " +
                        "fallback values.");
                }

                batch[candidate.SuggestedKey] = candidate.CurrentText;
            }
        }

        private static void ValidateAsset(LocalizationConfig config, IReadOnlyList<Candidate> candidates)
        {
            Candidate first = candidates[0];
            EnsureClosedAsset(first.AssetPath);
            foreach (Candidate candidate in candidates)
            {
                if (candidate.Snapshot == null)
                {
                    throw new InvalidOperationException("Missing scan snapshot. Scan again.");
                }

                candidate.Snapshot.Validate(config, candidate);
            }

            if (first.IsScene)
            {
                Scene scene = EditorSceneManager.OpenPreviewScene(first.AssetPath);
                try
                {
                    foreach (Candidate candidate in candidates)
                    {
                        ResolveText(scene.GetRootGameObjects(), candidate);
                    }
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            else
            {
                GameObject root = PrefabUtility.LoadPrefabContents(first.AssetPath);
                try
                {
                    foreach (Candidate candidate in candidates)
                    {
                        ResolveText(new[] { root }, candidate);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void ApplyPrefab(string assetPath, IReadOnlyList<Candidate> candidates)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try
            {
                for (int index = 0; index < candidates.Count; index++)
                {
                    TMP_Text text = ResolveText(
                        new[] { root },
                        candidates[index]);
                    ConfigureBinding(text, candidates[index].SuggestedKey);
                }

                PrefabUtility.SaveAsPrefabAsset(root, assetPath, out bool success);
                if (!success)
                {
                    throw new IOException($"Failed to save migrated prefab '{assetPath}'.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ApplyScene(string assetPath, IReadOnlyList<Candidate> candidates)
        {
            Scene previousActive = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int index = 0; index < candidates.Count; index++)
                {
                    TMP_Text text = ResolveText(roots, candidates[index]);
                    ConfigureBinding(text, candidates[index].SuggestedKey);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, assetPath))
                {
                    throw new InvalidOperationException(
                        $"Failed to save migrated scene '{assetPath}'.");
                }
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

        private static void ConfigureBinding(TMP_Text text, string key)
        {
            UnityLocalizedText binding =
                text.GetComponent<UnityLocalizedText>();
            if (binding == null)
            {
                binding = text.gameObject.AddComponent<UnityLocalizedText>();
            }

            SerializedObject serialized = new SerializedObject(binding);
            serialized.FindProperty("target").objectReferenceValue = text;
            serialized.FindProperty("localizationKey").stringValue = key;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(binding);
        }

        private static TMP_Text ResolveText(IReadOnlyList<GameObject> roots, Candidate candidate)
        {
            string[] values = candidate.TransformIndexPath.Split(
                new[] { '/' },
                StringSplitOptions.RemoveEmptyEntries);
            int valueIndex = 0;
            int rootIndex = candidate.IsScene
                ? int.Parse(values[valueIndex++])
                : 0;
            Transform current = roots[rootIndex].transform;
            while (valueIndex < values.Length)
            {
                current = current.GetChild(int.Parse(values[valueIndex++]));
            }

            TMP_Text text = current.GetComponent<TMP_Text>();
            if (text == null || text.text != candidate.CurrentText || HasAssignedBinding(text))
            {
                throw new InvalidOperationException(
                    $"Text target moved since scan: {candidate.AssetPath} " +
                    $"({candidate.DisplayPath}). Scan again.");
            }

            return text;
        }

        private static LocalizationEditorDocument BuildFallbackDocument(
            LocalizationConfig config,
            IReadOnlyList<Candidate> candidates)
        {
            LocalizationEditorDocument document =
                LocalizationConfigEditorUtility.ReadDocument(config);
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException("Localization fallback locale is not configured.");

            foreach (Candidate candidate in candidates)
            {
                if (fallback.FindEntry(candidate.SuggestedKey) != null)
                {
                    continue;
                }

                fallback.Entries.Add(
                    new LocalizationEditorEntry
                    {
                        Key = candidate.SuggestedKey,
                        Value = candidate.CurrentText
                    });
            }

            LocalizationConfigEditorUtility.ValidateDocument(document);
            return document;
        }

        private static void ApplyFallbackEntries(LocalizationConfig config, IReadOnlyList<Candidate> candidates)
        {
            LocalizationEditorDocument document = BuildFallbackDocument(config, candidates);
            LocalizationEditorLocale fallback = document.FindLocale(document.FallbackLocale);
            SerializedObject owner = new SerializedObject(config);
            SerializedProperty tables = owner.FindProperty("tables");
            for (int index = 0; index < tables.arraySize; index++)
            {
                SerializedProperty table = tables.GetArrayElementAtIndex(index);
                if (table.FindPropertyRelative("locale").stringValue != document.FallbackLocale)
                {
                    continue;
                }

                SerializedProperty entries = table.FindPropertyRelative("entries");
                entries.arraySize = fallback.Entries.Count;
                for (int entryIndex = 0; entryIndex < fallback.Entries.Count; entryIndex++)
                {
                    SerializedProperty entry = entries.GetArrayElementAtIndex(entryIndex);
                    entry.FindPropertyRelative("key").stringValue = fallback.Entries[entryIndex].Key;
                    entry.FindPropertyRelative("value").stringValue = fallback.Entries[entryIndex].Value;
                }
            }

            owner.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            LocalizationKeyCatalogCache.Invalidate(config);
            AssetDatabase.SaveAssetIfDirty(config);
            if (EditorUtility.IsDirty(config))
            {
                throw new IOException("Failed to save the localization config.");
            }
        }

        private static bool HasAssignedBinding(TMP_Text text)
        {
            UnityLocalizedText direct =
                text.GetComponent<UnityLocalizedText>();
            return direct != null &&
                   !string.IsNullOrWhiteSpace(direct.LocalizationKey);
        }
    }
}
