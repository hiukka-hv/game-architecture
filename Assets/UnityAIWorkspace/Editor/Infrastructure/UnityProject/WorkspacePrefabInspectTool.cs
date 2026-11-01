using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Editor
{
    // Read-only prefab tree and component inspection; never open or modify a scene.
    internal static class WorkspacePrefabInspectTool
    {
        internal static WorkspaceSessionHostTool Create() =>
            new WorkspaceSessionHostTool(new WorkspaceAgentDynamicTool(
                "workspace_inspect_prefab",
                "Inspect a Unity prefab's bounded transform tree, components and variant parent. " +
                "Use the exact prefab path returned by asset search. No serialized field edits or gameplay claims.",
                "{\"type\":\"object\",\"properties\":{\"path\":{\"type\":\"string\"}," +
                "\"maxObjects\":{\"type\":\"integer\"}},\"required\":[\"path\"]," +
                "\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_inspect_prefab",
                    WorkspaceCapabilityIds.UnityPrefabInspect, WorkspaceToolRisk.ReadOnly), Inspect);

        private static string Inspect(string json)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new ArgumentException("Prefab inspection requires idle Edit Mode.");
            var args = PlaytesterJson.Parse(json) as Dictionary<string, object>;
            if (args == null || args.Keys.Any(x => x != "path" && x != "maxObjects") ||
                !args.TryGetValue("path", out var raw) || !(raw is string requested) ||
                !requested.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Exact prefab path is required.");
            var limit = 48;
            if (args.TryGetValue("maxObjects", out var size))
            {
                if (!(size is long number) || number < 1 || number > 80)
                    throw new ArgumentException("maxObjects must be between 1 and 80.");
                limit = (int)number;
            }
            var path = WorkspaceProjectReadTools.CanonicalPath(requested);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                throw new ArgumentException("Prefab could not be loaded as GameObject.");
            var basePrefab = PrefabUtility.GetCorrespondingObjectFromSource(prefab);
            var basePath = basePrefab == null ? "" : AssetDatabase.GetAssetPath(basePrefab);
            var nodes = new List<object>();
            var queue = new Queue<Tuple<Transform, string>>();
            queue.Enqueue(Tuple.Create(prefab.transform, ""));
            while (queue.Count > 0 && nodes.Count < limit)
            {
                var entry = queue.Dequeue();
                var transform = entry.Item1;
                var objectPath = entry.Item2.Length == 0 ? transform.name :
                    entry.Item2 + "/" + transform.name;
                var components = transform.GetComponents<Component>();
                nodes.Add(PlaytesterJson.Map(
                    "path", objectPath.Length > 280 ? objectPath.Substring(0, 280) : objectPath,
                    "active", transform.gameObject.activeSelf,
                    "components", components.Take(10).Select(x =>
                        x == null ? "MissingScript" : x.GetType().FullName).ToArray(),
                    "componentCount", components.Length,
                    "componentsTruncated", components.Length > 10,
                    "childCount", transform.childCount));
                foreach (Transform child in transform)
                    queue.Enqueue(Tuple.Create(child, objectPath));
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map(
                "path", path, "guid", AssetDatabase.AssetPathToGUID(path),
                "dependencyHash", AssetDatabase.GetAssetDependencyHash(path).ToString(),
                "prefabType", PrefabUtility.GetPrefabAssetType(prefab).ToString(),
                "basePrefabPath", basePath == path ? "" : basePath,
                "objects", nodes.ToArray(), "truncated", queue.Count > 0,
                "evidenceKind", "Editor prefab structure only; no gameplay verification"));
        }
    }
}
