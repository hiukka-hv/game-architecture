using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Read-only, non-authoritative observation. This can help reconcile an
    // interrupted transaction, but it never changes a receipt to "verified".
    internal sealed class WorkspaceMutationReadbackEntry
    {
        internal string ReceiptId { get; }
        internal string ActionId { get; }
        internal string Operation { get; }
        internal string AssetPath { get; }
        internal string Result { get; }
        internal string Detail { get; }

        internal WorkspaceMutationReadbackEntry(WorkspaceSessionMutationReceipt receipt,
            string result, string detail)
        {
            ReceiptId = receipt.Id;
            ActionId = receipt.ActionId;
            Operation = receipt.Operation;
            AssetPath = receipt.SourcePath;
            Result = result;
            Detail = detail;
        }
    }

    internal static class WorkspaceMutationReadback
    {
        private const int MaxSourceBytes = 1024 * 1024;

        internal static IReadOnlyList<WorkspaceMutationReadbackEntry> Inspect(
            WorkspaceTaskSessionSnapshot session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Readback requires an idle Unity Editor.");

            // Never inspect arbitrary paths supplied by an Agent message.
            // Receipts are read from the existing hash-chained Task journal.
            var pending = session.MutationReceipts
                .Where(x => x.NeedsReconciliation)
                .Take(25).ToArray();
            var items = new List<WorkspaceMutationReadbackEntry>(pending.Length);
            foreach (var receipt in pending)
            {
                try
                {
                    items.Add(InspectOne(session, receipt));
                }
                catch (Exception error) when (error is IOException ||
                    error is UnauthorizedAccessException ||
                    error is InvalidOperationException || error is ArgumentException)
                {
                    items.Add(new WorkspaceMutationReadbackEntry(
                        receipt, "inconclusive",
                        "Cannot establish asset state: " + error.GetType().Name));
                }
            }
            return items.AsReadOnly();
        }

        // On-demand exact receipt lookup, unlike the bounded Task overview.
        // Used for manually reviewing old receipts after a long-running Task.
        internal static WorkspaceMutationReadbackEntry InspectReceipt(
            WorkspaceTaskSessionSnapshot session, string receiptId)
        {
            if (session == null || string.IsNullOrWhiteSpace(receiptId))
                throw new ArgumentException("A Task and exact receipt ID are required.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Readback requires idle Edit Mode.");
            var receipt = session.MutationReceipts.SingleOrDefault(x =>
                x.Id == receiptId && x.NeedsReconciliation);
            if (receipt == null)
                throw new InvalidOperationException(
                    "Unknown or already closed mutation receipt.");
            try
            {
                return InspectOne(session, receipt);
            }
            catch (Exception error) when (error is IOException ||
                error is UnauthorizedAccessException ||
                error is InvalidOperationException || error is ArgumentException)
            {
                return new WorkspaceMutationReadbackEntry(
                    receipt, "inconclusive",
                    "Readback could not establish current asset state: " +
                    error.GetType().Name + ": " + error.Message);
            }
        }

        private static WorkspaceMutationReadbackEntry InspectOne(
            WorkspaceTaskSessionSnapshot session, WorkspaceSessionMutationReceipt receipt)
        {
            var source = WorkspaceMutationPreflight.ExactGamePath(receipt.SourcePath);
            var physical = WorkspaceMutationPreflight.PhysicalPath(source);
            var currentGuid = AssetDatabase.AssetPathToGUID(source);

            switch (receipt.Operation)
            {
                case "file.create":
                case "file.edit":
                {
                    var approval = session.Approvals.SingleOrDefault(x =>
                        x.Id == receipt.ApprovalId && x.MutationScope != null);
                    if (approval == null)
                        return Result(receipt, "inconclusive", "Missing journaled approval.");
                    var plan = approval.MutationScope.VerifiedPlan(
                        session.ProjectId, session.TaskId, approval);
                    var action = plan.Actions.SingleOrDefault(x =>
                        x.Id == receipt.ActionId && x.ToolId == receipt.ToolId);
                    if (action == null || plan.PreviewHash != receipt.PreviewHash)
                        return Result(receipt, "inconclusive", "Approved action differs from receipt.");

                    // Verify the original backup before comparing live source
                    // with either the before or after state. This never restores.
                    var backup = WorkspaceMutationBackupStore.Verify(plan, action);
                    var meta = physical + ".meta";
                    var absent = !File.Exists(physical) &&
                        !Directory.Exists(physical) && !File.Exists(meta) &&
                        string.IsNullOrEmpty(currentGuid);
                    if (receipt.Operation == "file.create" && absent)
                        return Result(receipt, "matches-original",
                            "Create target remains absent. Do not replay automatically.");
                    if (!File.Exists(physical) || string.IsNullOrEmpty(currentGuid))
                        return Result(receipt, "diverged",
                            "Asset or imported GUID is missing; no safe automatic recovery.");
                    if (receipt.Operation == "file.edit" &&
                        !string.Equals(currentGuid, receipt.ExpectedGuid,
                            StringComparison.OrdinalIgnoreCase))
                        return Result(receipt, "diverged", "Original GUID changed.");

                    var hash = HashFile(physical);
                    if (receipt.Operation == "file.edit")
                    {
                        if (!File.Exists(meta) ||
                            HashFile(meta) != backup.MetaSha256)
                            return Result(receipt, "diverged",
                                "Original Unity metadata differs from the backed-up .meta.");
                        if (hash == backup.SourceSha256)
                            return Result(receipt, "matches-original",
                                "Current source and .meta match the original backup. " +
                                "This does not prove a prior attempt never occurred.");
                    }
                    if (hash == receipt.ProposedChangeHash)
                        return Result(receipt, "matches-preview",
                            "Current bytes and required GUID match the reviewed proposal. " +
                            "This is not proof the approved adapter performed the operation.");
                    return Result(receipt, "diverged",
                        "Current bytes match neither reviewed before nor after state.");
                }

                case "asset.move":
                {
                    if (string.IsNullOrEmpty(receipt.DestinationPath) ||
                        string.IsNullOrEmpty(receipt.ExpectedGuid))
                        return Result(receipt, "inconclusive", "Move lacks destination or expected GUID.");
                    var destination = WorkspaceMutationPreflight.ExactGamePath(
                        receipt.DestinationPath);
                    var destinationGuid = AssetDatabase.AssetPathToGUID(destination);
                    var sourcePhysical = WorkspaceMutationPreflight.PhysicalPath(source);
                    var destinationPhysical = WorkspaceMutationPreflight.PhysicalPath(destination);
                    var matches = string.IsNullOrEmpty(currentGuid) &&
                        !File.Exists(sourcePhysical) && !Directory.Exists(sourcePhysical) &&
                        !File.Exists(sourcePhysical + ".meta") &&
                        (File.Exists(destinationPhysical) ||
                         Directory.Exists(destinationPhysical)) &&
                        destinationGuid == receipt.ExpectedGuid;
                    return Result(receipt, matches ? "matches-preview" : "not-matched",
                        matches ? "AssetDatabase GUID is at destination; references remain unverified." :
                                  "Original GUID is not exclusively at the expected destination.");
                }

                case "file.delete":
                case "asset.delete":
                {
                    var absent = string.IsNullOrEmpty(currentGuid) &&
                        !File.Exists(physical) && !Directory.Exists(physical) &&
                        !File.Exists(physical + ".meta");
                    return Result(receipt, absent ? "matches-preview" : "not-matched",
                        absent ? "Asset and metadata absent; downstream references not verified." :
                                 "Source asset or metadata is still present.");
                }

                default:
                    return Result(receipt, "inconclusive",
                        "This operation requires a dedicated semantic verifier.");
            }
        }

        private static WorkspaceMutationReadbackEntry Result(
            WorkspaceSessionMutationReceipt receipt, string outcome, string detail) =>
            new WorkspaceMutationReadbackEntry(receipt, outcome, detail);

        private static string HashFile(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxSourceBytes ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("File size or link status exceeds verification budget.");
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(file))
                    .Replace("-", "").ToLowerInvariant();
        }
    }
}
