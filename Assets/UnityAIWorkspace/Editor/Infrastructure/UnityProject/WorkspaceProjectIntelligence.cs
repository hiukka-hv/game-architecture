using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityAIWorkspace.Core.Knowledge;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // A bounded, read-only index of project assets. It records structure and
    // source provenance, NOT guessed gameplay semantics or runtime correctness.
    internal static class WorkspaceProjectIntelligence
    {
        internal const int MaxIndexedAssets = 220;
        internal const int MaxComponents = 36;
        internal const int MaxDependencies = 32;
        private static string Root => WorkspaceStoragePaths.KnowledgeRoot;
        internal static string IndexPath => Path.Combine(Root, "asset-index-v1.json");

        internal static WorkspaceKnowledgeIndex Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException(
                    "Build project knowledge only when Unity is idle in Edit Mode.");

            var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
            CollectPaths("t:Prefab", "prefab", entries);
            CollectPaths("t:Scene", "scene", entries);
            CollectPaths("t:ScriptableObject", "scriptableObject", entries);
            CollectPaths("t:MonoScript", "script", entries);
            var index = new WorkspaceKnowledgeIndex
            {
                projectId = WorkspaceProjectIdentity.ProjectId,
                generatedUtc = DateTime.UtcNow.ToString("o"),
                totalCandidates = entries.Count,
                coverageNote = "Read-only bounded Editor asset index. Serialized structure " +
                    "and dependencies only; no verified gameplay behavior, complete " +
                    "project baseline or runtime execution."
            };
            foreach (var entry in RepresentativeSample(entries))
            {
                var fact = DescribeAsset(entry.Key, entry.Value);
                if (fact != null) index.assets.Add(fact);
            }
            index.indexedCount = index.assets.Count;
            index.truncated |= index.indexedCount < index.totalCandidates ||
                index.assets.Any(x => x.truncated);
            index.sourceRevision = Fingerprint(index);
            return index;
        }

        private static WorkspaceAssetFact DescribeAsset(string assetPath, string assetKind)
        {
            var path = assetPath;
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrWhiteSpace(guid)) return null;
            var fact = new WorkspaceAssetFact
            {
                id = guid,
                path = path,
                name = Path.GetFileNameWithoutExtension(path),
                assetType = assetKind,
                dependencyHash = AssetDatabase.GetAssetDependencyHash(path).ToString(),
                evidenceKind = "editor-serialized-asset",
            };
            try
            {
                var deps = AssetDatabase.GetDependencies(path, false)
                    .Where(x => !string.IsNullOrWhiteSpace(x) &&
                        x.StartsWith("Assets/", StringComparison.Ordinal))
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToArray();
                fact.scriptPaths = deps.Where(x =>
                        x.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    .Take(MaxDependencies).ToArray();
                fact.prefabReferences = deps.Where(x =>
                        x.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    .Take(MaxDependencies).ToArray();
                if (fact.scriptPaths.Length + fact.prefabReferences.Length <
                    deps.Count(x => x.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                        x.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)))
                    fact.truncated = true;

                if (fact.assetType == "prefab")
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab != null)
                    {
                        var components = prefab.GetComponentsInChildren<Component>(true);
                        fact.componentTypes = components.Where(c => c != null)
                            .Select(c => c.GetType().FullName)
                            .Where(x => !string.IsNullOrWhiteSpace(x))
                            .Distinct(StringComparer.Ordinal)
                            .OrderBy(x => x, StringComparer.Ordinal)
                            .Take(MaxComponents).ToArray();
                        if (components.Length > MaxComponents)
                            fact.truncated = true;
                    }
                }
            }
            catch (Exception)
            {
                // A single asset with missing scripts/dependencies does not erase the
                // whole index. Mark this fact incomplete, never make behavior claims.
                fact.truncated = true;
            }
            return fact;
        }

        // Search the entire AssetDatabase for task-relevant names even when a
        // specific Prefab/Element is absent from the representative saved index.
        internal static IReadOnlyList<WorkspaceAssetFact> FindRelevant(string query,
            int maxResults = 12)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                return Array.Empty<WorkspaceAssetFact>();
            if (maxResults < 1 || maxResults > 32)
                throw new ArgumentOutOfRangeException(nameof(maxResults));
            var tokens = WorkspaceKnowledgeCatalog.Tokenize(query).Take(6).ToArray();
            if (tokens.Length == 0) return Array.Empty<WorkspaceAssetFact>();
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (var token in tokens)
            {
                foreach (var guid in AssetDatabase.FindAssets(token, new[] { "Assets" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.StartsWith("Assets/", StringComparison.Ordinal) &&
                        !WorkspaceStoragePaths.IsWorkspaceAsset(path))
                        paths.Add(path);
                }
            }

            return paths.Select(path => new
                {
                    Path = path,
                    Kind = AssetKind(path),
                    Score = tokens.Sum(word =>
                    {
                        var name = Path.GetFileNameWithoutExtension(path);
                        return string.Equals(name, word,
                            StringComparison.OrdinalIgnoreCase) ? 10 :
                            name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ? 5 :
                            path.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
                    })
                })
                .Where(x => x.Kind != null && x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Path, StringComparer.Ordinal)
                .Take(maxResults)
                .Select(x => DescribeAsset(x.Path, x.Kind))
                .Where(x => x != null).ToArray();
        }

        private static string AssetKind(string path)
        {
            if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) return "prefab";
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return "scene";
            if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return "script";
            if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            {
                var type = AssetDatabase.GetMainAssetTypeAtPath(path);
                if (type != null && typeof(ScriptableObject).IsAssignableFrom(type))
                    return "scriptableObject";
            }
            return null;
        }

        internal static WorkspaceKnowledgeIndex Load()
        {
            if (!File.Exists(IndexPath))
                throw new FileNotFoundException(
                    "Shared Project Knowledge not indexed. Run Build Shared Project Index.",
                    IndexPath);
            if (new FileInfo(IndexPath).Length > 4 * 1024 * 1024)
                throw new InvalidDataException("Knowledge index exceeds the read budget.");
            var data = JsonUtility.FromJson<WorkspaceKnowledgeIndex>(
                File.ReadAllText(IndexPath));
            new WorkspaceKnowledgeCatalog(data);
            if (data.sourceRevision != Fingerprint(data))
                throw new InvalidDataException("Knowledge index fingerprint is invalid.");
            return data;
        }

        internal static void Save(WorkspaceKnowledgeIndex index)
        {
            new WorkspaceKnowledgeCatalog(index);
            if (index.sourceRevision != Fingerprint(index))
                throw new InvalidDataException("Refusing to persist unverified index.");
            Directory.CreateDirectory(Root);
            var temp = IndexPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(index, true),
                    new UTF8Encoding(false));
                if (File.Exists(IndexPath))
                    File.Replace(temp, IndexPath, IndexPath + ".bak");
                else File.Move(temp, IndexPath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        // The fingerprint covers the bounded index, not all project content.
        private static string Fingerprint(WorkspaceKnowledgeIndex data)
        {
            var builder = new StringBuilder("shared-assets/v1\n")
                .Append(data.projectId).Append('\n')
                .Append(data.totalCandidates).Append(':')
                .Append(data.indexedCount).Append(':')
                .Append(data.truncated).Append('\n');
            foreach (var item in data.assets.OrderBy(x => x.id, StringComparer.Ordinal))
            {
                builder.Append(item.id).Append('|').Append(item.path).Append('|')
                    .Append(item.assetType).Append('|')
                    .Append(item.dependencyHash).Append('|').Append(item.truncated).Append('\n');
                foreach (var field in item.componentTypes ?? Array.Empty<string>())
                    builder.Append("c:").Append(field).Append('\n');
                foreach (var field in item.scriptPaths ?? Array.Empty<string>())
                    builder.Append("s:").Append(field).Append('\n');
                foreach (var field in item.prefabReferences ?? Array.Empty<string>())
                    builder.Append("p:").Append(field).Append('\n');
            }
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(
                    Encoding.UTF8.GetBytes(builder.ToString())))
                    .Replace("-", "").ToLowerInvariant();
        }

        // Cheap query-time freshness check for selected records only. Incomplete
        // indices must remain marked as such; do not silently re-scan large projects.
        internal static bool IsCurrent(WorkspaceAssetFact fact)
        {
            if (fact == null || string.IsNullOrWhiteSpace(fact.path)) return false;
            var guid = AssetDatabase.AssetPathToGUID(fact.path);
            return guid == fact.id &&
                AssetDatabase.GetAssetDependencyHash(fact.path).ToString() ==
                    fact.dependencyHash;
        }

        // Avoid ordering bias: a script-heavy folder must not eclipse all
        // prefabs or scenes merely because its path sorts first.
        private static IEnumerable<KeyValuePair<string, string>> RepresentativeSample(
            SortedDictionary<string, string> paths)
        {
            var groups = paths.GroupBy(x => x.Value)
                .OrderBy(x => x.Key, StringComparer.Ordinal).ToArray();
            if (paths.Count <= MaxIndexedAssets) return paths.ToArray();
            var selected = new List<KeyValuePair<string, string>>(MaxIndexedAssets);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var perType = Math.Max(1, MaxIndexedAssets / Math.Max(1, groups.Length));
            foreach (var group in groups)
            {
                var items = group.ToArray();
                var n = Math.Min(items.Length, perType);
                for (var i = 0; i < n; i++)
                {
                    var item = items[(int)((long)i * items.Length / n)];
                    if (seen.Add(item.Key)) selected.Add(item);
                }
            }
            // Fill unused capacity deterministically from not-yet-indexed paths.
            foreach (var item in paths)
            {
                if (selected.Count >= MaxIndexedAssets) break;
                if (seen.Add(item.Key)) selected.Add(item);
            }
            return selected.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray();
        }

        private static void CollectPaths(string filter, string type,
            IDictionary<string, string> output)
        {
            foreach (var guid in AssetDatabase.FindAssets(filter, new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    WorkspaceStoragePaths.IsWorkspaceAsset(path))
                    continue;
                if (!output.ContainsKey(path)) output.Add(path, type);
            }
        }

        [MenuItem("Tools/Unity AI Workspace/Diagnostics/Build Shared Project Index", false, 920)]
        private static void BuildMenu()
        {
            try
            {
                var index = Build();
                Save(index);
                Debug.Log("[Unity AI Workspace] Shared Project Index created: " +
                    index.indexedCount + "/" + index.totalCandidates + " assets, " +
                    (index.truncated ? "PARTIAL" : "COMPLETE for selected asset types") +
                    ". Project-specific knowledge stored outside Assets; no gameplay verified.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[Unity AI Workspace] Shared Project Index: " +
                    ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
