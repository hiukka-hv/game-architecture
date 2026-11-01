using System;
using System.Collections.Generic;
using UnityEditor;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceBuildSettingsReadTool
    {
        private const int PageSize = 60;

        internal static WorkspaceSessionHostTool Create() =>
            new WorkspaceSessionHostTool(new WorkspaceAgentDynamicTool(
                "workspace_read_build_scenes",
                "Read ordered EditorBuildSettings.scenes entries, enabled flags and GUIDs. " +
                "This is the shared scene list; active Build Profile overrides are NOT inspected. " +
                "Use nextOffset for additional pages. Does not change settings or build the game.",
                "{\"type\":\"object\",\"properties\":{\"offset\":{\"type\":\"integer\",\"minimum\":0}}," +
                "\"additionalProperties\":false}"),
                new WorkspaceToolCapability("workspace_read_build_scenes",
                    WorkspaceCapabilityIds.UnityBuildSettingsRead, WorkspaceToolRisk.ReadOnly), Read);

        private static string Read(string json)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                throw new InvalidOperationException("Build settings reading requires idle Edit Mode.");
            }
            var args = PlaytesterJson.Parse(json) as Dictionary<string, object>;
            if (args == null || args.Count > 1 || args.Count == 1 && !args.ContainsKey("offset"))
            {
                throw new ArgumentException("Only an optional nonnegative integer offset is supported.");
            }
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            int offset = 0;
            if (args.TryGetValue("offset", out var raw))
            {
                if (!(raw is long number) || number < 0 || number > scenes.Length)
                {
                    throw new ArgumentException("offset must be 0-" + scenes.Length + ".");
                }
                offset = (int)number;
            }
            var entries = new List<object>();
            int end = Math.Min(scenes.Length, offset + PageSize);
            for (int i = offset; i < end; i++)
            {
                entries.Add(PlaytesterJson.Map("index", i, "path", scenes[i].path,
                    "enabled", scenes[i].enabled, "guid", scenes[i].guid.ToString(),
                    "exists", !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(scenes[i].path))));
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map("source", "EditorBuildSettings.scenes",
                "buildProfileOverridesInspected", false, "totalScenes", scenes.Length,
                "scenes", entries, "truncated", end < scenes.Length,
                "nextOffset", end < scenes.Length ? (object)end : null,
                "evidenceKind", "Shared build scene settings; not a verified active-profile build entry point"));
        }
    }
}
