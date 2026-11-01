using System;
using System.Linq;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Read-only Task continuity diagnostics. This class never reconnects,
    // dispatches, replays, acknowledges or changes a Task journal.
    internal static class WorkspaceTaskContinuityInspector
    {
        internal static string Describe(WorkspaceTaskSessionSnapshot session)
        {
            if (session == null)
                throw new ArgumentNullException(nameof(session));
            if (session.ProjectId != WorkspaceProjectIdentity.ProjectId)
                return "This Task belongs to another Unity project; no continuation is permitted.";

            var provider = WorkspaceAgentProviderHost.Available.FirstOrDefault(x =>
                x.ProviderId == session.Info.ProviderId);
            var providerStatus = provider == null ?
                "Not installed" :
                WorkspaceAgentConnectionStatus.From(provider).Label;
            var selected = WorkspaceAgentSettings.ProviderId == session.Info.ProviderId;
            var latest = session.Events.LastOrDefault(x =>
                x.Kind == WorkspaceSessionEventKind.TurnRecorded ||
                x.Kind == WorkspaceSessionEventKind.TurnAbandoned)?.Turn;
            var pendingTools = latest == null ? 0 :
                session.ToolReceipts.Count(x => x.TurnId == latest.Id &&
                    (x.Disposition == "reserved" || x.Disposition == "unknown"));
            var pendingMutations = session.MutationReceipts.Count(x =>
                x.NeedsReconciliation);
            var correlation = latest == null ? "no previous turn" :
                "Turn: " + latest.State + "; provider thread: " +
                (string.IsNullOrEmpty(latest.ConversationId) ? "unbound" : "saved") +
                "; provider turn: " +
                (string.IsNullOrEmpty(latest.ProviderTurnId) ? "unbound" : "saved");

            var head = "Provider: " + session.Info.ProviderId + " (" + providerStatus + ")" +
                (selected ? "" : " — select this Provider in Agent settings") +
                "\nSaved correlation: " + correlation +
                "\nUnsettled Tool calls: " + pendingTools +
                "; unsettled project mutations: " + pendingMutations + ".\n";
            if (pendingMutations > 0)
                return head +
                    "Review each project mutation receipt and readback first. " +
                    "Reconnecting an Agent does not verify or undo file changes. " +
                    "Do not replay the prior operation.";
            if (session.RequiresReview)
                return head +
                    "The previous Turn ended without a verified terminal result. " +
                    "Check the Provider and saved Tool receipts, then use " +
                    "'Close tracking · outcome unverified' with an explanation. " +
                    "Only new requests receive another approval; no automatic retry.";
            if (session.Archived)
                return head + "Restore the archived Task before continuing.";
            if (session.HasRunningTurn)
                return head + "A Task Turn is still running. Do not start another.";
            if (session.Approvals.Any(x => x.Decision == "pending"))
                return head + "Resolve the pending review before preparing another plan.";
            if (session.PendingMessages.Count > 0)
                return head + (provider != null && provider.CanStartTurn && selected ?
                    "Provider is available. Review the queued request before dispatching another Turn." :
                    "Reconnect or select this Task's Provider, then review the queued request.");
            return head +
                "The last Turn is settled. Add a follow-up request to continue " +
                "this Task without replaying old requests." +
                (provider is IWorkspaceAgentToolSession ? "" :
                    " This Provider uses saved Task history for each separate read-only reply.");
        }
    }
}
