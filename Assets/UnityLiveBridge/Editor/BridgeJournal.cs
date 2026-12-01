using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    /// <summary>Persistent, optimistic-concurrency change sets with backups before any writes.</summary>
    internal static class BridgeJournal
    {
        private static ProposalList cachedList;
        private static double listRefreshAt;
        public static BridgeProposal Load(string id)
        {
            string path = BridgePaths.ProposalPath(id);
            if (!File.Exists(path)) throw new BridgeFault("missing_proposal", "Proposal was not found.");
            return JsonUtility.FromJson<BridgeProposal>(File.ReadAllText(path));
        }
        private static void Save(BridgeProposal proposal) { BridgePaths.WriteState(BridgePaths.ProposalPath(proposal.id), JsonUtility.ToJson(proposal, true)); cachedList = null; }
        public static ProposalSummary Summary(BridgeProposal p) { return new ProposalSummary { id = p.id, title = p.title, status = p.status, createdAt = p.createdAt, changeCount = p.changes == null ? 0 : p.changes.Length, message = p.message }; }
        public static ProposalList List()
        {
            if (cachedList != null && EditorApplication.timeSinceStartup < listRefreshAt) return cachedList;
            var result = new ProposalList(); string directory = Path.Combine(BridgePaths.StateRoot, "Proposals");
            if (!Directory.Exists(directory)) return result;
            foreach (string path in Directory.GetFiles(directory, "*.json"))
                try { result.proposals.Add(Summary(JsonUtility.FromJson<BridgeProposal>(File.ReadAllText(path)))); } catch (Exception) { }
            result.proposals.Sort((a, b) => string.CompareOrdinal(b.createdAt, a.createdAt));
            if (result.proposals.Count > 50) result.proposals.RemoveRange(50, result.proposals.Count - 50);
            cachedList = result; listRefreshAt = EditorApplication.timeSinceStartup + 2;
            return result;
        }
        private static void EditingAvailable()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating)
                throw new BridgeFault("editor_busy", "Wait until Unity finishes import/compile and leaves Play Mode.");
        }
        private static BridgeBackup Validate(BridgeChange change)
        {
            if (change == null) throw new BridgeFault("invalid_change", "Change is null.");
            if (change.kind == "write_file")
            {
                change.path = BridgePaths.Normalize(change.path);
                string full = BridgePaths.Check(change.path, true);
                if (!BridgePaths.TextExtension(change.path, true)) throw new BridgeFault("unsupported_file", "Use text source files; edit scene/config properties with set_property.");
                byte[] newBytes = new UTF8Encoding(false).GetBytes(change.content ?? "");
                if (newBytes.Length > BridgePaths.MaxTextBytes) throw new BridgeFault("too_large", "A text change exceeds 256 KiB.");
                if (File.Exists(full) && new FileInfo(full).Length > BridgePaths.MaxTextBytes)
                    throw new BridgeFault("too_large", "Existing file exceeds the text limit.");
                string current = BridgePaths.HashFile(full);
                if (current == "MISSING" && File.Exists(full + ".meta"))
                    throw new BridgeFault("orphan_meta", "Resolve the existing orphan .meta locally before creating this file.");
                if (string.IsNullOrEmpty(change.expectedHash) || current != change.expectedHash)
                    throw new BridgeFault("conflict", "File changed since it was read: " + change.path);
                byte[] old = File.Exists(full) ? File.ReadAllBytes(full) : new byte[0];
                if (old.Length > BridgePaths.MaxTextBytes) throw new BridgeFault("too_large", "Existing file exceeds the text limit.");
                return new BridgeBackup { kind = change.kind, path = change.path, existed = File.Exists(full), bytesBase64 = Convert.ToBase64String(old), beforeHash = current, afterHash = BridgePaths.Hash(newBytes) };
            }
            if (change.kind == "set_property")
            {
                var target = BridgeObjects.Resolve(change.objectId); BridgeObjects.CheckScope(target, true);
                change.objectId = BridgeObjects.Id(target);
                using (var serialized = new SerializedObject(target))
                {
                    var property = BridgeObjects.Property(serialized, change.propertyPath);
                    string current = BridgeObjects.Read(property);
                    if (change.expectedValue == null || current != change.expectedValue) throw new BridgeFault("conflict", "Property changed since it was inspected: " + change.propertyPath);
                    BridgeObjects.Set(property, change.value); // Validate in the isolated serialized stream; do not apply.
                    return new BridgeBackup { kind = change.kind, objectId = change.objectId, propertyPath = change.propertyPath, oldValue = current, newValue = BridgeObjects.Read(property) };
                }
            }
            throw new BridgeFault("unsupported_change", "Supported change kinds: write_file, set_property.");
        }
        private static List<BridgeBackup> ValidateAll(BridgeChange[] changes)
        {
            if (changes == null || changes.Length == 0 || changes.Length > 25) throw new BridgeFault("invalid_changes", "Provide 1–25 changes.");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var backups = new List<BridgeBackup>();
            var fileTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var propertyFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var change in changes)
            {
                var backup = Validate(change);
                string key = backup.kind == "write_file" ? "file:" + backup.path : "property:" + backup.objectId + ":" + backup.propertyPath;
                if (!seen.Add(key)) throw new BridgeFault("duplicate_change", "A change set cannot edit the same target twice.");
                if (backup.kind == "write_file") fileTargets.Add(backup.path);
                else
                {
                    foreach (var prior in backups)
                        if (prior.kind == "set_property" && prior.objectId == backup.objectId &&
                            (prior.propertyPath.StartsWith(backup.propertyPath + ".", StringComparison.Ordinal) || backup.propertyPath.StartsWith(prior.propertyPath + ".", StringComparison.Ordinal)))
                            throw new BridgeFault("overlapping_property", "Do not edit a property and its child in the same proposal.");
                    var target = BridgeObjects.Resolve(backup.objectId);
                    string path = AssetDatabase.GetAssetPath(target);
                    if (!string.IsNullOrEmpty(path)) propertyFiles.Add(path);
                }
                backups.Add(backup);
            }
            foreach (string path in fileTargets) if (propertyFiles.Contains(path)) throw new BridgeFault("mixed_target", "Do not mix raw file and property edits to the same asset.");
            return backups;
        }
        public static ProposalSummary Stage(BridgeRequest request)
        {
            EditingAvailable(); var backups = ValidateAll(request.changes);
            var proposal = new BridgeProposal { id = Guid.NewGuid().ToString("N"), title = string.IsNullOrWhiteSpace(request.title) ? "Unity change" : request.title, status = "staged", createdAt = DateTime.UtcNow.ToString("o"), changes = request.changes, backups = backups };
            Save(proposal); return Summary(proposal);
        }
        public static ProposalSummary Apply(string id, bool locallyReviewed = false)
        {
            EditingAvailable(); var proposal = Load(id);
            if (proposal.status == "applied") return Summary(proposal); // Retry-safe after import/reload.
            if (proposal.status != "staged") throw new BridgeFault("proposal_state", "Only staged proposals can be applied.");
            if (!BridgeSettings.instance.directApply && !locallyReviewed) throw new BridgeFault("local_review_required", "Review mode is enabled. Apply from the Unity Live Bridge window.");
            proposal.backups = ValidateAll(proposal.changes);
            proposal.status = "applying"; Save(proposal); // Backups reach disk before the first mutation.
            Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(proposal.title);
            int applied = 0; bool editing = false;
            try
            {
                AssetDatabase.StartAssetEditing(); editing = true;
                for (int i = 0; i < proposal.changes.Length; i++)
                {
                    var change = proposal.changes[i]; applied = i + 1; // Include a partially completed current operation on recovery.
                    if (change.kind == "write_file")
                    {
                        string full = BridgePaths.Check(change.path, true); Directory.CreateDirectory(Path.GetDirectoryName(full));
                        File.WriteAllText(full, change.content ?? "", new UTF8Encoding(false));
                    }
                    else BridgeObjects.Apply(BridgeObjects.Resolve(change.objectId), change.propertyPath, change.value);
                }
                Undo.CollapseUndoOperations(undoGroup);
                proposal.status = "applied"; proposal.message = "Applied. Unity import/compile has been requested; this is not a compile-success result."; Save(proposal);
            }
            catch (Exception error)
            {
                bool recovered = true;
                for (int i = applied - 1; i >= 0; i--)
                    try { Restore(proposal.backups[i], false); } catch (Exception) { recovered = false; }
                proposal.status = recovered ? "failed_restored" : "recovery_required"; proposal.message = error.Message; Save(proposal);
                throw new BridgeFault(proposal.status, error.Message);
            }
            finally
            {
                if (editing) AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }
            return Summary(proposal);
        }
        private static void CheckRollback(BridgeBackup backup)
        {
            if (backup.kind == "write_file")
            {
                string full = BridgePaths.Check(backup.path, true);
                if (BridgePaths.HashFile(full) != backup.afterHash) throw new BridgeFault("conflict", "File was edited after this proposal; rollback will not overwrite it: " + backup.path);
            }
            else
            {
                var target = BridgeObjects.Resolve(backup.objectId); BridgeObjects.CheckScope(target, true);
                using (var serialized = new SerializedObject(target))
                    if (BridgeObjects.Read(BridgeObjects.Property(serialized, backup.propertyPath)) != backup.newValue)
                        throw new BridgeFault("conflict", "Property was edited after this proposal; inspect before rollback.");
            }
        }
        private static void Restore(BridgeBackup backup, bool check)
        {
            if (check) CheckRollback(backup);
            if (backup.kind == "write_file")
            {
                string full = BridgePaths.Check(backup.path, true);
                if (backup.existed) File.WriteAllBytes(full, Convert.FromBase64String(backup.bytesBase64));
                else if (File.Exists(full) && !AssetDatabase.DeleteAsset(backup.path))
                {
                    File.Delete(full); // A failed import may not have registered the new asset yet.
                    if (File.Exists(full + ".meta")) File.Delete(full + ".meta");
                }
            }
            else BridgeObjects.Apply(BridgeObjects.Resolve(backup.objectId), backup.propertyPath, backup.oldValue);
        }
        public static ProposalSummary Rollback(string id, bool locallyReviewed = false)
        {
            EditingAvailable(); var proposal = Load(id);
            if (proposal.status == "rolled_back") return Summary(proposal);
            if (proposal.status != "applied") throw new BridgeFault("proposal_state", "Only applied proposals can be rolled back. Interrupted changes need local recovery.");
            if (!BridgeSettings.instance.directApply && !locallyReviewed) throw new BridgeFault("local_review_required", "Rollback from the Unity window while review mode is active.");
            foreach (var backup in proposal.backups) CheckRollback(backup);
            proposal.status = "rolling_back"; Save(proposal);
            bool editing = false;
            try
            {
                AssetDatabase.StartAssetEditing(); editing = true;
                for (int i = proposal.backups.Count - 1; i >= 0; i--) Restore(proposal.backups[i], false);
                proposal.status = "rolled_back"; proposal.message = "Restored previous values; scene changes are marked dirty."; Save(proposal);
            }
            catch (Exception error) { proposal.status = "recovery_required"; proposal.message = error.Message; Save(proposal); throw; }
            finally { if (editing) AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
            return Summary(proposal);
        }
    }
}
