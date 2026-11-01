using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Tasking;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Prepares a separate Task approval containing an exact immutable mutation
    // manifest. This service NEVER grants the approval or executes project writes.
    internal static class WorkspaceMutationReviewPlanner
    {
        // Native commit identity is registered for authorization only.
        // Execution is exposed exclusively through explicit human Task review.
        internal const string PendingCommitToolId = "workspace_commit_text_change";

        // Host receipt output is structured evidence. Substring matches could
        // accidentally bind a proposal to an unrelated result or quoted text.
        private static bool ExactProposalReceipt(string content,
            WorkspaceTextChangeProposal proposal)
        {
            try
            {
                var fields = PlaytesterJson.Parse(content) as Dictionary<string, object>;
                if (fields == null) return false;
                return StringField(fields, "status") == "proposed-not-applied" &&
                    StringField(fields, "actionId") == proposal.ActionId &&
                    StringField(fields, "path") == proposal.Path &&
                    StringField(fields, "operation") == proposal.Operation &&
                    StringField(fields, "expectedGuid") == (proposal.ExpectedGuid ?? "") &&
                    StringField(fields, "expectedSourceSha256") ==
                        (proposal.ExpectedContentHash ?? "") &&
                    StringField(fields, "proposedContentSha256") ==
                        proposal.ProposedChangeHash;
            }
            catch (ArgumentException) { return false; }
        }

        private static string StringField(Dictionary<string, object> fields, string key)
        {
            return fields.TryGetValue(key, out var value) && value is string text ?
                text : null;
        }

        internal static WorkspaceTaskSessionSnapshot Prepare(string taskId, string proposalId)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Mutation review requires idle Edit Mode.");
            var session = WorkspaceTaskSessionService.Read(taskId);
            if (session.Archived || session.RequiresReview || session.HasRunningTurn ||
                session.HasUnresolvedMutations ||
                WorkspaceTaskSessionRunner.Busy || WorkspaceAgentTurnRunner.Busy)
                throw new InvalidOperationException("Resolve active or unknown Task turns before reviewing changes.");
            if (session.PendingMessages.Count != 0)
                throw new InvalidOperationException(
                    "Queue contains other requests. Review/withdraw them before preparing a separate mutation scope.");
            if (session.Approvals.Any(x => x.Decision == "pending"))
                throw new InvalidOperationException(
                    "Decline the previous pending Task review before preparing another one.");

            var proposal = WorkspaceTextChangeProposalTool.List(taskId)
                .SingleOrDefault(x => x.ActionId == proposalId);
            if (proposal == null || proposal.ProjectId != session.ProjectId ||
                proposal.TaskId != taskId || !session.Turns.Any(x =>
                    x.Id == proposal.TurnId && x.State == WorkspaceSessionTurnState.Completed))
                throw new InvalidOperationException("Only proposals from a completed Task turn may be reviewed.");
            if (proposal.Operation != "file.create" && proposal.Operation != "file.edit")
                throw new InvalidOperationException("Unsupported proposed file action.");
            if (proposal.ProposedChangeHash == proposal.ExpectedContentHash)
                throw new InvalidOperationException("No proposed content change.");

            // The proposal must originate from the host Tool receipt in this Task,
            // not an arbitrary JSON file placed in WorkspaceData.
            var original = session.ToolReceipts.FirstOrDefault(x =>
                x.TurnId == proposal.TurnId &&
                x.ToolId == WorkspaceTextChangeProposalTool.ToolId &&
                x.Disposition == "executed" &&
                x.Content != null &&
                x.ContentHash == WorkspaceSessionToolGateway.Hash(x.Content) &&
                ExactProposalReceipt(x.Content, proposal));
            if (original == null)
                throw new InvalidOperationException("Proposal lacks a matching completed host Tool receipt.");

            var bytes = WorkspacePreparedTextChanges.ReadVerified(
                session.ProjectId, taskId, proposal.TurnId,
                proposal.ActionId, proposal.ProposedChangeHash);
            var text = new UTF8Encoding(false, true).GetString(bytes);
            var reviewId = Guid.NewGuid().ToString("N");
            var newTurnId = Guid.NewGuid().ToString("N");
            var newRevision = session.Plans.Count + 1;
            var operation = proposal.Operation;
            var action = new WorkspaceMutationAction(proposal.ActionId,
                PendingCommitToolId, operation, proposal.Path,
                expectedGuid: proposal.ExpectedGuid,
                expectedContentHash: proposal.ExpectedContentHash,
                proposedChangeHash: proposal.ProposedChangeHash,
                adapterId: "unity.native");
            var plan = new WorkspaceMutationPlan(session.ProjectId, taskId,
                newTurnId, reviewId, newRevision, new[] { action });
            var check = WorkspaceMutationPreflight.Inspect(plan);
            if (!check.Ready)
                throw new InvalidOperationException(
                    "Proposed file baseline is stale: " + string.Join("; ", check.Errors));

            // Copy the content-addressed payload into the new reviewed turn.
            // This is still WorkspaceData-only; game Assets are not modified.
            var carriedHash = WorkspacePreparedTextChanges.Prepare(
                session.ProjectId, taskId, newTurnId, action.Id, text);
            if (carriedHash != action.ProposedChangeHash)
                throw new InvalidDataException("Proposal payload changed while preparing review.");

            var folder = Path.GetDirectoryName(proposal.Path).Replace('\\', '/');
            if (!folder.StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("Review scope requires a bounded Assets subfolder.");
            var scope = new WorkspaceSessionMutationScope
            {
                PreviewHash = plan.PreviewHash,
                AdapterId = action.AdapterId,
                Operations = new List<string> { operation },
                AssetRoots = new List<string> { folder },
                ActionCount = 1,
                Actions = new List<WorkspaceSessionMutationAction>
                {
                    new WorkspaceSessionMutationAction
                    {
                        Id = action.Id, ToolId = action.ToolId,
                        Operation = action.Operation, AdapterId = action.AdapterId,
                        SourcePath = action.SourcePath, DestinationPath = action.DestinationPath,
                        ExpectedGuid = action.ExpectedGuid,
                        ExpectedContentHash = action.ExpectedContentHash,
                        ProposedChangeHash = action.ProposedChangeHash
                    }
                }
            };
            var message = "Review a prepared source change only; no execution: " +
                action.Operation + " " + action.SourcePath +
                ". Preview SHA-256: " + plan.PreviewHash;
            var request = new WorkspaceSessionMessage
            {
                Id = Guid.NewGuid().ToString("N"),
                Role = "user", RequestKind = "work",
                Text = message, Utc = DateTime.UtcNow.ToString("o")
            };
            var work = new WorkspaceSessionWorkItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = "Review text change without applying",
                State = WorkspaceSessionWorkState.Planned,
                Summary = "Immutable source preview only; commit capability is not registered."
            };
            var reviewPlan = new WorkspaceSessionPlan
            {
                Revision = newRevision,
                ChangeReason = "Prepared text proposal " + proposal.ActionId,
                WorkItemIds = new List<string> { work.Id },
                Description = "SEPARATE MUTATION REVIEW — NOT AN EXECUTION APPROVAL\n" +
                    "Operation: " + action.Operation + "\nFile: " + action.SourcePath +
                    "\nAdapter: " + action.AdapterId +
                    "\nExpected GUID: " + (action.ExpectedGuid ?? "") +
                    "\nBefore SHA-256: " + (action.ExpectedContentHash ?? "") +
                    "\nAfter SHA-256: " + action.ProposedChangeHash +
                    "\nPreview SHA-256: " + plan.PreviewHash +
                    "\nRationale: " + proposal.Rationale +
                    "\nPreview:\n" + proposal.Preview +
                    "\nActual commit is unavailable until a trusted write adapter is installed."
            };
            var review = new WorkspaceSessionApproval
            {
                Id = reviewId, TurnId = newTurnId,
                PlanRevision = newRevision,
                // One atomic append: Message, WorkItem and Plan precede the approval.
                ContextRevision = session.Revision + 3,
                Decision = "pending",
                ExpiresUtc = DateTime.UtcNow.AddMinutes(20).ToString("o"),
                ToolIds = new List<string> { PendingCommitToolId },
                InputMessageIds = new List<string> { request.Id },
                MutationScope = scope,
                Reason = "Review only. Native project commit is not enabled and cannot be approved here."
            };
            // Do not leave half-created review records after a domain reload.
            return WorkspaceTaskSessionService.Store.PrepareMutationReview(
                session.ProjectId, taskId, session.Revision,
                request, work, reviewPlan, review);
        }
    }
}
