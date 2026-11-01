using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class WorkspaceInventoryAsset
    {
        public string guid, path, type, dependencyHash;
    }

    [Serializable]
    internal sealed class WorkspaceInventoryChange
    {
        public string kind, guid, path, previousPath, utc;
    }

    [Serializable]
    internal sealed class WorkspaceInventorySnapshot
    {
        public int schemaVersion = 1;
        public string projectId, revision, checkedUtc, coverage = "Complete AssetDatabase inventory; structure only, not gameplay proof.";
        public List<WorkspaceInventoryAsset> assets = new List<WorkspaceInventoryAsset>();
        public List<WorkspaceInventoryChange> changes = new List<WorkspaceInventoryChange>();
    }

    // Full, resumable Unity Editor asset inventory. A bounded number of asset
    // hashes are evaluated per Editor update. A scan commits only on completion.
    // This is a separate complete manifest, not a replacement for the older
    // representative asset-detail index or historical Test Ledger.
    [InitializeOnLoad]
    internal static class WorkspaceKnowledgeInventoryService
    {
        private const int BatchSize = 48;
        private const int MaxChanges = 300;
        private static string Excluded => WorkspaceStoragePaths.WorkspaceAssetPrefix;
        private static readonly List<TaskCompletionSource<bool>> Waiters =
            new List<TaskCompletionSource<bool>>();
        private static List<string> paths;
        private static List<WorkspaceInventoryAsset> pending;
        private static int position;
        private static bool rerun;
        private static bool deferredSync;
        private static readonly HashSet<string> DirtyPaths =
            new HashSet<string>(StringComparer.Ordinal);
        private static string error;
        private static WorkspaceInventorySnapshot cached;
        private static bool initialized;

        private static string Root => WorkspaceStoragePaths.KnowledgeRoot;
        private static string FilePath => Path.Combine(Root, "inventory-v1.json");
        private static string AutoSyncKey =>
            "UnityAIWorkspace." + WorkspaceProjectIdentity.ProjectId + ".Knowledge.AutoSync";

        internal static bool AutoSync
        {
            get => EditorPrefs.GetBool(AutoSyncKey, true);
            set
            {
                EditorPrefs.SetBool(AutoSyncKey, value);
                if (value) RequestSync();
            }
        }
        internal static bool Busy => paths != null;
        internal static int Processed => Busy ? position : 0;
        internal static int Total => Busy ? paths.Count : 0;
        internal static string Error => error;
        internal static WorkspaceInventorySnapshot Latest
        {
            get
            {
                if (!initialized)
                {
                    initialized = true;
                    cached = LoadSnapshot();
                }
                return cached;
            }
        }

        static WorkspaceKnowledgeInventoryService()
        {
            EditorApplication.delayCall += () =>
            {
                // Startup reconciliation catches changes missed during editor shutdown
                // (including branch switching and file deletions).
                if (AutoSync) RequestSync();
            };
        }

        internal static void RequestSync()
        {
            if (Busy) { rerun = true; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                // No heavy work or asset reads while importing or in Play Mode.
                // Explicit Sync Now must still run when Auto Sync is disabled.
                deferredSync = true;
                EditorApplication.delayCall -= RetryWhenIdle;
                EditorApplication.delayCall += RetryWhenIdle;
                return;
            }
            try
            {
                deferredSync = false;
                var all = AssetDatabase.GetAllAssetPaths();
                paths = all.Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !p.StartsWith(Excluded, StringComparison.Ordinal) &&
                    !AssetDatabase.IsValidFolder(p))
                    .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();
                pending = new List<WorkspaceInventoryAsset>(paths.Count);
                position = 0;
                error = null;
                rerun = false;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                EndScan(false);
            }
        }

        internal static void RequestAssetUpdates(IEnumerable<string> changedPaths)
        {
            if (!AutoSync || changedPaths == null) return;
            foreach (var path in changedPaths)
                if (!string.IsNullOrWhiteSpace(path) &&
                    path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !path.StartsWith(Excluded, StringComparison.Ordinal))
                    DirtyPaths.Add(path);
            if (DirtyPaths.Count == 0) return;
            EditorApplication.delayCall -= FlushAssetUpdates;
            EditorApplication.delayCall += FlushAssetUpdates;
        }

        private static void FlushAssetUpdates()
        {
            if (!AutoSync) { DirtyPaths.Clear(); return; }
            if (DirtyPaths.Count == 0) return;
            if (Busy)
            {
                // A concurrent full reconciliation already owns the manifest.
                rerun = true;
                DirtyPaths.Clear();
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall -= FlushAssetUpdates;
                EditorApplication.delayCall += FlushAssetUpdates;
                return;
            }
            var previous = Latest;
            if (previous == null || DirtyPaths.Count > 64)
            {
                DirtyPaths.Clear();
                RequestSync(); // Bulk imports use the bounded full-reconcile path.
                return;
            }
            try
            {
                var dirty = DirtyPaths.ToArray();
                DirtyPaths.Clear();
                var oldByGuid = previous.assets.ToDictionary(x => x.guid,
                    StringComparer.Ordinal);
                var oldByPath = previous.assets.ToDictionary(x => x.path,
                    StringComparer.Ordinal);
                var nextByGuid = new Dictionary<string, WorkspaceInventoryAsset>(
                    oldByGuid, StringComparer.Ordinal);

                // Remove every old path first so moves work regardless of the
                // ordering of imported and moved-from paths.
                foreach (var path in dirty)
                    if (oldByPath.TryGetValue(path, out var old))
                        nextByGuid.Remove(old.guid);
                foreach (var path in dirty)
                {
                    if (AssetDatabase.IsValidFolder(path)) continue;
                    var guid = AssetDatabase.AssetPathToGUID(path);
                    if (string.IsNullOrWhiteSpace(guid)) continue;
                    nextByGuid[guid] = new WorkspaceInventoryAsset
                    {
                        guid = guid, path = path,
                        type = Path.GetExtension(path).TrimStart('.').ToLowerInvariant(),
                        dependencyHash = AssetDatabase.GetAssetDependencyHash(path).ToString()
                    };
                }

                var snapshot = new WorkspaceInventorySnapshot
                {
                    projectId = WorkspaceProjectIdentity.ProjectId,
                    checkedUtc = DateTime.UtcNow.ToString("o"),
                    assets = nextByGuid.Values.OrderBy(x => x.guid,
                        StringComparer.Ordinal).ToList(),
                    changes = (previous.changes ?? new List<WorkspaceInventoryChange>())
                        .Skip(Math.Max(0, (previous.changes?.Count ?? 0) - MaxChanges))
                        .ToList()
                };
                foreach (var current in nextByGuid.Values)
                {
                    if (!oldByGuid.TryGetValue(current.guid, out var prior))
                        AddChange(snapshot, "Added", current.guid, current.path, "");
                    else if (current.path != prior.path)
                        AddChange(snapshot, "Moved", current.guid, current.path, prior.path);
                    else if (current.dependencyHash != prior.dependencyHash ||
                             current.type != prior.type)
                        AddChange(snapshot, "Modified", current.guid, current.path, "");
                }
                foreach (var old in oldByGuid.Values)
                    if (!nextByGuid.ContainsKey(old.guid))
                        AddChange(snapshot, "Deleted", old.guid, old.path, "");

                snapshot.revision = Fingerprint(snapshot);
                Save(snapshot);
                cached = snapshot;
                initialized = true;
            }
            catch (Exception ex)
            {
                // Never accept a partial/corrupt update; preserve the last
                // successful snapshot and retry a chunked full reconciliation.
                error = "Incremental update: " + ex.Message;
                RequestSync();
            }
        }

        private static void RetryWhenIdle()
        {
            if (!deferredSync && !AutoSync && Waiters.Count == 0) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RetryWhenIdle;
                return;
            }
            RequestSync();
        }

        internal static async Task EnsureReadyAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var waiter = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            Waiters.Add(waiter);
            // Register the waiter BEFORE requesting a scan: an immediate scan
            // failure must notify the Task rather than hang it indefinitely.
            if (!Busy) RequestSync();
            using (token.Register(() => waiter.TrySetCanceled()))
                await waiter.Task;
            token.ThrowIfCancellationRequested();
            if (Latest == null || !string.IsNullOrWhiteSpace(error))
                throw new InvalidOperationException("Project inventory not ready: " + error);
        }

        private static void Tick()
        {
            if (paths == null) { EditorApplication.update -= Tick; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            try
            {
                var end = Math.Min(paths.Count, position + BatchSize);
                for (; position < end; position++)
                {
                    var path = paths[position];
                    var guid = AssetDatabase.AssetPathToGUID(path);
                    if (string.IsNullOrWhiteSpace(guid)) continue;
                    var type = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
                    pending.Add(new WorkspaceInventoryAsset
                    {
                        guid = guid, path = path, type = type,
                        dependencyHash = AssetDatabase.GetAssetDependencyHash(path).ToString()
                    });
                }
                if (position == paths.Count)
                {
                    var old = Latest;
                    var next = new WorkspaceInventorySnapshot
                    {
                        projectId = WorkspaceProjectIdentity.ProjectId,
                        checkedUtc = DateTime.UtcNow.ToString("o"),
                        assets = pending
                    };
                    var previous = old?.assets?.ToDictionary(x => x.guid,
                        StringComparer.Ordinal) ??
                        new Dictionary<string, WorkspaceInventoryAsset>(StringComparer.Ordinal);
                    var now = next.assets.ToDictionary(x => x.guid, StringComparer.Ordinal);
                    if (old != null)
                    {
                        // Preserve bounded chronological change history rather
                        // than erasing changes on the next no-op synchronization.
                        if (old.changes != null)
                            next.changes.AddRange(old.changes.TakeLast(MaxChanges));
                        foreach (var item in now.Values)
                        {
                            if (!previous.TryGetValue(item.guid, out var prior))
                                AddChange(next, "Added", item.guid, item.path, "");
                            else if (prior.path != item.path)
                                AddChange(next, "Moved", item.guid, item.path, prior.path);
                            else if (prior.dependencyHash != item.dependencyHash ||
                                     prior.type != item.type)
                                AddChange(next, "Modified", item.guid, item.path, "");
                        }
                        foreach (var item in previous.Values)
                            if (!now.ContainsKey(item.guid))
                                AddChange(next, "Deleted", item.guid, item.path, "");
                    }
                    // First scan is a baseline, not N invented 'new' changes.
                    next.revision = Fingerprint(next);
                    Save(next);
                    cached = next;
                    initialized = true;
                    EndScan(true);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                EndScan(false);
            }
        }

        private static void AddChange(WorkspaceInventorySnapshot snapshot,
            string kind, string guid, string path, string prior)
        {
            if (snapshot.changes.Count >= MaxChanges)
                snapshot.changes.RemoveAt(0);
            snapshot.changes.Add(new WorkspaceInventoryChange
            {
                kind = kind, guid = guid, path = path,
                previousPath = prior, utc = snapshot.checkedUtc
            });
        }

        private static string Fingerprint(WorkspaceInventorySnapshot snapshot)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var sb = new StringBuilder("knowledge-inventory/v1\n")
                    .Append(snapshot.projectId).Append('\n');
                foreach (var asset in snapshot.assets.OrderBy(a => a.guid, StringComparer.Ordinal))
                    sb.Append(asset.guid).Append('|').Append(asset.path).Append('|')
                        .Append(asset.type).Append('|').Append(asset.dependencyHash).Append('\n');
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())))
                    .Replace("-", "").ToLowerInvariant();
            }
        }

        private static WorkspaceInventorySnapshot LoadSnapshot()
        {
            if (!File.Exists(FilePath)) return null;
            try
            {
                var info = new FileInfo(FilePath);
                if (info.Length > 40L * 1024 * 1024) throw new InvalidDataException("Inventory exceeds limit.");
                var data = JsonUtility.FromJson<WorkspaceInventorySnapshot>(File.ReadAllText(FilePath));
                if (data == null || data.schemaVersion != 1 ||
                    data.projectId != WorkspaceProjectIdentity.ProjectId || data.assets == null ||
                    data.assets.Any(x => x == null || string.IsNullOrWhiteSpace(x.guid) ||
                        string.IsNullOrWhiteSpace(x.path)) ||
                    data.assets.Select(x => x.guid).Distinct(StringComparer.Ordinal).Count() != data.assets.Count ||
                    data.revision != Fingerprint(data))
                    throw new InvalidDataException("Invalid or corrupted inventory.");
                return data;
            }
            catch (Exception ex)
            {
                error = "Saved inventory invalid: " + ex.Message;
                return null;
            }
        }

        private static void Save(WorkspaceInventorySnapshot snapshot)
        {
            Directory.CreateDirectory(Root);
            var temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(snapshot),
                    new UTF8Encoding(false));
                if (File.Exists(FilePath))
                    File.Replace(temp, FilePath, FilePath + ".bak");
                else File.Move(temp, FilePath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static void EndScan(bool success)
        {
            EditorApplication.update -= Tick;
            paths = null; pending = null; position = 0;
            foreach (var waiter in Waiters)
            {
                if (success) waiter.TrySetResult(true);
                else waiter.TrySetException(new InvalidOperationException(
                    "Project inventory synchronization failed: " + error));
            }
            Waiters.Clear();
            var retry = rerun && AutoSync;
            rerun = false;
            if (retry) EditorApplication.delayCall += RequestSync;
        }
    }

    // The callback is an invalidation signal only. It never scans during
    // AssetPostprocessor/import and cannot edit project files.
    internal sealed class WorkspaceKnowledgeAssetWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets,
            string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            WorkspaceProjectMemoryService.SourcesChanged();
            if (!WorkspaceKnowledgeInventoryService.AutoSync) return;
            WorkspaceKnowledgeInventoryService.RequestAssetUpdates(
                importedAssets.Concat(deletedAssets).Concat(movedAssets)
                    .Concat(movedFromAssetPaths));
        }
    }
}
