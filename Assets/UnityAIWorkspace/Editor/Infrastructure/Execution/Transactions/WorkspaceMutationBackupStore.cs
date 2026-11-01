using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class WorkspaceMutationBackupManifest
    {
        public string ProjectId;
        public string TaskId;
        public string TurnId;
        public string ApprovalId;
        public string ActionId;
        public string PreviewHash;
        public string Operation;
        public string AssetPath;
        public string ExpectedGuid;
        public string SourceSha256;
        public string MetaSha256;
        public string CreatedUtc;
        public bool SourceExisted;
    }

    // A read-only snapshot of game files, persisted under WorkspaceData.
    // No restore or write to Unity Assets is implemented by this component.
    // Existing backups are never silently overwritten or recreated.
    internal static class WorkspaceMutationBackupStore
    {
        private const int MaxSourceBytes = 1024 * 1024;
        private const int MaxMetaBytes = 128 * 1024;

        internal static WorkspaceMutationBackupManifest Prepare(
            WorkspaceTaskSessionSnapshot session, WorkspaceMutationPlan plan,
            WorkspaceMutationAction action)
        {
            if (session == null || plan == null || action == null)
                throw new ArgumentNullException("Backup session, plan and action are required.");
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Backup preparation requires idle Edit Mode.");
            if (session.ProjectId != plan.ProjectId || session.TaskId != plan.TaskId ||
                session.Archived || session.HasRunningTurn || session.HasUnresolvedMutations)
                throw new InvalidOperationException("Task state prevents creating a backup.");
            var approval = session.Approvals.SingleOrDefault(x => x.Id == plan.ApprovalId);
            if (approval == null || approval.Decision != "pending" ||
                approval.MutationScope == null ||
                approval.TurnId != plan.TurnId ||
                session.Revision != approval.ContextRevision + 1 ||
                approval.PlanRevision != plan.PlanRevision ||
                !DateTime.TryParse(approval.ExpiresUtc, null,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var expires) ||
                expires.ToUniversalTime() <= DateTime.UtcNow ||
                !approval.MutationScope.Actions.Any(x =>
                    x.Id == action.Id && x.ToolId == action.ToolId))
                throw new InvalidOperationException("Backup requires a pending, matching review.");
            var verified = approval.MutationScope.VerifiedPlan(session.ProjectId,
                session.TaskId, approval);
            if (verified.PreviewHash != plan.PreviewHash ||
                verified.Actions.Count != plan.Actions.Count ||
                !verified.Actions.Any(x => x.Id == action.Id &&
                    x.ToolId == action.ToolId &&
                    x.Operation == action.Operation &&
                    x.SourcePath == action.SourcePath &&
                    x.ExpectedGuid == action.ExpectedGuid &&
                    x.ExpectedContentHash == action.ExpectedContentHash &&
                    x.ProposedChangeHash == action.ProposedChangeHash &&
                    x.AdapterId == action.AdapterId))
                throw new InvalidOperationException("Backup is not tied to an exact approved preview.");

            var preflight = WorkspaceMutationPreflight.Inspect(plan);
            if (!preflight.Ready)
                throw new InvalidOperationException("Source changed: " +
                    string.Join("; ", preflight.Errors.ToArray()));

            var source = WorkspaceMutationPreflight.ExactGamePath(action.SourcePath);
            var physical = WorkspaceMutationPreflight.PhysicalPath(source);
            var metaPhysical = physical + ".meta";
            var sourceExists = File.Exists(physical);
            if (Directory.Exists(physical))
                throw new InvalidOperationException("Folder backup needs a separate contract.");
            if (action.Operation != "file.create" && action.Operation != "file.edit")
                throw new NotSupportedException("Only prepared text create/edit snapshots are supported.");
            if ((action.Operation == "file.edit") != sourceExists)
                throw new InvalidOperationException("Source existence changed after review.");

            var guid = AssetDatabase.AssetPathToGUID(source);
            if (sourceExists && (string.IsNullOrEmpty(guid) ||
                !string.Equals(guid, action.ExpectedGuid, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Source GUID changed.");
            if (!sourceExists && (File.Exists(metaPhysical) ||
                !string.IsNullOrEmpty(guid)))
                throw new InvalidOperationException("Create target has orphaned Unity metadata.");

            var sourceBytes = sourceExists ? SafeRead(physical, MaxSourceBytes) : null;
            var metaBytes = File.Exists(metaPhysical) ? SafeRead(metaPhysical, MaxMetaBytes) : null;
            if (sourceExists && !MetadataHasGuid(metaBytes, guid))
                throw new InvalidOperationException(
                    "Unity .meta file does not contain the approved AssetDatabase GUID.");
            if (sourceExists && metaBytes == null)
                throw new InvalidOperationException("Missing metadata for an existing Unity asset.");
            var sourceHash = sourceBytes == null ? "" :
                WorkspacePreparedTextChanges.Hash(sourceBytes);
            var metaHash = metaBytes == null ? "" :
                WorkspacePreparedTextChanges.Hash(metaBytes);
            if (sourceExists && sourceHash != action.ExpectedContentHash)
                throw new InvalidOperationException("Source SHA-256 differs from reviewed bytes.");

            var folder = Folder(plan, action);
            if (Directory.Exists(folder))
            {
                // A previous snapshot may still be internally consistent even
                // when the current .meta import settings changed. Never reuse
                // a backup from a different *current* original state.
                var previous = Verify(plan, action);
                if (previous.SourceSha256 != sourceHash ||
                    previous.MetaSha256 != metaHash ||
                    previous.ExpectedGuid != guid)
                    throw new InvalidDataException(
                        "Current source or Unity metadata differs from the existing backup.");
                return previous;
            }
            Directory.CreateDirectory(folder);
            // CreateNew is intentional: an interrupted snapshot is not reused.
            if (sourceBytes != null)
                WriteNew(Path.Combine(folder, "before.bytes"), sourceBytes);
            if (metaBytes != null)
                WriteNew(Path.Combine(folder, "before.meta"), metaBytes);
            var manifest = new WorkspaceMutationBackupManifest
            {
                ProjectId = plan.ProjectId, TaskId = plan.TaskId,
                TurnId = plan.TurnId, ApprovalId = plan.ApprovalId,
                ActionId = action.Id, PreviewHash = plan.PreviewHash,
                Operation = action.Operation, AssetPath = source,
                ExpectedGuid = action.ExpectedGuid,
                SourceExisted = sourceExists, SourceSha256 = sourceHash,
                MetaSha256 = metaHash, CreatedUtc = DateTime.UtcNow.ToString("o")
            };
            WriteNew(Path.Combine(folder, "manifest.json"),
                System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest, true)));
            return Verify(plan, action);
        }

        internal static WorkspaceMutationBackupManifest Verify(
            WorkspaceMutationPlan plan, WorkspaceMutationAction action)
        {
            var folder = Folder(plan, action);
            var manifestPath = Path.Combine(folder, "manifest.json");
            var data = SafeRead(manifestPath, 16 * 1024);
            var manifest = JsonUtility.FromJson<WorkspaceMutationBackupManifest>(
                System.Text.Encoding.UTF8.GetString(data));
            if (manifest == null || manifest.ProjectId != plan.ProjectId ||
                manifest.TaskId != plan.TaskId || manifest.TurnId != plan.TurnId ||
                manifest.ApprovalId != plan.ApprovalId ||
                manifest.PreviewHash != plan.PreviewHash ||
                manifest.ActionId != action.Id || manifest.Operation != action.Operation ||
                manifest.AssetPath != action.SourcePath ||
                (manifest.ExpectedGuid ?? "") != action.ExpectedGuid ||
                manifest.SourceExisted != (action.Operation == "file.edit"))
                throw new InvalidDataException("Backup identity or approved preview mismatch.");
            if (manifest.SourceExisted)
            {
                var originalMeta = SafeRead(Path.Combine(folder, "before.meta"), MaxMetaBytes);
                if (!MetadataHasGuid(originalMeta, manifest.ExpectedGuid))
                    throw new InvalidDataException(
                        "Backup metadata no longer contains its expected Unity GUID.");
                if (WorkspacePreparedTextChanges.Hash(
                    SafeRead(Path.Combine(folder, "before.bytes"), MaxSourceBytes)) !=
                    manifest.SourceSha256 ||
                    manifest.SourceSha256 != action.ExpectedContentHash ||
                    WorkspacePreparedTextChanges.Hash(originalMeta) !=
                    manifest.MetaSha256)
                    throw new InvalidDataException("Original bytes or metadata changed after backup.");
            }
            else if (File.Exists(Path.Combine(folder, "before.bytes")) ||
                File.Exists(Path.Combine(folder, "before.meta")) ||
                !string.IsNullOrEmpty(manifest.SourceSha256) ||
                !string.IsNullOrEmpty(manifest.MetaSha256))
                throw new InvalidDataException("Create backup unexpectedly contains original asset data.");
            return manifest;
        }

        private static string Folder(WorkspaceMutationPlan plan, WorkspaceMutationAction action)
        {
            if (plan == null || action == null)
                throw new ArgumentNullException("The reviewed plan and action are required.");
            foreach (var id in new[] { plan.ProjectId, plan.TaskId, plan.TurnId, action.Id })
                if (string.IsNullOrWhiteSpace(id) || id == "." || id == ".." ||
                    id.Length > 128 ||
                    id.Any(c => !(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')))
                    throw new InvalidOperationException("Unsafe backup identity.");
            return Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution", "Backups",
                plan.ProjectId, plan.TaskId, plan.TurnId,
                action.Id + "-" + plan.PreviewHash);
        }

        private static bool MetadataHasGuid(byte[] bytes, string guid)
        {
            if (bytes == null || string.IsNullOrEmpty(guid)) return false;
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            return text.Replace("\r\n", "\n").Split('\n').Any(x =>
                string.Equals(x.Trim(), "guid: " + guid, StringComparison.OrdinalIgnoreCase));
        }

        private static byte[] SafeRead(string path, int maxBytes)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > maxBytes ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Backup source is absent, linked or too large.");
            return File.ReadAllBytes(path);
        }

        private static void WriteNew(string path, byte[] content)
        {
            using (var file = new FileStream(path, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                file.Write(content, 0, content.Length);
                file.Flush(true);
            }
        }
    }
}
