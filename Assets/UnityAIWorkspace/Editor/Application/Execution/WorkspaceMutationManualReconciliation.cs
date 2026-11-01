using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Explicit Editor-only human acknowledgement of an unresolved transaction.
    // This does not verify success, restore an asset, grant a Tool or replay an operation.
    internal static class WorkspaceMutationManualReconciliation
    {
        internal static string Acknowledge(string taskId, string receiptId, string reviewNote)
        {
            if (string.IsNullOrWhiteSpace(reviewNote) ||
                reviewNote.Trim().Length < 24 || reviewNote.Length > 800)
                throw new ArgumentException(
                    "A specific manual review note (24-800 characters) is required.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                WorkspaceTaskSessionRunner.Busy || WorkspaceAgentTurnRunner.Busy)
                throw new InvalidOperationException(
                    "Manual reconciliation requires an idle Editor and no active Agent.");
            var session = WorkspaceTaskSessionService.Read(taskId);
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId || session.Archived)
                throw new InvalidOperationException("Task does not belong to this active project.");
            var prior = session.MutationReceipts.SingleOrDefault(x => x.Id == receiptId);
            if (prior == null || prior.Status != "unknown")
                throw new InvalidOperationException(
                    "Only an existing unknown receipt can be manually acknowledged.");

            // Observe the source now and keep an immutable, content-addressed
            // evidence report. This is a read-only observation, NOT proof of
            // which process wrote the bytes or that gameplay works.
            var observation = WorkspaceMutationReadback.InspectReceipt(
                session, receiptId);
            var reviewUtc = DateTime.UtcNow.ToString("o");
            var evidence = new StringBuilder()
                .Append("manual-mutation-review-v1\n")
                .Append("project: ").Append(session.ProjectId).Append('\n')
                .Append("task: ").Append(taskId).Append('\n')
                .Append("turn: ").Append(prior.TurnId).Append('\n')
                .Append("approval: ").Append(prior.ApprovalId).Append('\n')
                .Append("receipt: ").Append(prior.Id).Append('\n')
                .Append("preview: ").Append(prior.PreviewHash).Append('\n')
                .Append("source: ").Append(prior.SourcePath).Append('\n')
                .Append("operation: ").Append(prior.Operation).Append('\n')
                .Append("observed: ").Append(observation.Result).Append('\n')
                .Append("observation-detail: ").Append(observation.Detail).Append('\n')
                .Append("review-note: ").Append(reviewNote.Trim()).Append('\n')
                .Append("utc: ").Append(reviewUtc).Append('\n')
                .Append("success-verified: false\n")
                .ToString();

            var hash = WorkspaceSessionToolGateway.Hash(evidence);
            var folder = Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution",
                "Reconciliation", session.ProjectId, taskId, prior.TurnId, prior.Id);
            var evidencePath = Path.Combine(folder, hash + ".txt");
            Directory.CreateDirectory(folder);
            if (File.Exists(evidencePath))
            {
                if (WorkspaceSessionToolGateway.Hash(File.ReadAllText(evidencePath)) != hash)
                    throw new InvalidDataException("Saved reconciliation evidence was altered.");
            }
            else
            {
                var bytes = new UTF8Encoding(false, true).GetBytes(evidence);
                using (var target = new FileStream(evidencePath, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None))
                {
                    target.Write(bytes, 0, bytes.Length);
                    target.Flush(true);
                }
                if (WorkspaceSessionToolGateway.Hash(File.ReadAllText(evidencePath)) != hash)
                    throw new IOException("Reconciliation evidence could not be verified.");
            }

            var closed = new WorkspaceSessionMutationReceipt
            {
                Id = prior.Id, TurnId = prior.TurnId, ApprovalId = prior.ApprovalId,
                ActionId = prior.ActionId, ToolId = prior.ToolId,
                Operation = prior.Operation, AdapterId = prior.AdapterId,
                PreviewHash = prior.PreviewHash, SourcePath = prior.SourcePath,
                DestinationPath = prior.DestinationPath,
                ExpectedGuid = prior.ExpectedGuid,
                ExpectedContentHash = prior.ExpectedContentHash,
                ProposedChangeHash = prior.ProposedChangeHash,
                BackupReference = prior.BackupReference,
                EvidenceReference = "manual-review:" + hash,
                // Deliberately leave result hashes/GUID empty. Human review
                // cannot be promoted to a verified execution receipt.
                Status = "acknowledged",
                Detail = "User acknowledged unresolved outcome after read-only review (" +
                    observation.Result + "). " + reviewNote.Trim() +
                    " No execution success is asserted; no replay or rollback performed.",
                Utc = reviewUtc
            };

            var approved = session.Approvals.Single(x => x.Id == prior.ApprovalId);
            var plan = session.Plans.Single(x => x.Revision == approved.PlanRevision);
            if (plan.WorkItemIds.Count != 1)
                throw new InvalidOperationException(
                    "Multi-work-item recovery requires a separate manual workflow.");
            var workItem = session.WorkItems.Single(x => x.Id == plan.WorkItemIds[0]);
            var turn = session.Turns.Single(x => x.Id == prior.TurnId);
            turn.State = WorkspaceSessionTurnState.Abandoned;
            turn.Summary = "Manually closed uncertain Native mutation after read-only " +
                "source inspection. This is not success verification. Evidence: " +
                closed.EvidenceReference;
            workItem.State = WorkspaceSessionWorkState.Blocked;
            workItem.Summary = "Unverified operation manually acknowledged; " +
                "no retry, restore or success verification. " + reviewNote.Trim();
            workItem.Evidence = new System.Collections.Generic.List<string>
            {
                closed.EvidenceReference
            };
            var checkpoint = new WorkspaceSessionCheckpoint
            {
                Id = Guid.NewGuid().ToString("N"),
                Summary = "Native mutation manually acknowledged as unverified. " +
                    "The original Task Turn was abandoned, not completed successfully.",
                References = new System.Collections.Generic.List<string>
                {
                    closed.EvidenceReference
                }
            };
            // An optimistic revision conflict is safe: evidence stays saved,
            // but no partial journal close-out is persisted. One save records
            // acknowledged receipt, abandoned Turn, blocked WorkItem and checkpoint.
            WorkspaceTaskSessionService.Store.AcknowledgeAndCloseMutation(
                session.ProjectId, taskId, session.Revision,
                closed, turn, workItem, checkpoint);
            return "Manually acknowledged uncertain operation " + prior.Operation + " " +
                prior.SourcePath + ". Observation: " + observation.Result +
                ". Evidence SHA-256: " + hash +
                ". Task Turn closed as ABANDONED, WorkItem marked BLOCKED. " +
                "No project change, retry, restore or success verification was performed.";
        }
    }
}
