using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal static class LocalizationMigrationService
    {
        internal sealed class Candidate
        {
            public string AssetPath;
            public string DisplayPath;
            public string TransformIndexPath;
            public string CurrentText;
            public string SuggestedKey;
            public string Warning;
            public bool IsScene;
            public bool IsSelected = true;
            public bool CanApply = true;
        }

        public static List<Candidate> Scan(
            LocalizationConfig config,
            IReadOnlyList<string> scopes)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            string[] roots = NormalizeScopes(scopes);
            LocalizationEditorDocument document =
                LocalizationConfigEditorUtility.ReadDocument(config);
            Dictionary<string, string> fallbackKeys =
                BuildFallbackKeyLookup(document);
            Dictionary<string, string> fallbackValues =
                BuildFallbackValueLookup(document);
            List<Candidate> candidates = new List<Candidate>();

            foreach (string assetPath in FindAssets(roots))
            {
                if (assetPath.EndsWith(
                        ".prefab",
                        StringComparison.OrdinalIgnoreCase))
                {
                    ScanPrefab(
                        assetPath,
                        fallbackKeys,
                        fallbackValues,
                        candidates);
                }
                else if (assetPath.EndsWith(
                             ".unity",
                             StringComparison.OrdinalIgnoreCase))
                {
                    ScanScene(
                        assetPath,
                        fallbackKeys,
                        fallbackValues,
                        candidates);
                }
            }

            MarkConflicts(candidates);
            return candidates
                .OrderBy(value => value.AssetPath, StringComparer.Ordinal)
                .ThenBy(value => value.DisplayPath, StringComparer.Ordinal)
                .ToList();
        }

        public static int Apply(
            LocalizationConfig config,
            IReadOnlyList<Candidate> candidates)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            List<Candidate> selected = candidates?
                .Where(value =>
                    value != null &&
                    value.IsSelected &&
                    value.CanApply)
                .ToList() ?? new List<Candidate>();
            if (selected.Count == 0)
            {
                return 0;
            }

            ValidateSelected(config, selected);
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Migrate UI Localization");

            foreach (IGrouping<string, Candidate> group in selected.GroupBy(
                         value => value.AssetPath,
                         StringComparer.Ordinal))
            {
                Candidate first = group.First();
                if (first.IsScene)
                {
                    ApplyScene(group.Key, group.ToList());
                }
                else
                {
                    ApplyPrefab(group.Key, group.ToList());
                }
            }

            ApplyFallbackEntries(config, selected);
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undoGroup);
            return selected.Count;
        }

        internal static string BuildSuggestedKey(
            string assetPath,
            string hierarchyPath)
        {
            string assetName = System.IO.Path.GetFileNameWithoutExtension(
                assetPath ?? string.Empty);
            string[] hierarchy = (hierarchyPath ?? string.Empty)
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> segments = new List<string>
            {
                "ui",
                NormalizeSegment(assetName)
            };

            int start = Math.Max(0, hierarchy.Length - 3);
            for (int index = start; index < hierarchy.Length; index++)
            {
                string segment = NormalizeSegment(hierarchy[index]);
                if (!string.IsNullOrEmpty(segment) &&
                    !string.Equals(segment, "label", StringComparison.Ordinal) &&
                    !string.Equals(
                        segments[segments.Count - 1],
                        segment,
                        StringComparison.Ordinal))
                {
                    segments.Add(segment);
                }
            }

            return string.Join(
                ".",
                segments.Where(value => !string.IsNullOrEmpty(value)));
        }

        internal static string GetFallbackValue(
            LocalizationConfig config,
            string key)
        {
            return LocalizationConfigEditorUtility.GetFallbackValue(
                config,
                key);
        }

        private static void ScanPrefab(
            string assetPath,
            IReadOnlyDictionary<string, string> fallbackKeys,
            IReadOnlyDictionary<string, string> fallbackValues,
            ICollection<Candidate> candidates)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try
            {
                ScanHierarchy(
                    assetPath,
                    false,
                    new[] { root },
                    fallbackKeys,
                    fallbackValues,
                    candidates);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ScanScene(
            string assetPath,
            IReadOnlyDictionary<string, string> fallbackKeys,
            IReadOnlyDictionary<string, string> fallbackValues,
            ICollection<Candidate> candidates)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(assetPath);
            try
            {
                ScanHierarchy(
                    assetPath,
                    true,
                    scene.GetRootGameObjects(),
                    fallbackKeys,
                    fallbackValues,
                    candidates);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void ScanHierarchy(
            string assetPath,
            bool isScene,
            IReadOnlyList<GameObject> roots,
            IReadOnlyDictionary<string, string> fallbackKeys,
            IReadOnlyDictionary<string, string> fallbackValues,
            ICollection<Candidate> candidates)
        {
            for (int rootIndex = 0; rootIndex < roots.Count; rootIndex++)
            {
                TMP_Text[] texts = roots[rootIndex]
                    .GetComponentsInChildren<TMP_Text>(true);
                for (int textIndex = 0;
                     textIndex < texts.Length;
                     textIndex++)
                {
                    TMP_Text text = texts[textIndex];
                    string literal = text.text ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(literal) ||
                        HasAssignedBinding(text))
                    {
                        continue;
                    }

                    string displayPath = BuildDisplayPath(
                        roots[rootIndex].transform,
                        text.transform);
                    string suggested = fallbackValues.TryGetValue(
                        literal,
                        out string existingKey)
                        ? existingKey
                        : BuildSuggestedKey(assetPath, displayPath);
                    Candidate candidate = new Candidate
                    {
                        AssetPath = assetPath,
                        DisplayPath = displayPath,
                        TransformIndexPath = BuildIndexPath(
                            roots[rootIndex].transform,
                            text.transform,
                            isScene ? rootIndex : -1),
                        CurrentText = literal,
                        SuggestedKey = suggested,
                        IsScene = isScene
                    };

                    if (LooksDynamic(literal))
                    {
                        candidate.CanApply = false;
                        candidate.IsSelected = false;
                        candidate.Warning =
                            "Possible dynamic/formatted text; migrate it " +
                            "manually with explicit arguments.";
                    }
                    else if (fallbackKeys.TryGetValue(
                                 suggested,
                                 out string existingValue) &&
                             !string.Equals(
                                 existingValue,
                                 literal,
                                 StringComparison.Ordinal))
                    {
                        candidate.CanApply = false;
                        candidate.IsSelected = false;
                        candidate.Warning =
                            $"Key already has fallback value " +
                            $"'{existingValue}'.";
                    }

                    candidates.Add(candidate);
                }
            }
        }

        private static void MarkConflicts(IReadOnlyList<Candidate> candidates)
        {
            foreach (IGrouping<string, Candidate> group in candidates.GroupBy(
                         value => value.SuggestedKey,
                         StringComparer.Ordinal))
            {
                if (group.Select(value => value.CurrentText)
                    .Distinct(StringComparer.Ordinal)
                    .Count() <= 1)
                {
                    continue;
                }

                foreach (Candidate candidate in group)
                {
                    candidate.CanApply = false;
                    candidate.IsSelected = false;
                    candidate.Warning =
                        "Suggested key conflicts with another literal in " +
                        "this scan.";
                }
            }
        }

        private static void ValidateSelected(
            LocalizationConfig config,
            IReadOnlyList<Candidate> selected)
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

        private static void ApplyPrefab(
            string assetPath,
            IReadOnlyList<Candidate> candidates)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try
            {
                Undo.RegisterFullObjectHierarchyUndo(
                    root,
                    "Migrate Prefab Localization");
                for (int index = 0; index < candidates.Count; index++)
                {
                    TMP_Text text = ResolveText(
                        new[] { root },
                        candidates[index]);
                    ConfigureBinding(text, candidates[index].SuggestedKey);
                }

                PrefabUtility.SaveAsPrefabAsset(root, assetPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ApplyScene(
            string assetPath,
            IReadOnlyList<Candidate> candidates)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(assetPath);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int rootIndex = 0;
                     rootIndex < roots.Length;
                     rootIndex++)
                {
                    Undo.RegisterFullObjectHierarchyUndo(
                        roots[rootIndex],
                        "Migrate Scene Localization");
                }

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
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void ConfigureBinding(TMP_Text text, string key)
        {
            UnityLocalizedText binding =
                text.GetComponent<UnityLocalizedText>();
            if (binding == null)
            {
                binding = Undo.AddComponent<UnityLocalizedText>(
                    text.gameObject);
            }

            Undo.RecordObject(binding, "Configure Localized Text");
            SerializedObject serialized = new SerializedObject(binding);
            serialized.FindProperty("target").objectReferenceValue = text;
            serialized.FindProperty("localizationKey").stringValue = key;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(binding);
        }

        private static TMP_Text ResolveText(
            IReadOnlyList<GameObject> roots,
            Candidate candidate)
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
            if (text == null)
            {
                throw new InvalidOperationException(
                    $"Text target moved since scan: {candidate.AssetPath} " +
                    $"({candidate.DisplayPath}). Scan again.");
            }

            return text;
        }

        private static void ApplyFallbackEntries(
            LocalizationConfig config,
            IReadOnlyList<Candidate> candidates)
        {
            LocalizationEditorDocument document =
                LocalizationConfigEditorUtility.ReadDocument(config);
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException(
                    "Localization fallback locale is not configured.");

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

            LocalizationConfigEditorUtility.ApplyDocument(
                config,
                document,
                "Add Migrated Localization Keys",
                true);
        }

        private static bool HasAssignedBinding(TMP_Text text)
        {
            UnityLocalizedText direct =
                text.GetComponent<UnityLocalizedText>();
            return direct != null &&
                   !string.IsNullOrWhiteSpace(direct.LocalizationKey);
        }

        private static Dictionary<string, string> BuildFallbackKeyLookup(
            LocalizationEditorDocument document)
        {
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException(
                    "Localization fallback locale is not configured.");
            return fallback.Entries.ToDictionary(
                entry => entry.Key,
                entry => entry.Value ?? string.Empty,
                StringComparer.Ordinal);
        }

        private static Dictionary<string, string> BuildFallbackValueLookup(
            LocalizationEditorDocument document)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.Ordinal);
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException(
                    "Localization fallback locale is not configured.");
            for (int index = 0; index < fallback.Entries.Count; index++)
            {
                LocalizationEditorEntry entry = fallback.Entries[index];
                if (!string.IsNullOrEmpty(entry.Value) &&
                    !result.ContainsKey(entry.Value))
                {
                    result.Add(entry.Value, entry.Key);
                }
            }

            return result;
        }

        private static IEnumerable<string> FindAssets(string[] roots)
        {
            HashSet<string> paths =
                new HashSet<string>(StringComparer.Ordinal);
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                string root = roots[rootIndex];
                if (root.EndsWith(
                        ".prefab",
                        StringComparison.OrdinalIgnoreCase) ||
                    root.EndsWith(
                        ".unity",
                        StringComparison.OrdinalIgnoreCase))
                {
                    if (paths.Add(root))
                    {
                        yield return root;
                    }

                    continue;
                }

                foreach (string filter in new[] { "t:Prefab", "t:Scene" })
                {
                    string[] guids = AssetDatabase.FindAssets(
                        filter,
                        new[] { root });
                    for (int index = 0; index < guids.Length; index++)
                    {
                        string path =
                            AssetDatabase.GUIDToAssetPath(guids[index]);
                        if (path.StartsWith(
                                "Assets/",
                                StringComparison.Ordinal) &&
                            paths.Add(path))
                        {
                            yield return path;
                        }
                    }
                }
            }
        }

        private static string[] NormalizeScopes(IReadOnlyList<string> scopes)
        {
            string[] result = scopes?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Replace('\\', '/').TrimEnd('/'))
                .Where(value =>
                    value.Equals("Assets", StringComparison.Ordinal) ||
                    value.StartsWith("Assets/", StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToArray() ?? Array.Empty<string>();
            if (result.Length == 0)
            {
                throw new InvalidOperationException(
                    "Choose at least one folder, prefab, or scene under " +
                    "Assets. Package and vendor content is excluded by " +
                    "default.");
            }

            return result;
        }

        private static string BuildDisplayPath(
            Transform root,
            Transform target)
        {
            Stack<string> segments = new Stack<string>();
            Transform current = target;
            while (current != null)
            {
                segments.Push(current.name);
                if (current == root)
                {
                    break;
                }

                current = current.parent;
            }

            return string.Join("/", segments);
        }

        private static string BuildIndexPath(
            Transform root,
            Transform target,
            int sceneRootIndex)
        {
            Stack<int> indexes = new Stack<int>();
            Transform current = target;
            while (current != root)
            {
                indexes.Push(current.GetSiblingIndex());
                current = current.parent;
            }

            List<string> values = indexes
                .Select(value => value.ToString())
                .ToList();
            if (sceneRootIndex >= 0)
            {
                values.Insert(0, sceneRootIndex.ToString());
            }

            return string.Join("/", values);
        }

        private static bool LooksDynamic(string value) =>
            value.IndexOf('{') >= 0 ||
            value.IndexOf('}') >= 0 ||
            value.IndexOf('<') >= 0 ||
            value.IndexOf('>') >= 0;

        private static string NormalizeSegment(string value)
        {
            StringBuilder builder = new StringBuilder();
            bool previousWasSeparator = true;
            for (int index = 0; index < (value?.Length ?? 0); index++)
            {
                char character = value[index];
                if (!char.IsLetterOrDigit(character))
                {
                    if (!previousWasSeparator && builder.Length > 0)
                    {
                        builder.Append('_');
                    }

                    previousWasSeparator = true;
                    continue;
                }

                if (char.IsUpper(character) &&
                    !previousWasSeparator &&
                    builder.Length > 0 &&
                    builder[builder.Length - 1] != '_')
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(character));
                previousWasSeparator = false;
            }

            return builder.ToString().Trim('_');
        }
    }
}
