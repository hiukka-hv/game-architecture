using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityAIWorkspace.Core.Capabilities;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Only the explicit human review surface invokes this adapter. It is absent
    // from Agent tool discovery and cannot accept agent-supplied grants.
    internal static class WorkspaceNativeTextCommitAdapter
    {
        internal static readonly WorkspaceCapabilityRegistration Registration =
            new WorkspaceCapabilityRegistration(
                WorkspaceMutationReviewPlanner.PendingCommitToolId,
                "workspace.text.edit", "unity.native", WorkspaceToolRisk.ProjectMutation,
                "Commit one explicitly reviewed existing text file from the Task UI.");

        internal static void Apply(string taskId, string approvalId, string previewHash)
        {
            WorkspaceTaskSessionSnapshot session = WorkspaceTaskSessionService.Read(taskId);
            WorkspaceSessionApproval approval = session.Approvals.Single(x => x.Id == approvalId);
            if (approval.MutationScope == null || approval.MutationScope.PreviewHash != previewHash)
            {
                throw new InvalidOperationException("Displayed mutation review has changed.");
            }
            var plan = approval.MutationScope.VerifiedPlan(session.ProjectId, taskId, approval);
            if (plan.Actions.Count != 1 || plan.Actions[0].Operation != "file.edit" ||
                plan.Actions[0].ToolId != Registration.ToolId ||
                plan.Actions[0].AdapterId != Registration.AdapterId)
            {
                throw new NotSupportedException("Only one reviewed existing text edit is supported.");
            }
            var action = plan.Actions[0];
            byte[] payload = WorkspacePreparedTextChanges.ReadVerified(
                plan.ProjectId, taskId, plan.TurnId, action.Id, action.ProposedChangeHash);
            WorkspaceSessionMutationReceipt receipt =
                WorkspaceMutationTransactionCoordinator.ReserveApproved(taskId, approvalId);
            string temporary = null;
            try
            {
                session = WorkspaceTaskSessionService.Read(taskId);
                WorkspaceMutationAuthorization.ResolveFromJournal(session, plan);
                WorkspaceMutationSourceIntegrity.VerifyCurrent(plan, action);
                string path = WorkspaceMutationPreflight.PhysicalPath(
                    WorkspaceMutationPreflight.ExactGamePath(action.SourcePath));
                // Stage outside Assets on the project filesystem, then replace atomically.
                // The original .meta is never replaced or regenerated.
                string staging = Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution", "Staging");
                Directory.CreateDirectory(staging);
                temporary = Path.Combine(staging, Guid.NewGuid().ToString("N") + ".tmp");
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None))
                {
                    stream.Write(payload, 0, payload.Length);
                    stream.Flush(true);
                }
                WorkspaceMutationSourceIntegrity.VerifyCurrent(plan, action);
                File.Replace(temporary, path, null);
                temporary = null;
                receipt.Status = "applied";
                receipt.ResultGuid = action.ExpectedGuid;
                receipt.ResultContentHash = WorkspacePreparedTextChanges.Hash(File.ReadAllBytes(path));
                receipt.Detail = "Native text replacement completed; import verification is pending.";
                receipt.Utc = DateTime.UtcNow.ToString("o");
                session = WorkspaceTaskSessionService.Read(taskId);
                WorkspaceTaskSessionService.Store.RecordMutation(session.ProjectId,
                    taskId, session.Revision, receipt);
                AssetDatabase.ImportAsset(action.SourcePath, ImportAssetOptions.ForceUpdate);
                // Compilation can reload the domain. Persisted applied receipts
                // remain visible for explicit verification after the import.
            }
            catch (Exception error)
            {
                try
                {
                    WorkspaceMutationTransactionCoordinator.MarkUnknown(taskId, receipt.Id,
                        "Native edit or import did not complete: " + error.GetType().Name);
                }
                catch (Exception journalError)
                {
                    throw new AggregateException(
                        "Inspect the durable reservation before continuing; never replay the write.",
                        error, journalError);
                }
                throw;
            }
            finally
            {
                if (temporary != null && File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }
    }
}
