using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // Current Workspace paths; no legacy storage migration or fallback.
    internal static class WorkspaceStoragePaths
    {
        internal const string AssetRoot = "Assets/UnityAIWorkspace";
        internal const string WorkspaceAssetPrefix = AssetRoot + "/";
        internal static string EditorStyleAssetPath
        {
            get
            {
                const string relocated = AssetRoot +
                    "/Editor/Presentation/Styles/WorkspaceModernTheme.uss";
                var file = Path.Combine(ProjectRoot, relocated.Replace('/',
                    Path.DirectorySeparatorChar));
                return File.Exists(file) ? relocated :
                    AssetRoot + "/Editor/WorkspaceModernTheme.uss";
            }
        }

        internal static string BundledSkillsRoot =>
            Path.Combine(Application.dataPath, "UnityAIWorkspace", "Skills", "Shared");

        internal static bool IsWorkspaceAsset(string assetPath) =>
            !string.IsNullOrEmpty(assetPath) &&
            (string.Equals(assetPath, AssetRoot, StringComparison.Ordinal) ||
             assetPath.StartsWith(WorkspaceAssetPrefix, StringComparison.Ordinal));

        internal static string ProjectRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        internal static string DataRoot =>
            Path.Combine(ProjectRoot, "UnityAIWorkspaceData");

        internal static string KnowledgeRoot =>
            Path.Combine(DataRoot, "ProjectKnowledge");

        internal static string TasksRoot =>
            Path.Combine(DataRoot, "Tasks");

        internal static string TaskSessionsRoot =>
            Path.Combine(TasksRoot, "Sessions");

        internal static string ChatHistoryPath =>
            Path.Combine(DataRoot, "Chat", "conversations.v1.json");

        // Important: the runtime MCP exchange protocol still advertises paths
        // under Assets. Do not relocate it without migrating protocol clients.
        internal static string RuntimeExchangePath =>
            Path.Combine(Application.dataPath, "UnityAIWorkspace", "Exchange");

        // Legacy export is still consumed under Assets; do not move without migrating readers.
        internal static string GeneratedRoot =>
            Path.Combine(Application.dataPath, "UnityAIWorkspace", "Generated");

        // Shared atomic JSON/text persistence for MCP and Editor inspections.
        // Uses the same replacement semantics as the previous Test-only helper.
        internal static void WriteAtomic(string path, string contents)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            File.WriteAllText(temp, contents, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }

    }
}
