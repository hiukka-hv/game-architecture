using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Editor
{
    // Read-only observations for approved Tasks; no arbitrary file paths or project mutations.
    internal static class WorkspaceProjectReadTools
    {
        private const int DefaultResults = 12;
        private const int MaxResults = 30;
        private const int DefaultLines = 90;
        private const int MaxLines = 140;
        private const int MaxStartLine = 50000;

        internal static IEnumerable<WorkspaceSessionHostTool> Create()
        {
            yield return new WorkspaceSessionHostTool(
                new WorkspaceAgentDynamicTool("workspace_find_assets",
                    "Find relevant Unity assets by name; returns bounded exact paths and GUIDs. " +
                    "Use 1-8 simple name terms, not Unity filters such as t:Scene. " +
                    "Metadata only, not proof of gameplay behavior.",
                    "{\"type\":\"object\",\"properties\":{\"query\":{\"type\":\"string\"}," +
                    "\"maxResults\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":" + MaxResults + ",\"default\":" + DefaultResults + "}},\"required\":[\"query\"]," +
                    "\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_find_assets",
                    WorkspaceCapabilityIds.UnityAssetSearch, WorkspaceToolRisk.ReadOnly), FindAssets);
            yield return new WorkspaceSessionHostTool(
                new WorkspaceAgentDynamicTool("workspace_read_source",
                    "Read bounded numbered lines of an existing Unity game C# file at exact Assets path. " +
                    "Use workspace_find_assets to discover source paths. Read subsequent pages with startLine. " +
                    "Read-only.",
                    "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}," +
                    "\"startLine\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":" + MaxStartLine + ",\"default\":1},\"maxLines\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":" + MaxLines + ",\"default\":" + DefaultLines + "}}," +
                    "\"required\":[\"path\"],\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_read_source",
                    WorkspaceCapabilityIds.UnitySourceRead, WorkspaceToolRisk.ReadOnly), ReadSource);
            yield return new WorkspaceSessionHostTool(
                new WorkspaceAgentDynamicTool("workspace_inspect_dependencies",
                    "Inspect direct Unity AssetDatabase dependencies, GUIDs, type and dependency hash " +
                    "for an exact asset path. Does not verify runtime behavior.",
                    "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}}," +
                    "\"required\":[\"path\"],\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_inspect_dependencies",
                    WorkspaceCapabilityIds.UnityAssetDependencies, WorkspaceToolRisk.ReadOnly), InspectDependencies);
        }

        private static string FindAssets(string json)
        {
            EnsureIdle();
            var args = Parse(json, "query", "maxResults");
            var query = StringArg(args, "query", 100).Trim();
            var tokens = query.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 1 || tokens.Length > 8 ||
                tokens.Any(t => t.Length < 2 || t.Length > 48 ||
                    t.Any(c => !char.IsLetterOrDigit(c) && c != '_' && c != '-')))
                throw new ArgumentException("Query requires 1-8 simple name terms (letters/digits/underscore/hyphen), " +
                    "2-48 characters each. Use Scene instead of t:Scene; omit Unity filter expressions.");
            var limit = IntArg(args, "maxResults", DefaultResults, 1, MaxResults);
            var scores = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var term in tokens)
            {
                foreach (var guid in AssetDatabase.FindAssets(term, new[] { "Assets" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!AllowedAsset(path) || AssetDatabase.IsValidFolder(path) ||
                        !new[] { ".cs", ".prefab", ".asset", ".unity" }
                        .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)) continue;
                    var name = Path.GetFileNameWithoutExtension(path);
                    var score = string.Equals(name, term, StringComparison.OrdinalIgnoreCase) ? 10 :
                        name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ? 5 :
                        path.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
                    if (score > 0)
                        scores[path] = (scores.TryGetValue(path, out var old) ? old : 0) + score;
                }
            }
            var matches = scores.OrderByDescending(x => x.Value)
                .ThenBy(x => x.Key, StringComparer.Ordinal)
                .Take(limit)
                .Select(x => PlaytesterJson.Map("path", x.Key,
                    "guid", AssetDatabase.AssetPathToGUID(x.Key),
                    "extension", Path.GetExtension(x.Key), "score", x.Value)).ToArray();
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "query", query, "candidateCount", scores.Count, "assets", matches,
                "truncated", scores.Count > matches.Length,
                "evidenceKind", "Bounded AssetDatabase filename/path search"));
        }

        private static string ReadSource(string json)
        {
            EnsureIdle();
            var args = Parse(json, "path", "startLine", "maxLines");
            var path = CanonicalPath(StringArg(args, "path", 900));
            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Only .cs source files are supported.");
            var first = IntArg(args, "startLine", 1, 1, MaxStartLine);
            var count = IntArg(args, "maxLines", DefaultLines, 1, MaxLines);
            var physical = PhysicalSource(path);
            var info = new FileInfo(physical);
            if (!info.Exists || info.Length > 262144 ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Source missing, linked or larger than read budget.");
            var source = File.ReadAllText(physical);
            var lines = source.Split('\n');
            if (first > lines.Length) throw new ArgumentException("Start line beyond source length.");
            var excerpt = new StringBuilder();
            var last = first - 1;
            for (var i = first - 1; i < Math.Min(lines.Length, first + count - 1); i++)
            {
                var line = (i + 1) + ": " + lines[i].TrimEnd('\r') + "\n";
                if (excerpt.Length + line.Length > 13000) break;
                excerpt.Append(line);
                last = i + 1;
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "path", path, "guid", AssetDatabase.AssetPathToGUID(path),
                "sourceHash", WorkspaceSessionToolGateway.Hash(source),
                "totalLines", lines.Length, "startLine", first, "lastLine", last,
                "truncated", last < lines.Length, "source", excerpt.ToString(),
                "evidenceKind", "Bounded source excerpt; runtime behavior not verified"));
        }

        private static string InspectDependencies(string json)
        {
            EnsureIdle();
            var args = Parse(json, "path");
            var path = CanonicalPath(StringArg(args, "path", 900));
            var all = AssetDatabase.GetDependencies(path, false)
                .Where(AllowedAsset).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var included = all.Take(32).Select(p => PlaytesterJson.Map(
                "path", p, "guid", AssetDatabase.AssetPathToGUID(p))).ToArray();
            var type = AssetDatabase.GetMainAssetTypeAtPath(path);
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "path", path, "guid", AssetDatabase.AssetPathToGUID(path),
                "assetType", type == null ? "Unknown" : type.FullName,
                "dependencyHash", AssetDatabase.GetAssetDependencyHash(path).ToString(),
                "dependencies", included, "totalDependencies", all.Length,
                "truncated", all.Length > included.Length,
                "evidenceKind", "Serialized Unity dependencies, not behavior"));
        }

        private static Dictionary<string, object> Parse(string json, params string[] fields)
        {
            var args = PlaytesterJson.Parse(json) as Dictionary<string, object>;
            if (args == null || args.Keys.Any(x => !fields.Contains(x, StringComparer.Ordinal)))
                throw new ArgumentException("Invalid or unexpected Tool arguments.");
            return args;
        }

        private static string StringArg(Dictionary<string, object> args, string name, int max)
        {
            if (!args.TryGetValue(name, out var raw) || !(raw is string s) ||
                string.IsNullOrWhiteSpace(s) || s.Length > max || s.Any(char.IsControl))
                throw new ArgumentException("Invalid " + name + ".");
            return s;
        }

        private static int IntArg(Dictionary<string, object> args, string name,
            int fallback, int min, int max)
        {
            if (!args.TryGetValue(name, out var raw)) return fallback;
            if (!(raw is long value) || value < min || value > max)
                throw new ArgumentException(name + " must be an integer from " + min + " to " + max +
                    " inclusive; omit it to use " + fallback + ".");
            return (int)value;
        }

        private static bool AllowedAsset(string path) =>
            !string.IsNullOrWhiteSpace(path) &&
            path.StartsWith("Assets/", StringComparison.Ordinal) &&
            !WorkspaceStoragePaths.IsWorkspaceAsset(path) &&
            path.IndexOf('\\') < 0 && !path.Contains("//") &&
            path.Split('/').All(p => p != "." && p != "..");

        internal static string CanonicalPath(string path)
        {
            if (!AllowedAsset(path))
                throw new ArgumentException("Path outside game assets.");
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid) ||
                AssetDatabase.IsValidFolder(path) ||
                !string.Equals(AssetDatabase.GUIDToAssetPath(guid), path, StringComparison.Ordinal))
                throw new ArgumentException("Exact existing AssetDatabase path is required.");
            return path;
        }

        internal static string PhysicalSource(string path)
        {
            var root = WorkspaceStoragePaths.ProjectRoot;
            var physical = Path.GetFullPath(Path.Combine(root,
                path.Replace('/', Path.DirectorySeparatorChar)));
            var prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!physical.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Source escaped project root.");
            for (var dir = Path.GetDirectoryName(physical);
                !string.IsNullOrEmpty(dir) && dir.Length >= prefix.Length;
                dir = Path.GetDirectoryName(dir))
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    throw new ArgumentException("Linked directory not permitted.");
            }
            return physical;
        }

        private static void EnsureIdle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Reading requires idle Unity Edit Mode.");
        }
    }
}
