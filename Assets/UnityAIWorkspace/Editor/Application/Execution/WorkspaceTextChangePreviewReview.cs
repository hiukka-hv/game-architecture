using System;
using System.Linq;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Strictly read-only preflight of a prepared proposal. The synthetic
    // preview identity is never persisted as approval and cannot authorize writes.
    internal static class WorkspaceTextChangePreviewReview
    {
        internal static string Inspect(
            WorkspaceTaskSessionSnapshot session, WorkspaceTextChangeProposal proposal)
        {
            if (session == null || proposal == null)
                throw new ArgumentNullException(session == null ? nameof(session) : nameof(proposal));
            if (proposal.ProjectId != session.ProjectId ||
                proposal.TaskId != session.TaskId ||
                !session.Turns.Any(x => x.Id == proposal.TurnId))
                throw new InvalidOperationException("Proposal does not belong to this Task.");

            var bytes = WorkspacePreparedTextChanges.ReadVerified(
                proposal.ProjectId, proposal.TaskId, proposal.TurnId,
                proposal.ActionId, proposal.ProposedChangeHash);
            if (bytes.Length == 0)
                throw new InvalidOperationException("Prepared payload is empty.");

            if (proposal.Operation != "file.create" && proposal.Operation != "file.edit")
                throw new InvalidOperationException("Unknown proposal operation.");
            if (!WorkspaceMutationPreflight.IsTextFile(
                WorkspaceMutationPreflight.ExactGamePath(proposal.Path)))
                throw new InvalidOperationException("Unsupported proposal extension.");

            // A proposal preview is deliberately NOT the final approval preview:
            // it carries a non-executable synthetic approval ID and no permission grant.
            var action = new WorkspaceMutationAction(
                proposal.ActionId,
                WorkspaceTextChangeProposalTool.ToolId,
                proposal.Operation, proposal.Path,
                expectedGuid: proposal.ExpectedGuid,
                expectedContentHash: proposal.ExpectedContentHash,
                proposedChangeHash: proposal.ProposedChangeHash,
                adapterId: "unity.native");
            var preview = new WorkspaceMutationPlan(
                session.ProjectId, session.TaskId, proposal.TurnId,
                "preview-only", Math.Max(1, session.Plans.Count),
                new[] { action });
            var observed = WorkspaceMutationPreflight.Inspect(preview);
            var result = observed.Ready
                ? "Baseline matches the proposal's expected source state."
                : "Proposal is stale or invalid; re-plan before any approval.";
            var detail = observed.Ready
                ? string.Join("\n", observed.Findings)
                : string.Join("\n", observed.Errors);
            return result + "\n" + detail +
                "\nPrepared content SHA-256: " + proposal.ProposedChangeHash +
                "\nNo Unity Assets were modified. This is not an authorization to commit.";
        }
    }
}
