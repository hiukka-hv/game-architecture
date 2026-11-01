using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityAIWorkspace.Core.Capabilities;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Permissions;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Trusted boundary: reconstruct a grant ONLY from the loaded Task journal.
    // Never accept an Agent-provided grant or adapter override. The returned grant
    // is an input to a later, separate commit transaction; no writes happen here.
    internal static class WorkspaceMutationAuthorization
    {
        internal static WorkspaceExecutionGrant ResolveFromJournal(
            WorkspaceTaskSessionSnapshot session, WorkspaceMutationPlan plan)
        {
            if (session == null || plan == null)
                throw new ArgumentNullException(session == null ? nameof(session) : nameof(plan));
            if (session.ProjectId != plan.ProjectId || session.TaskId != plan.TaskId ||
                session.Archived || session.StopRequested(plan.TurnId))
                throw new InvalidOperationException("Task identity or active state changed.");

            var approval = session.Approvals.SingleOrDefault(x => x.Id == plan.ApprovalId);
            var turn = session.Turns.SingleOrDefault(x => x.Id == plan.TurnId);
            if (approval == null || approval.Decision != "granted" ||
                approval.MutationScope == null || approval.TurnId != plan.TurnId ||
                approval.PlanRevision != plan.PlanRevision ||
                turn == null || turn.State != WorkspaceSessionTurnState.Running)
                throw new InvalidOperationException("No active journal-approved mutation scope.");

            var scope = approval.MutationScope;
            var reviewed = scope.VerifiedPlan(session.ProjectId, session.TaskId, approval);
            if (reviewed.PreviewHash != plan.PreviewHash ||
                reviewed.Actions.Count != plan.Actions.Count)
                throw new InvalidOperationException("Mutation preview differs from journal.");
            for (var index = 0; index < plan.Actions.Count; index++)
            {
                var expected = scope.Actions[index];
                var actual = plan.Actions[index];
                if (expected.Id != actual.Id ||
                    expected.ToolId != actual.ToolId ||
                    expected.Operation != actual.Operation ||
                    expected.SourcePath != actual.SourcePath ||
                    (expected.DestinationPath ?? "") != actual.DestinationPath ||
                    (expected.ExpectedGuid ?? "") != actual.ExpectedGuid ||
                    (expected.ExpectedContentHash ?? "") != actual.ExpectedContentHash ||
                    expected.ProposedChangeHash != actual.ProposedChangeHash ||
                    expected.AdapterId != actual.AdapterId)
                    throw new InvalidOperationException("Mutating action changed after review.");
            }
            if (scope.PreviewHash != plan.PreviewHash ||
                scope.ActionCount != plan.Actions.Count ||
                plan.Actions.Any(x => x.AdapterId != scope.AdapterId))
                throw new InvalidOperationException(
                    "Reviewed mutation fingerprint, operation count or adapter changed.");
            var expires = DateTime.Parse(approval.ExpiresUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind).ToUniversalTime();
            var grant = new WorkspaceExecutionGrant(
                session.ProjectId, session.TaskId, plan.TurnId, approval.Id,
                plan.PlanRevision, scope.PreviewHash, expires, scope.Operations,
                scope.AssetRoots);

            foreach (var action in plan.Actions)
            {
                var registered = WorkspaceSessionToolCatalog.Registry.ByTool(action.ToolId);
                if (registered == null || !registered.Available ||
                    registered.AdapterId != scope.AdapterId ||
                    registered.Risk != WorkspaceToolRisk.ProjectMutation)
                    throw new InvalidOperationException(
                        "Mutation operation has no matching trusted registered adapter.");
                var paths = string.IsNullOrEmpty(action.DestinationPath)
                    ? new[] { action.SourcePath }
                    : new[] { action.SourcePath, action.DestinationPath };
                var declaration = new WorkspaceToolCapability(
                    registered.ToolId, registered.CapabilityId, registered.Risk);
                var result = WorkspaceToolPermissionPolicy.EvaluateProjectMutation(
                    declaration, approval.ToolIds, grant, session.ProjectId,
                    session.TaskId, plan.TurnId, approval.Id, plan.PlanRevision,
                    plan.PreviewHash, action.Operation, paths);
                if (!result.Allowed)
                    throw new InvalidOperationException(result.Reason);
            }
            return grant;
        }
    }
}
