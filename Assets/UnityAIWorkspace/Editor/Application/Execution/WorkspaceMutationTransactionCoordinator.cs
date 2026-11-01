using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Capabilities;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Durable journal boundary for explicit human-reviewed native execution.
    // File replacement belongs to WorkspaceNativeTextCommitAdapter.
    internal static class WorkspaceMutationTransactionCoordinator
    {
        // Fail closed when the write capability is not registered or approved.
        // Reservation must be durable BEFORE any future adapter attempts I/O.
        internal static WorkspaceSessionMutationReceipt ReserveApproved(string taskId,
            string approvalId)
        {
            RequireIdleEditor();
            var session = WorkspaceTaskSessionService.Read(taskId);
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId ||
                session.Archived || session.HasUnresolvedMutations)
                throw new InvalidOperationException(
                    "Mutation reservation requires this active project and a clean Task.");
            var approval = session.Approvals.SingleOrDefault(x => x.Id == approvalId);
            if (approval == null || approval.MutationScope == null)
                throw new InvalidOperationException("No mutation approval is journaled.");
            var plan = approval.MutationScope.VerifiedPlan(
                session.ProjectId, session.TaskId, approval);
            if (plan.Actions.Count != 1)
                throw new NotSupportedException(
                    "Multi-action transaction reservation requires a separate atomic coordinator.");
            if (approval.Decision != "pending" ||
                session.Revision != approval.ContextRevision + 1 ||
                session.HasRunningTurn || session.RequiresReview ||
                WorkspaceTaskSessionRunner.Busy || WorkspaceAgentTurnRunner.Busy ||
                session.MutationReceipts.Any(x => x.TurnId == plan.TurnId))
                throw new InvalidOperationException(
                    "A current, isolated pending mutation review and idle Agent are required.");

            var action = plan.Actions[0];
            // Registration is authority-independent; exact journal review and
            // source verification must still pass before reservation.
            var registration = WorkspaceSessionToolCatalog.Registry.ByTool(action.ToolId);
            if (registration == null || !registration.Available ||
                registration.AdapterId != action.AdapterId ||
                registration.Risk != WorkspaceToolRisk.ProjectMutation ||
                !approval.ToolIds.Contains(action.ToolId))
                throw new InvalidOperationException(
                    "Trusted Native ProjectMutation adapter has not been registered.");
            if (action.Operation != "file.edit")
                throw new NotSupportedException(
                    "Only prepared source text operations have a backup contract.");
            WorkspaceMutationSourceIntegrity.VerifyCurrent(plan, action);

            // Reservation ID is deterministic; journal also rejects any second
            // receipt for this action or another reservation of its Turn.
            var id = WorkspaceSessionToolGateway.Hash(
                "mutation-reservation-v1\n" + plan.ProjectId + "\n" +
                plan.TaskId + "\n" + plan.TurnId + "\n" + action.Id +
                "\n" + plan.PreviewHash).Substring(0, 32);
            var receipt = new WorkspaceSessionMutationReceipt
            {
                Id = id,
                TurnId = plan.TurnId,
                ApprovalId = plan.ApprovalId,
                ActionId = action.Id,
                ToolId = action.ToolId,
                Operation = action.Operation,
                AdapterId = action.AdapterId,
                PreviewHash = plan.PreviewHash,
                SourcePath = action.SourcePath,
                DestinationPath = action.DestinationPath,
                ExpectedGuid = action.ExpectedGuid,
                ExpectedContentHash = action.ExpectedContentHash,
                ProposedChangeHash = action.ProposedChangeHash,
                BackupReference = "immutable-backup:" + plan.PreviewHash + ":" + action.Id,
                Status = "reserved",
                Detail = "Exact approval, prepared payload, source and .meta backup " +
                    "revalidated before durable journal reservation. No asset mutation yet.",
                Utc = DateTime.UtcNow.ToString("o")
            };
            // The Core store rechecks the current pending review and writes
            // GRANTED approval, RUNNING turn and RESERVED receipt in ONE
            // journal save under a single lock. No half-approved Task survives.
            // A revision conflict must be inspected; never auto-retry.
            var result = WorkspaceTaskSessionService.Store.ApproveAndReserveMutation(
                session.ProjectId, taskId, session.Revision,
                approval.Id, plan.PreviewHash, receipt);
            return result.MutationReceipts.Single(x => x.Id == id);
        }

        // Future native adapter completion endpoint: verify an already applied
        // mutation using imported GUID, exact source and .meta evidence only.
        // This endpoint never executes or retries an Asset write.
        internal static WorkspaceSessionMutationReceipt VerifyApplied(
            string taskId, string receiptId)
        {
            RequireIdleEditor();
            var session = WorkspaceTaskSessionService.Read(taskId);
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId ||
                session.Archived)
                throw new InvalidOperationException(
                    "Verification requires the current active Unity project.");
            var receipt = session.MutationReceipts.SingleOrDefault(x => x.Id == receiptId);
            if (receipt == null || receipt.Status != "applied")
                throw new InvalidOperationException(
                    "A journaled applied result is required before verification.");

            var evidence = WorkspaceMutationPostCommitVerifier.InspectApplied(
                session, receiptId);
            var verified = new WorkspaceSessionMutationReceipt
            {
                Id = receipt.Id, TurnId = receipt.TurnId,
                ApprovalId = receipt.ApprovalId, ActionId = receipt.ActionId,
                ToolId = receipt.ToolId, Operation = receipt.Operation,
                AdapterId = receipt.AdapterId, PreviewHash = receipt.PreviewHash,
                SourcePath = receipt.SourcePath,
                DestinationPath = receipt.DestinationPath,
                ExpectedGuid = receipt.ExpectedGuid,
                ExpectedContentHash = receipt.ExpectedContentHash,
                ProposedChangeHash = receipt.ProposedChangeHash,
                BackupReference = receipt.BackupReference,
                EvidenceReference = evidence.EvidenceReference,
                ResultGuid = evidence.ResultGuid,
                ResultContentHash = evidence.ResultSha256,
                Status = "verified",
                Detail = "Unity imported GUID, source SHA-256 and .meta matched the " +
                    "approved change. No gameplay correctness is asserted.",
                Utc = DateTime.UtcNow.ToString("o")
            };
            // A revision conflict leaves the receipt unapplied to journal;
            // saved evidence by itself is never an authorization or a commit.
            var result = WorkspaceTaskSessionService.Store.RecordMutation(
                session.ProjectId, taskId, session.Revision, verified);
            return result.MutationReceipts.Single(x => x.Id == receiptId);
        }

        // Finish only after the exact native file change was source-verified.
        // No Agent runtime or filesystem writer is invoked here.
        internal static WorkspaceTaskSessionSnapshot FinishVerified(
            string taskId, string receiptId)
        {
            RequireIdleEditor();
            if (WorkspaceTaskSessionRunner.Busy || WorkspaceAgentTurnRunner.Busy)
                throw new InvalidOperationException(
                    "Cannot finalize while another Agent turn is active.");
            var session = WorkspaceTaskSessionService.Read(taskId);
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId ||
                session.Archived || session.HasUnresolvedMutations)
                throw new InvalidOperationException(
                    "Verified transaction must belong to the active, settled project.");
            var receipt = session.MutationReceipts.SingleOrDefault(x => x.Id == receiptId);
            if (receipt == null || receipt.Status != "verified" ||
                !receipt.EvidenceReference.StartsWith("postcommit-sha256:", StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Finalization requires a persisted verified source-state receipt.");
            var digest = receipt.EvidenceReference.Substring("postcommit-sha256:".Length);
            if (digest.Length != 64 ||
                digest.Any(c => !(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')))
                throw new InvalidDataException("Invalid post-commit evidence fingerprint.");

            var evidencePath = Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution",
                "Verification", session.ProjectId, taskId, receipt.TurnId,
                receipt.Id, digest + ".txt");
            var evidenceFile = new FileInfo(evidencePath);
            if (!evidenceFile.Exists || evidenceFile.Length < 1 ||
                evidenceFile.Length > 32 * 1024 ||
                (evidenceFile.Attributes & FileAttributes.ReparsePoint) != 0 ||
                WorkspaceSessionToolGateway.Hash(File.ReadAllText(evidencePath)) != digest)
                throw new InvalidDataException("Original verification evidence is missing or changed.");

            var fresh = WorkspaceMutationPostCommitVerifier.InspectVerified(
                session, receiptId);
            if (!string.Equals(fresh.ResultGuid, receipt.ResultGuid,
                    StringComparison.OrdinalIgnoreCase) ||
                fresh.ResultSha256 != receipt.ResultContentHash)
                throw new InvalidDataException(
                    "Unity Asset changed after source verification; do not finalize.");

            var approval = session.Approvals.Single(x => x.Id == receipt.ApprovalId);
            if (approval.Decision != "granted" || approval.MutationScope == null ||
                approval.TurnId != receipt.TurnId)
                throw new InvalidOperationException("No approved native transaction exists.");
            var plan = session.Plans.Single(x => x.Revision == approval.PlanRevision);
            if (plan.WorkItemIds.Count != 1 ||
                session.MutationReceipts.Any(x => x.TurnId == receipt.TurnId &&
                    x.Id != receiptId))
                throw new InvalidOperationException("Multi-action finalization not supported.");
            var work = session.WorkItems.Single(x => x.Id == plan.WorkItemIds[0]);
            var turn = session.Turns.Single(x => x.Id == receipt.TurnId);
            if (turn.State != WorkspaceSessionTurnState.Running ||
                turn.ProviderId != "workspace.native.transaction")
                throw new InvalidOperationException("Native transaction Turn is not running.");

            turn.State = WorkspaceSessionTurnState.Completed;
            turn.ConversationId = "workspace-native-transaction";
            turn.ProviderTurnId = receipt.Id;
            turn.Summary = "Reviewed native file change verified at Unity source/GUID level. " +
                "Gameplay and higher-level Task goals have not been tested.";
            work.State = WorkspaceSessionWorkState.Verified;
            work.Summary = "Source/GUID post-commit readback verified; " +
                "runtime behavior and game correctness remain unverified.";
            work.Evidence = new List<string> { receipt.EvidenceReference };
            var message = new WorkspaceSessionMessage
            {
                Id = Guid.NewGuid().ToString("N"),
                Role = "assistant",
                TurnId = turn.Id,
                Text = "Source-level change verified: " + receipt.Operation + " " +
                    receipt.SourcePath + ". Unity imported GUID and content hash match. " +
                    "Gameplay and full project acceptance not verified.",
                Utc = DateTime.UtcNow.ToString("o"),
                Evidence = new List<string> { receipt.EvidenceReference }
            };
            var checkpoint = new WorkspaceSessionCheckpoint
            {
                Id = Guid.NewGuid().ToString("N"),
                Summary = "Native mutation Turn completed with source-level evidence only.",
                References = new List<string> { receipt.EvidenceReference }
            };
            return WorkspaceTaskSessionService.Store.FinishTurn(session.ProjectId,
                taskId, session.Revision, turn, message, work, checkpoint);
        }

        // A crash or adapter failure must not be interpreted as success.
        // Marking unknown is a journal-only transition that leaves the Task
        // blocked for explicit human inspection and reconciliation.
        internal static void MarkUnknown(string taskId, string receiptId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1600)
                throw new ArgumentException("A bounded reconciliation reason is required.");
            var session = WorkspaceTaskSessionService.Read(taskId);
            var prior = session.MutationReceipts.SingleOrDefault(x => x.Id == receiptId);
            if (prior == null || !prior.NeedsReconciliation ||
                (prior.Status != "reserved" && prior.Status != "applied"))
                throw new InvalidOperationException(
                    "Only a recorded reserved/applied mutation can become unknown.");
            var uncertain = new WorkspaceSessionMutationReceipt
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
                EvidenceReference = prior.EvidenceReference,
                ResultGuid = prior.ResultGuid,
                ResultContentHash = prior.ResultContentHash,
                Status = "unknown",
                Detail = reason + " No automatic retry or restore is permitted.",
                Utc = DateTime.UtcNow.ToString("o")
            };
            WorkspaceTaskSessionService.Store.RecordMutation(session.ProjectId,
                taskId, session.Revision, uncertain);
        }

        private static void RequireIdleEditor()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException(
                    "Transaction reservation requires idle Unity Edit Mode.");
        }
    }
}
