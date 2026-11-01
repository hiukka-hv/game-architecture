using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // Explicit one-time GUID-preserving source relocation. No automatic execution on load.
    internal static class WorkspaceImplementationMigration
    {
        private const string ManifestPath =
            WorkspaceStoragePaths.AssetRoot + "/Documentation/ImplementationRelocation.v1.json";
        private const string EditorPrefix = WorkspaceStoragePaths.AssetRoot + "/Editor/";
        private static string ReportPath => Path.Combine(
            WorkspaceStoragePaths.DataRoot, "Migrations", "implementation-relocation.v1.json");

        [Serializable]
        private sealed class Entry
        {
            public string source;
            public string destination;
        }

        [Serializable]
        private sealed class Manifest
        {
            public int version;
            public List<Entry> entries;
        }

        [Serializable]
        private sealed class MoveRecord
        {
            public string source;
            public string destination;
            public string guid;
            public bool alreadyMoved;
        }

        [Serializable]
        private sealed class Report
        {
            public string utc;
            public string state;
            public string detail;
            public List<MoveRecord> entries = new List<MoveRecord>();
        }

        [MenuItem("Tools/Unity AI Workspace/Migration/Review Implementation Structure", false, 940)]
        private static void Review()
        {
            try
            {
                var records = Preflight();
                var completed = records.Count(x => x.alreadyMoved);
                if (completed == records.Count)
                    AuditExternalNamespaceReferences();
                Debug.Log("[Unity AI Workspace] Migration preflight verified " +
                    records.Count + " exact file GUIDs; already moved=" + completed +
                    ", remaining=" + (records.Count - completed) +
                    ". No files changed by Review.");
                EditorUtility.DisplayDialog("Unity AI Workspace",
                    "Verified " + records.Count + " files and GUIDs. " +
                    "Already moved: " + completed + ", remaining: " +
                    (records.Count - completed) +
                    ". Review report and apply to continue.", "OK");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Unity AI Workspace] Relocation review blocked: " + ex.Message);
                EditorUtility.DisplayDialog("Relocation blocked", ex.Message, "OK");
            }
        }

        [MenuItem("Tools/Unity AI Workspace/Migration/Apply Implementation Structure", false, 941)]
        private static void Apply()
        {
            List<MoveRecord> all;
            try { all = Preflight(); }
            catch (Exception ex)
            {
                Debug.LogError("[Unity AI Workspace] Migration preflight failed: " + ex.Message);
                EditorUtility.DisplayDialog("Relocation blocked", ex.Message, "OK");
                return;
            }

            var pending = all.Where(x => !x.alreadyMoved).ToList();
            if (pending.Count == 0)
            {
                // Phase 2: no asset moves; only normalize the now-relocated Editor namespace.
                try { WorkspaceNamespaceRefactor.Execute(); }
                catch (Exception ex)
                {
                    Debug.LogError("[Unity AI Workspace] Namespace refactor preflight: " + ex.Message);
                    EditorUtility.DisplayDialog("Namespace refactor blocked", ex.Message, "OK");
                }
                return;
            }
            if (pending.Count > 0 && !EditorUtility.DisplayDialog(
                "Apply Unity AI Workspace structure",
                "GUIDs verified for " + all.Count + " files; " + pending.Count +
                " remain. Move them with AssetDatabase.MoveAsset? " +
                "Unity may reload scripts and disconnect Agent sessions.",
                "Move files", "Cancel")) return;

            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"),
                state = "in-progress", detail = "Move/reconciliation started; completion not verified.",
                entries = all
            };
            WriteReport(report);

            var newlyMoved = new List<MoveRecord>();
            var editing = false;
            try
            {
                foreach (var item in pending) EnsureFolders(item.destination);

                // Unity can defer AssetDatabase GUID/path updates until StopAssetEditing.
                // Never verify or attempt rollback while StartAssetEditing is active.
                if (pending.Count > 0)
                {
                    AssetDatabase.StartAssetEditing();
                    editing = true;
                    try
                    {
                        foreach (var item in pending)
                        {
                            var error = AssetDatabase.MoveAsset(item.source, item.destination);
                            if (!string.IsNullOrEmpty(error))
                                throw new IOException("Move failed: " + item.source + ": " + error);
                            newlyMoved.Add(item);
                        }
                    }
                    finally
                    {
                        AssetDatabase.StopAssetEditing();
                        editing = false;
                    }
                }

                AssetDatabase.Refresh();
                foreach (var item in all)
                {
                    var guid = AssetDatabase.AssetPathToGUID(item.destination);
                    if (!string.Equals(guid, item.guid, StringComparison.Ordinal) ||
                        !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(item.source)))
                        throw new IOException("Post-import GUID or path mismatch: " + item.destination);
                }

                report.state = "applied";
                report.detail = "All " + all.Count + " files relocated with original GUIDs.";
                WriteReport(report);
                Debug.Log("[Unity AI Workspace] Implementation relocation PASS: " +
                    all.Count + " GUIDs verified; migration report applied.");
            }
            catch (Exception ex)
            {
                if (editing)
                {
                    // Rollback is never attempted against a deferred asset database.
                    AssetDatabase.StopAssetEditing();
                    editing = false;
                }
                AssetDatabase.Refresh();
                var rollbackIssues = new List<string>();
                foreach (var item in newlyMoved.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (AssetDatabase.AssetPathToGUID(item.destination) != item.guid)
                            throw new IOException("Destination GUID mismatch; move not safe");
                        var error = AssetDatabase.MoveAsset(item.destination, item.source);
                        if (!string.IsNullOrEmpty(error)) throw new IOException(error);
                    }
                    catch (Exception failure)
                    {
                        rollbackIssues.Add(item.source + ": " + failure.Message);
                    }
                }
                AssetDatabase.Refresh();
                report.state = "requires-review";
                report.detail = ex.Message + (rollbackIssues.Count == 0 ?
                    " Newly moved files rolled back; pre-existing moves preserved." :
                    " Unresolved rollback: " + string.Join("; ", rollbackIssues));
                WriteReport(report);
                Debug.LogError("[Unity AI Workspace] Implementation relocation blocked: " +
                    report.detail);
                EditorUtility.DisplayDialog("Relocation needs review", report.detail, "OK");
            }
        }

        private static List<MoveRecord> Preflight()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Unity must be idle in Edit Mode.");
            if (WorkspaceAgentTurnRunner.Busy || WorkspaceTaskSessionRunner.Busy ||
                WorkspaceCodexPlanningHost.Busy)
                throw new InvalidOperationException("Stop active Agent turns before relocating files.");

            Report previous = null;
            if (File.Exists(ReportPath))
            {
                previous = JsonUtility.FromJson<Report>(File.ReadAllText(ReportPath));
                if (previous == null || previous.entries == null)
                    throw new InvalidDataException("Invalid previous report; preserve it for review.");
            }

            var path = Path.Combine(WorkspaceStoragePaths.ProjectRoot,
                ManifestPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) throw new FileNotFoundException("Relocation manifest missing.");
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
            if (manifest == null || manifest.version != 1 ||
                manifest.entries == null || manifest.entries.Count != 80)
                throw new InvalidDataException("Unexpected relocation manifest version or file count.");

            if (previous != null && previous.entries.Count != manifest.entries.Count)
                throw new InvalidDataException("Prior report and manifest entry counts disagree.");

            var sources = new HashSet<string>(StringComparer.Ordinal);
            var targets = new HashSet<string>(StringComparer.Ordinal);
            var records = new List<MoveRecord>();
            foreach (var item in manifest.entries)
            {
                if (item == null || !ValidPath(item.source) || !ValidPath(item.destination) ||
                    item.source == item.destination ||
                    item.source.Substring(EditorPrefix.Length).Contains("/") ||
                    Path.GetExtension(item.source) != Path.GetExtension(item.destination) ||
                    !sources.Add(item.source) || !targets.Add(item.destination))
                    throw new InvalidDataException("Invalid, duplicate or unsafe relocation mapping.");

                var sourceGuid = AssetDatabase.AssetPathToGUID(item.source);
                var targetGuid = AssetDatabase.AssetPathToGUID(item.destination);
                if (string.IsNullOrEmpty(sourceGuid) == string.IsNullOrEmpty(targetGuid))
                    throw new InvalidDataException("Missing or conflicting source/target: " + item.source);

                var guid = string.IsNullOrEmpty(sourceGuid) ? targetGuid : sourceGuid;
                if (previous != null)
                {
                    var old = previous.entries.FirstOrDefault(x =>
                        x.source == item.source && x.destination == item.destination);
                    if (old == null || !string.Equals(old.guid, guid, StringComparison.Ordinal))
                        throw new InvalidDataException(
                            "Path/GUID disagrees with migration journal: " + item.source);
                }

                records.Add(new MoveRecord
                {
                    source = item.source,
                    destination = item.destination,
                    guid = guid,
                    alreadyMoved = string.IsNullOrEmpty(sourceGuid)
                });
            }
            return records;
        }

        // Scans references outside the Workspace before renaming the legacy namespace.
        // This is read-only, bounded by AssetDatabase and each file's size.
        private static void AuditExternalNamespaceReferences()
        {
            var references = new List<string>();
            var inspected = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    WorkspaceStoragePaths.IsWorkspaceAsset(path)) continue;
                var physical = Path.Combine(WorkspaceStoragePaths.ProjectRoot,
                    path.Replace('/', Path.DirectorySeparatorChar));
                try
                {
                    var info = new FileInfo(physical);
                    if (!info.Exists || info.Length > 262144) continue;
                    var content = File.ReadAllText(physical);
                    inspected++;
                    if (content.Contains("AIPlaytester.Editor") ||
                        content.Contains("Assets/UnityAIWorkspace/Editor/"))
                        references.Add(path);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Unity AI Workspace] Namespace audit skipped " +
                        path + ": " + ex.GetType().Name);
                }
            }
            Debug.Log("[Unity AI Workspace] External namespace/path audit: inspected " +
                inspected + " C# sources, found " + references.Count +
                " potential cross-boundary references. " +
                (references.Count == 0 ? "No direct legacy namespace or Editor path strings found." :
                 "Review: " + string.Join("; ", references.Take(30).ToArray()) +
                 (references.Count > 30 ? " (truncated)" : "")));
        }

        private static bool ValidPath(string path)
        {
            if (string.IsNullOrEmpty(path) ||
                !path.StartsWith(EditorPrefix, StringComparison.Ordinal) ||
                path.Contains("\\") || path.Contains("//") ||
                path.Split('/').Any(part => part == "." || part == "..")) return false;
            var extension = Path.GetExtension(path);
            return extension == ".cs" || extension == ".uss";
        }

        private static void EnsureFolders(string path)
        {
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent))
                throw new InvalidDataException("Destination has no parent.");
            var parts = parent.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(current, parts[i])))
                        throw new IOException("Could not create folder: " + next);
                }
                current = next;
            }
        }

        private static void WriteReport(Report report) =>
            WorkspaceStoragePaths.WriteAtomic(ReportPath, JsonUtility.ToJson(report, true));
    }
}
