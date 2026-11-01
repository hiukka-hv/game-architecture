using System;
using System.Collections.Generic;
using System.Linq;
using UnityAIWorkspace.Core.Capabilities;

namespace UnityAIWorkspace.Core.Permissions
{
    public sealed class WorkspaceToolPermissionResult
    {
        public bool Allowed { get; }
        public string Reason { get; }

        internal WorkspaceToolPermissionResult(bool allowed, string reason)
        {
            Allowed = allowed;
            Reason = reason;
        }
    }

    public static class WorkspaceToolPermissionPolicy
    {
        public static WorkspaceToolPermissionResult Evaluate(
            WorkspaceToolCapability tool, IEnumerable<string> approvedToolIds)
        {
            if (tool == null)
                return Denied("Tool has no registered capability declaration.");
            if (approvedToolIds == null ||
                !approvedToolIds.Contains(tool.ToolId, StringComparer.Ordinal))
                return Denied("Tool is not included in the approved Task scope.");

            switch (tool.Risk)
            {
                case WorkspaceToolRisk.ReadOnly:
                case WorkspaceToolRisk.WorkspaceData:
                    return new WorkspaceToolPermissionResult(true, "");

                case WorkspaceToolRisk.ProjectMutation:
                case WorkspaceToolRisk.RuntimeExecution:
                case WorkspaceToolRisk.ExternalSideEffect:
                    return Denied("This Tool requires a trusted target-scoped execution grant. " +
                        "The current read-only Task approval cannot authorize this risk.");

                default:
                    return Denied("Unknown Tool risk. Execution denied.");
            }
        }

        // This overload is for future mutating adapters. The caller MUST first
        // load and validate the grant against a journaled, user-approved Task
        // event; an Agent-provided grant is never an authorization source.
        public static WorkspaceToolPermissionResult EvaluateProjectMutation(
            WorkspaceToolCapability tool, IEnumerable<string> approvedToolIds,
            WorkspaceExecutionGrant grant, string projectId, string taskId,
            string turnId, string approvalId, int planRevision,
            string previewHash, string operation, params string[] affectedPaths)
        {
            if (tool == null || tool.Risk != WorkspaceToolRisk.ProjectMutation)
                return Denied("Tool is not a registered project mutation capability.");
            if (approvedToolIds == null ||
                !approvedToolIds.Contains(tool.ToolId, StringComparer.Ordinal))
                return Denied("Tool is not in this Task approval.");
            if (grant == null)
                return Denied("No trusted target-scoped grant is attached to this Task.");
            if (grant.ProjectId != projectId || grant.TaskId != taskId ||
                grant.TurnId != turnId || grant.ApprovalId != approvalId ||
                grant.PlanRevision != planRevision ||
                !string.Equals(grant.PreviewHash, previewHash, StringComparison.Ordinal) ||
                grant.ExpiresUtc <= DateTime.UtcNow)
                return Denied("Execution identity, preview fingerprint or expiry mismatch.");
            if (string.IsNullOrWhiteSpace(operation) ||
                affectedPaths == null || affectedPaths.Length < 1 ||
                affectedPaths.Length > 2 || affectedPaths.Any(x => !grant.Permits(operation, x)))
                return Denied("Operation or asset targets are outside the approved scope.");
            return new WorkspaceToolPermissionResult(true, "");
        }

        private static WorkspaceToolPermissionResult Denied(string reason) =>
            new WorkspaceToolPermissionResult(false, reason);
    }
}
