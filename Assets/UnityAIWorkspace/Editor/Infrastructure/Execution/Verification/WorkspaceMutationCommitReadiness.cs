using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityAIWorkspace.Core.Capabilities;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Read-only status of a proposed transaction. NEVER grants a write approval,
    // reserves a mutation receipt or writes a Unity asset.
    internal static class WorkspaceMutationCommitReadiness
    {
        internal static string Describe(string taskId, string approvalId)
        {
            var report = new StringBuilder("TRANSACTION READINESS · READ-ONLY\n");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                return report.Append("[BLOCKED] Unity Editor is not idle in Edit Mode.\n")
                    .Append("No Unity Assets were changed.").ToString();

            var session = WorkspaceTaskSessionService.Read(taskId);
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId)
                return report.Append("[BLOCKED] Task belongs to another Unity project.\n")
                    .Append("No Unity Assets were changed.").ToString();
            var approval = session.Approvals.SingleOrDefault(x => x.Id == approvalId);
            if (approval == null || approval.MutationScope == null)
                return report.Append("[BLOCKED] No journaled mutation review found.\n")
                    .Append("No Unity Assets were changed.").ToString();

            var failures = new List<string>();
            var confirmations = new List<string>();
            WorkspaceMutationPlan plan;
            try
            {
                plan = approval.MutationScope.VerifiedPlan(
                    session.ProjectId, session.TaskId, approval);
                confirmations.Add("Task journal contains an exact hash-verified action manifest.");
            }
            catch (Exception ex) when (ex is ArgumentException ||
                ex is InvalidOperationException)
            {
                return report.Append("[BLOCKED] Invalid manifest: ")
                    .Append(ex.Message).Append("\nNo Unity Assets were changed.").ToString();
            }

            if (session.Archived || session.HasUnresolvedMutations ||
                session.HasRunningTurn || session.StopRequested(plan.TurnId))
                failures.Add("Task has unresolved, running, stopped or archived work.");
            if (approval.Decision != "pending")
                failures.Add("Mutation review is no longer pending.");
            if (session.Revision != approval.ContextRevision + 1 ||
                approval.PlanRevision != session.Plans.Last().Revision)
                failures.Add("Task context/plan revision changed after review.");
            if (!DateTime.TryParse(approval.ExpiresUtc, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var expires) ||
                expires.ToUniversalTime() <= DateTime.UtcNow)
                failures.Add("Mutation review has expired.");

            foreach (var action in plan.Actions)
            {
                if (plan.Actions.Count != 1 || action.Operation != "file.edit")
                {
                    failures.Add("Native execution supports one existing text edit only.");
                }
                try
                {
                    var observation = WorkspaceMutationSourceIntegrity.VerifyCurrent(plan, action);
                    confirmations.Add(action.Id + ": " + observation);
                }
                catch (Exception ex) when (ex is IOException ||
                    ex is ArgumentException || ex is InvalidOperationException ||
                    ex is NotSupportedException)
                {
                    failures.Add(action.Id + ": source, payload or backup integrity failed: " +
                        ex.Message);
                }

                var registered = WorkspaceSessionToolCatalog.Registry.ByTool(action.ToolId);
                if (registered == null || !registered.Available ||
                    registered.Risk != WorkspaceToolRisk.ProjectMutation ||
                    registered.AdapterId != action.AdapterId)
                    failures.Add(action.Id +
                        ": matching trusted ProjectMutation adapter not registered.");
                else
                    confirmations.Add(action.Id + ": capability registration matches adapter.");
            }

            // Never turn diagnostics into an "execute" affordance: even if every
            // static check passes, approval/commit/recovery need a separate
            // privileged transaction coordinator.
            foreach (var check in confirmations)
                report.Append("[PASS] ").Append(check).Append('\n');
            foreach (var failure in failures)
                report.Append("[BLOCKED] ").Append(failure).Append('\n');
            report.Append("[DISABLED] No grant/commit is created by this inspection. ")
                .Append("A separate user-approved transaction executor with durable ")
                .Append("receipts and post-commit verification is required.\n")
                .Append("No Unity Assets were changed.");
            return report.ToString();
        }
    }
}
