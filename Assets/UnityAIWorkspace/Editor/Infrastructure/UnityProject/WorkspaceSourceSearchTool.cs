using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Editor
{
    // Read-only, bounded literal source search. Never treat sampled absence as proof.
    internal static class WorkspaceSourceSearchTool
    {
        private const int DefaultFiles = 100;
        private const int MaxFiles = 180;
        private const int DefaultResults = 12;
        private const int MaxResults = 25;

        internal static WorkspaceSessionHostTool Create() =>
            new WorkspaceSessionHostTool(new WorkspaceAgentDynamicTool(
                "workspace_search_source",
                "Search literal text/symbol in a bounded sample of Unity C# source. Optional folder " +
                "narrows search; results state exact scan coverage, no behavioral verification.",
                "{\"type\":\"object\",\"properties\":{\"pattern\":{\"type\":\"string\"}," +
                "\"folder\":{\"type\":\"string\"},\"maxFiles\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":" + MaxFiles + ",\"default\":" + DefaultFiles + "}," +
                "\"maxResults\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":" + MaxResults + ",\"default\":" + DefaultResults + "}},\"required\":[\"pattern\"]," +
                "\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_search_source",
                    WorkspaceCapabilityIds.UnitySourceSearch, WorkspaceToolRisk.ReadOnly), Execute);

        private static string Execute(string json)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new ArgumentException("Requires idle Edit Mode.");
            var args = PlaytesterJson.Parse(json) as Dictionary<string, object>;
            if (args == null || args.Keys.Any(x => x != "pattern" &&
                x != "folder" && x != "maxFiles" && x != "maxResults"))
                throw new ArgumentException("Unknown or invalid arguments.");
            if (!args.TryGetValue("pattern", out var rawPattern) ||
                !(rawPattern is string pattern) || pattern.Length < 2 ||
                pattern.Length > 100 || pattern.Any(char.IsControl))
                throw new ArgumentException("Pattern must be printable literal text (2-100 chars).");
            var folder = "Assets";
            if (args.TryGetValue("folder", out var rawFolder))
            {
                if (!(rawFolder is string dir) || dir.Length > 900 ||
                    !(dir == "Assets" || dir.StartsWith("Assets/", StringComparison.Ordinal)) ||
                    dir.Contains("\\") || dir.Contains("//") ||
                    dir.Split('/').Any(x => x == "." || x == "..") ||
                    WorkspaceStoragePaths.IsWorkspaceAsset(dir) ||
                    !AssetDatabase.IsValidFolder(dir))
                    throw new ArgumentException("Folder must be an existing game Assets folder.");
                folder = dir;
            }
            var maxFiles = Number(args, "maxFiles", DefaultFiles, 1, MaxFiles);
            var maxResults = Number(args, "maxResults", DefaultResults, 1, MaxResults);
            var candidates = AssetDatabase.FindAssets("t:MonoScript", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(x => x.StartsWith("Assets/", StringComparison.Ordinal) &&
                    x.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
                    !WorkspaceStoragePaths.IsWorkspaceAsset(x))
                .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
            var count = Math.Min(maxFiles, candidates.Length);
            var inspected = 0;
            var matched = 0;
            var results = new List<object>();
            for (var i = 0; i < count; i++)
            {
                var index = count == candidates.Length ? i :
                    (int)Math.Floor((double)i * candidates.Length / count);
                var path = candidates[index];
                try
                {
                    var physical = WorkspaceProjectReadTools.PhysicalSource(path);
                    var info = new FileInfo(physical);
                    if (!info.Exists || info.Length > 262144 ||
                        (info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var lines = File.ReadAllLines(physical);
                    inspected++;
                    var match = Array.FindIndex(lines,
                        line => line.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (match < 0) continue;
                    matched++;
                    if (results.Count >= maxResults) continue;
                    var preview = lines[match].Trim();
                    if (preview.Length > 240) preview = preview.Substring(0, 240);
                    results.Add(PlaytesterJson.Map("path", path,
                        "guid", AssetDatabase.AssetPathToGUID(path),
                        "line", match + 1, "preview", preview));
                }
                catch (IOException) { /* inaccessible source is excluded from coverage */ }
                catch (UnauthorizedAccessException) { /* never widen permissions */ }
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "pattern", pattern, "folder", folder, "totalCandidates", candidates.Length,
                "sampled", count, "inspected", inspected, "matchedInSample", matched,
                "matches", results.ToArray(),
                "truncated", count < candidates.Length || inspected < count ||
                    matched > results.Count,
                "evidenceKind", "Bounded C# literal sample; no match is not proof of absence"));
        }

        private static int Number(Dictionary<string, object> args, string key,
            int fallback, int min, int max)
        {
            if (!args.TryGetValue(key, out var raw)) return fallback;
            if (!(raw is long value) || value < min || value > max)
                throw new ArgumentException(key + " must be an integer from " + min + " to " + max +
                    " inclusive; omit it to use " + fallback + ".");
            return (int)value;
        }
    }
}
