using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal static partial class LocalizationMigrationService
    {
        public static List<Candidate> Scan(LocalizationConfig config, IReadOnlyList<string> scopes)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            EnsureIdle();
            EnsureSavedConfig(config);
            string configJson = EditorJsonUtility.ToJson(config);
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
                EnsureClosedAsset(assetPath);
                string assetHash = GetFileHash(assetPath);
                int firstCandidate = candidates.Count;
                if (assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    ScanPrefab(assetPath, fallbackKeys, fallbackValues, candidates);
                }
                else if (assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    ScanScene(assetPath, fallbackKeys, fallbackValues, candidates);
                }
                if (assetHash != GetFileHash(assetPath))
                {
                    throw new InvalidOperationException(
                        $"Asset changed during scan: {assetPath}. Scan again.");
                }

                for (int index = firstCandidate; index < candidates.Count; index++)
                {
                    candidates[index].Snapshot = new ScanSnapshot(
                        config, configJson, assetPath, assetHash, candidates[index]);
                }
            }

            MarkConflicts(candidates);
            return candidates
                .OrderBy(value => value.AssetPath, StringComparer.Ordinal)
                .ThenBy(value => value.DisplayPath, StringComparer.Ordinal)
                .ToList();
        }

        internal static string BuildSuggestedKey(string assetPath, string hierarchyPath)
        {
            string assetName = System.IO.Path.GetFileNameWithoutExtension(assetPath ?? string.Empty);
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

            return string.Join(".", segments.Where(value => !string.IsNullOrEmpty(value)));
        }

        internal static string GetFallbackValue(LocalizationConfig config, string key)
        {
            return LocalizationConfigEditorUtility.GetFallbackValue(config, key);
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
                ScanHierarchy(assetPath, true, scene.GetRootGameObjects(), fallbackKeys, fallbackValues, candidates);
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

                    string displayPath = BuildDisplayPath(roots[rootIndex].transform, text.transform);
                    string suggested = fallbackValues.TryGetValue(literal, out string existingKey)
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

        private static Dictionary<string, string> BuildFallbackKeyLookup(LocalizationEditorDocument document)
        {
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException("Localization fallback locale is not configured.");
            return fallback.Entries.ToDictionary(
                entry => entry.Key,
                entry => entry.Value ?? string.Empty,
                StringComparer.Ordinal);
        }

        private static Dictionary<string, string> BuildFallbackValueLookup(LocalizationEditorDocument document)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.Ordinal);
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException("Localization fallback locale is not configured.");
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
                        if (path.StartsWith("Assets/", StringComparison.Ordinal) && paths.Add(path))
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

        private static string BuildDisplayPath(Transform root, Transform target)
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

        private static string BuildIndexPath(Transform root, Transform target, int sceneRootIndex)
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
