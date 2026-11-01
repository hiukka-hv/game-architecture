using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Only verifies source-level state after a journaled "applied" receipt.
    // Never executes, restores, or retries a Unity Asset mutation.
    internal sealed class WorkspaceMutationPostCommitEvidence
    {
        internal string ReceiptId { get; }
        internal string AssetPath { get; }
        internal string ResultGuid { get; }
        internal string ResultSha256 { get; }
        internal string MetaSha256 { get; }
        internal string EvidenceReference { get; }

        internal WorkspaceMutationPostCommitEvidence(string receiptId,
            string assetPath, string resultGuid, string resultHash,
            string metaHash, string evidenceReference)
        {
            ReceiptId = receiptId;
            AssetPath = assetPath;
            ResultGuid = resultGuid;
            ResultSha256 = resultHash;
            MetaSha256 = metaHash;
            EvidenceReference = evidenceReference;
        }
    }

    internal static class WorkspaceMutationPostCommitVerifier
    {
        private const int MaxSourceBytes = 128 * 1024;
        private const int MaxMetaBytes = 128 * 1024;

        internal static WorkspaceMutationPostCommitEvidence InspectApplied(
            WorkspaceTaskSessionSnapshot session, string receiptId) =>
            InspectSourceState(session, receiptId, "applied");

        internal static WorkspaceMutationPostCommitEvidence InspectVerified(
            WorkspaceTaskSessionSnapshot session, string receiptId) =>
            InspectSourceState(session, receiptId, "verified");

        private static WorkspaceMutationPostCommitEvidence InspectSourceState(
            WorkspaceTaskSessionSnapshot session, string receiptId, string requiredStatus)
        {
            if (session == null || string.IsNullOrWhiteSpace(receiptId))
                throw new ArgumentException("A Task and applied receipt are required.");
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId || session.Archived)
                throw new InvalidOperationException("Mutation result belongs to another project.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Post-commit readback requires idle Edit Mode.");

            var receipt = session.MutationReceipts.SingleOrDefault(x => x.Id == receiptId);
            if (receipt == null || receipt.Status != requiredStatus)
                throw new InvalidOperationException(
                    "The journal receipt is not in the required source-verification state.");

            var approval = session.Approvals.SingleOrDefault(x =>
                x.Id == receipt.ApprovalId && x.Decision == "granted" &&
                x.TurnId == receipt.TurnId && x.MutationScope != null);
            if (approval == null)
                throw new InvalidOperationException("Journaled approval is missing.");
            var plan = approval.MutationScope.VerifiedPlan(session.ProjectId,
                session.TaskId, approval);
            var action = plan.Actions.SingleOrDefault(x => x.Id == receipt.ActionId &&
                x.ToolId == receipt.ToolId && x.Operation == receipt.Operation &&
                x.SourcePath == receipt.SourcePath &&
                x.ProposedChangeHash == receipt.ProposedChangeHash &&
                x.AdapterId == receipt.AdapterId);
            if (action == null || plan.PreviewHash != receipt.PreviewHash ||
                (receipt.Operation != "file.create" && receipt.Operation != "file.edit"))
                throw new InvalidOperationException("Recorded mutation is not a supported reviewed action.");

            var backup = WorkspaceMutationBackupStore.Verify(plan, action);
            var path = WorkspaceMutationPreflight.ExactGamePath(action.SourcePath);
            if (!WorkspaceMutationPreflight.IsTextFile(path))
                throw new InvalidOperationException("Unsupported text file type.");
            var physical = WorkspaceMutationPreflight.PhysicalPath(path);
            var metaPhysical = physical + ".meta";
            var actualBytes = SafeRead(physical, MaxSourceBytes);
            var metaBytes = SafeRead(metaPhysical, MaxMetaBytes);
            var currentHash = WorkspacePreparedTextChanges.Hash(actualBytes);
            if (currentHash != action.ProposedChangeHash)
                throw new InvalidDataException("Live source differs from the reviewed content SHA-256.");

            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid) || guid.Length != 32 ||
                guid.Any(c => !Uri.IsHexDigit(c)) ||
                !MetaContainsGuid(metaBytes, guid))
                throw new InvalidDataException("Imported AssetDatabase GUID and .meta disagree.");
            var metaHash = WorkspacePreparedTextChanges.Hash(metaBytes);
            if (action.Operation == "file.edit" &&
                (!string.Equals(guid, action.ExpectedGuid, StringComparison.OrdinalIgnoreCase) ||
                 !backup.SourceExisted || metaHash != backup.MetaSha256))
                throw new InvalidDataException(
                    "Edited asset lost its approved GUID or changed Unity import metadata.");
            if (action.Operation == "file.create" &&
                (backup.SourceExisted || !string.IsNullOrEmpty(action.ExpectedGuid)))
                throw new InvalidDataException(
                    "Created file has an unexpected original backup or GUID.");

            var evidence = new StringBuilder()
                .Append("workspace-source-commit-evidence-v1\n")
                .Append("project: ").Append(session.ProjectId).Append('\n')
                .Append("task: ").Append(session.TaskId).Append('\n')
                .Append("turn: ").Append(receipt.TurnId).Append('\n')
                .Append("approval: ").Append(receipt.ApprovalId).Append('\n')
                .Append("receipt: ").Append(receipt.Id).Append('\n')
                .Append("action: ").Append(receipt.ActionId).Append('\n')
                .Append("preview-sha256: ").Append(receipt.PreviewHash).Append('\n')
                .Append("operation: ").Append(receipt.Operation).Append('\n')
                .Append("path: ").Append(path).Append('\n')
                .Append("imported-guid: ").Append(guid).Append('\n')
                .Append("source-sha256: ").Append(currentHash).Append('\n')
                .Append("meta-sha256: ").Append(metaHash).Append('\n')
                .Append("observed-utc: ").Append(DateTime.UtcNow.ToString("o")).Append('\n')
                .Append("scope: source-state-only; no gameplay or full compile verification\n")
                .ToString();

            var sha = WorkspaceSessionToolGateway.Hash(evidence);
            var folder = Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution",
                "Verification", session.ProjectId, session.TaskId,
                receipt.TurnId, receipt.Id);
            Directory.CreateDirectory(folder);
            var filePath = Path.Combine(folder, sha + ".txt");
            if (!File.Exists(filePath))
            {
                var data = new UTF8Encoding(false, true).GetBytes(evidence);
                using (var file = new FileStream(filePath, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None))
                {
                    file.Write(data, 0, data.Length);
                    file.Flush(true);
                }
            }
            if (WorkspaceSessionToolGateway.Hash(File.ReadAllText(filePath)) != sha)
                throw new InvalidDataException("Persisted verification evidence is corrupt.");
            return new WorkspaceMutationPostCommitEvidence(
                receipt.Id, path, guid, currentHash, metaHash,
                "postcommit-sha256:" + sha);
        }

        private static byte[] SafeRead(string path, int maximum)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > maximum ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Required source or .meta file is missing or unsafe.");
            return File.ReadAllBytes(path);
        }

        private static bool MetaContainsGuid(byte[] metaBytes, string guid)
        {
            var data = Encoding.UTF8.GetString(metaBytes);
            return data.Replace("\r\n", "\n").Split('\n').Any(x =>
                string.Equals(x.Trim(), "guid: " + guid,
                    StringComparison.OrdinalIgnoreCase));
        }
    }
}
