using System;
using System.IO;
using UnityEditor;
using UnityAIWorkspace.Core.Execution;

namespace UnityAIWorkspace.Editor
{
    // Shared read-only source-state check for both inspection and reservation.
    // A valid snapshot is not proof that an eventual project write is safe.
    internal static class WorkspaceMutationSourceIntegrity
    {
        private const int MaxMetadataBytes = 128 * 1024;

        internal static string VerifyCurrent(WorkspaceMutationPlan plan,
            WorkspaceMutationAction action)
        {
            if (plan == null || action == null)
                throw new ArgumentNullException(plan == null ? nameof(plan) : nameof(action));
            if (action.Operation != "file.create" && action.Operation != "file.edit")
                throw new NotSupportedException("Only text create/edit has a source-state contract.");

            var verifiedAction = false;
            foreach (var item in plan.Actions)
                if (item.Id == action.Id &&
                    item.ToolId == action.ToolId &&
                    item.Operation == action.Operation &&
                    item.AdapterId == action.AdapterId &&
                    item.SourcePath == action.SourcePath &&
                    item.ProposedChangeHash == action.ProposedChangeHash &&
                    item.ExpectedContentHash == action.ExpectedContentHash &&
                    item.ExpectedGuid == action.ExpectedGuid)
                    verifiedAction = true;
            if (!verifiedAction)
                throw new InvalidOperationException("Action differs from reviewed plan.");

            var preflight = WorkspaceMutationPreflight.Inspect(plan);
            if (!preflight.Ready || preflight.PreviewHash != plan.PreviewHash)
                throw new InvalidOperationException(
                    "Current Unity source differs from the reviewed preview: " +
                    string.Join("; ", preflight.Errors));
            WorkspacePreparedTextChanges.ReadVerified(
                plan.ProjectId, plan.TaskId, plan.TurnId,
                action.Id, action.ProposedChangeHash);

            var backup = WorkspaceMutationBackupStore.Verify(plan, action);
            if (backup.PreviewHash != plan.PreviewHash ||
                backup.Operation != action.Operation ||
                backup.AssetPath != action.SourcePath)
                throw new InvalidDataException("Backup identity does not match reviewed action.");

            var physical = WorkspaceMutationPreflight.PhysicalPath(
                WorkspaceMutationPreflight.ExactGamePath(action.SourcePath));
            var meta = physical + ".meta";
            var guid = AssetDatabase.AssetPathToGUID(action.SourcePath);
            if (action.Operation == "file.create")
            {
                if (backup.SourceExisted || File.Exists(physical) ||
                    Directory.Exists(physical) || File.Exists(meta) ||
                    !string.IsNullOrEmpty(guid))
                    throw new InvalidDataException(
                        "Create target or Unity metadata is no longer absent.");
                return "Source remains absent; prepared content and empty snapshot match.";
            }
            if (!backup.SourceExisted ||
                !string.Equals(guid, action.ExpectedGuid, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Asset GUID differs from the approved source.");

            var info = new FileInfo(meta);
            if (!info.Exists || info.Length > MaxMetadataBytes ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Current Unity .meta is missing, linked or too large.");
            var actualMetaHash = WorkspacePreparedTextChanges.Hash(File.ReadAllBytes(meta));
            if (!string.Equals(actualMetaHash, backup.MetaSha256, StringComparison.Ordinal))
                throw new InvalidDataException(
                    "Unity .meta changed since backup; a new review is required.");
            return "Current original file GUID/SHA-256 and .meta SHA-256 match backup.";
        }
    }
}
