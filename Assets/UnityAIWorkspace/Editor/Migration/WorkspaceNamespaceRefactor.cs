using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // Second, explicitly confirmed migration phase. Never triggered on assembly load.
    internal static class WorkspaceNamespaceRefactor
    {
        private const string OldNamespace = "AIPlaytester.Editor";
        private const string NewNamespace = "UnityAIWorkspace.Editor";
        private const string EditorRoot = "Assets/UnityAIWorkspace/Editor";
        private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(false);
        private static string BackupRoot => Path.Combine(WorkspaceStoragePaths.DataRoot,
            "Migrations", "EditorNamespaceBackup.v1");
        private static string ReportPath => Path.Combine(
            WorkspaceStoragePaths.DataRoot, "Migrations", "editor-namespace.v1.json");

        [Serializable]
        private sealed class Record
        {
            public string assetPath;
            public string sourceHash;
        }
        [Serializable]
        private sealed class Report
        {
            public string utc;
            public string state;
            public string detail;
            public List<Record> files = new List<Record>();
        }

        internal static void Execute()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                WorkspaceAgentTurnRunner.Busy || WorkspaceTaskSessionRunner.Busy ||
                WorkspaceCodexPlanningHost.Busy)
                throw new InvalidOperationException("Stop Agent turns and enter idle Edit Mode.");

            if (File.Exists(ReportPath))
            {
                var previous = JsonUtility.FromJson<Report>(File.ReadAllText(ReportPath));
                if (previous == null || previous.state == "in-progress" ||
                    previous.state == "requires-review")
                    throw new InvalidOperationException(
                        "Previous namespace refactor needs manual reconciliation.");
            }
            var sources = AssetDatabase.FindAssets("t:MonoScript", new[] { EditorRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(x => x.StartsWith(EditorRoot + "/", StringComparison.Ordinal) &&
                    x.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
            if (sources.Length == 0)
                throw new InvalidDataException("Workspace Editor C# source list is empty.");

            var changes = new List<KeyValuePair<string, byte[]>>();
            var unchanged = 0;
            foreach (var path in sources)
            {
                var full = PhysicalPath(path);
                var info = new FileInfo(full);
                if (!info.Exists || info.Length > 262144 ||
                    (info.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Invalid C# source: " + path);
                var bytes = File.ReadAllBytes(full);
                var bom = HasBom(bytes);
                var text = Encoding.UTF8.GetString(bytes, bom ? 3 : 0,
                    bytes.Length - (bom ? 3 : 0));
                if (text.Contains("namespace " + NewNamespace) &&
                    text.Contains("namespace " + OldNamespace))
                    throw new InvalidDataException("Mixed namespace source: " + path);
                if (!text.Contains("namespace " + OldNamespace))
                {
                    unchanged++;
                    continue;
                }
                var changed = text.Replace("namespace " + OldNamespace,
                    "namespace " + NewNamespace)
                    .Replace("using " + OldNamespace + ";", "using " + NewNamespace + ";");
                var content = Utf8WithoutBom.GetBytes(changed);
                if (bom) content = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(content).ToArray();
                changes.Add(new KeyValuePair<string, byte[]>(path, content));
            }
            if (changes.Count == 0)
            {
                Debug.Log("[Unity AI Workspace] Editor namespace already normalized; no changes.");
                return;
            }
            if (changes.Count + unchanged != sources.Length)
                throw new InvalidOperationException("Incomplete source inventory.");

            // Do not rename while an external project script still references old types.
            var externalHits = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    WorkspaceStoragePaths.IsWorkspaceAsset(path)) continue;
                var full = PhysicalPath(path);
                var info = new FileInfo(full);
                if (!info.Exists || info.Length > 262144) continue;
                if (File.ReadAllText(full).Contains(OldNamespace))
                    externalHits.Add(path);
            }
            if (externalHits.Count != 0)
                throw new InvalidOperationException("External namespace references must be " +
                    "migrated together: " + string.Join(", ", externalHits.Take(10).ToArray()));

            if (!EditorUtility.DisplayDialog("Normalize Unity AI Workspace namespace",
                "Convert " + changes.Count + " Editor C# files from " + OldNamespace +
                " to " + NewNamespace + "? A complete source backup is written " +
                "outside Assets. Unity will recompile scripts. No gameplay files change.",
                "Normalize namespace", "Cancel")) return;

            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"),
                state = "in-progress", detail = "Source backups pending."
            };
            if (Directory.Exists(BackupRoot))
                throw new IOException("Backup directory already exists; inspect before re-running.");
            foreach (var change in changes)
            {
                var source = PhysicalPath(change.Key);
                var relative = change.Key.Substring(EditorRoot.Length + 1);
                var backup = Path.Combine(BackupRoot,
                    relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(source, backup);
                report.files.Add(new Record { assetPath = change.Key,
                    sourceHash = Hash(File.ReadAllBytes(source)) });
            }
            WriteReport(report);

            var written = new List<string>();
            var editing = false;
            try
            {
                AssetDatabase.StartAssetEditing();
                editing = true;
                try
                {
                    foreach (var change in changes)
                    {
                        File.WriteAllBytes(PhysicalPath(change.Key), change.Value);
                        written.Add(change.Key);
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                    editing = false;
                }
                report.state = "source-updated";
                report.detail = changes.Count +
                    " Editor sources renamed; compilation and runtime UI not yet verified.";
                WriteReport(report);
                AssetDatabase.Refresh();
                Debug.Log("[Unity AI Workspace] Namespace source update finished: " +
                    changes.Count + " files. Verify compilation and Console.");
            }
            catch (Exception ex)
            {
                if (editing) AssetDatabase.StopAssetEditing();
                var problems = new List<string>();
                foreach (var file in written.AsEnumerable().Reverse())
                {
                    try
                    {
                        var backup = Path.Combine(BackupRoot,
                            file.Substring(EditorRoot.Length + 1)
                                .Replace('/', Path.DirectorySeparatorChar));
                        File.Copy(backup, PhysicalPath(file), true);
                    }
                    catch (Exception backupError)
                    {
                        problems.Add(file + ": " + backupError.Message);
                    }
                }
                report.state = problems.Count == 0 ? "rolled-back" : "requires-review";
                report.detail = ex.Message + (problems.Count == 0 ?
                    " Original source bytes restored." :
                    " Recovery failed: " + string.Join("; ", problems));
                WriteReport(report);
                AssetDatabase.Refresh();
                Debug.LogError("[Unity AI Workspace] Namespace update failed: " + report.detail);
            }
        }

        private static bool HasBom(byte[] bytes) =>
            bytes.Length >= 3 && bytes[0] == 0xEF &&
            bytes[1] == 0xBB && bytes[2] == 0xBF;

        private static string PhysicalPath(string assetPath) =>
            Path.Combine(WorkspaceStoragePaths.ProjectRoot,
                assetPath.Replace('/', Path.DirectorySeparatorChar));

        private static string Hash(byte[] source)
        {
            using (var digest = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(digest.ComputeHash(source))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static void WriteReport(Report report) =>
            WorkspaceStoragePaths.WriteAtomic(ReportPath, JsonUtility.ToJson(report, true));
    }
}
