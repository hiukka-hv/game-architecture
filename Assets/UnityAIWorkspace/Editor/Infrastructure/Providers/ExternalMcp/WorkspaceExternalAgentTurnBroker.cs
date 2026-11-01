using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Inbound MCP dispatch of a provider turn, NOT a second Task or journal.
    // The caller's WorkspaceTaskCoordinator remains the only Task lifecycle owner.
    internal static class WorkspaceExternalAgentTurnBroker
    {
        private const int TimeoutSeconds = 300;
        private const int MaxReplyLength = 20000;
        private static readonly object Sync = new object();
        private static Pending current;

        private sealed class Pending
        {
            internal WorkspaceAgentTurnRequest Request;
            internal string TurnId;
            internal string ConversationId;
            internal string ClaimId;
            internal string AssignedClientId;
            internal string State = "pending";
            internal TaskCompletionSource<WorkspaceAgentTurnResult> Completion =
                new TaskCompletionSource<WorkspaceAgentTurnResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            internal CancellationTokenRegistration Cancellation;
            internal CancellationTokenSource Expiration = new CancellationTokenSource();
        }

        internal static bool Busy
        {
            get { lock (Sync) return current != null; }
        }

        internal static Task<WorkspaceAgentTurnResult> Begin(
            WorkspaceAgentTurnRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();
            if (!WorkspaceMcpService.Running)
                throw new InvalidOperationException("Workspace MCP listener is not running.");
            var selectedExecutor = WorkspaceMcpClientRegistry.SelectedExecutorId;
            if (!WorkspaceMcpClientRegistry.CanExecuteTurns(selectedExecutor) ||
                !WorkspaceExternalAgentClientPresence.IsRecentlyPolling(selectedExecutor))
                throw new InvalidOperationException(
                    "No authorized selected Agent executor has a recent poll.");
            if (string.IsNullOrWhiteSpace(request.Prompt) || request.Prompt.Length > 150000)
                throw new InvalidOperationException("Provider prompt exceeds safe MCP handoff limit.");

            var pending = new Pending
            {
                Request = request,
                TurnId = Guid.NewGuid().ToString("N"),
                ConversationId = "unity-mcp-" + Guid.NewGuid().ToString("N"),
                AssignedClientId = selectedExecutor
            };
            lock (Sync)
            {
                if (current != null)
                    throw new InvalidOperationException("External MCP provider is already handling a turn.");
                current = pending;
            }
            pending.Cancellation = cancellationToken.Register(() =>
                Abort(pending, "cancelled"));
            if (cancellationToken.IsCancellationRequested)
                Abort(pending, "cancelled");
            var ignored = ExpireAsync(pending);
            return pending.Completion.Task;
        }

        internal static object List(string clientId = null)
        {
            lock (Sync)
            {
                if (current == null || current.State != "pending" ||
                    (clientId != null && current.AssignedClientId != clientId))
                    return new object[0];
                return new object[] {
                    PlaytesterJson.Map("turnId", current.TurnId,
                        "taskId", current.Request.TaskId,
                        "moduleId", current.Request.ModuleId,
                        "state", "pending")
                };
            }
        }

        internal static object Claim(string turnId, string taskId, string moduleId,
            string clientId = null)
        {
            lock (Sync)
            {
                var p = Require(turnId, taskId, moduleId, clientId);
                if (p.State != "pending")
                    throw new InvalidOperationException(
                        "Turn was already claimed. Check status; do not claim twice.");
                p.ClaimId = Guid.NewGuid().ToString("N");
                p.State = "claimed";
                return PlaytesterJson.Map(
                    "turnId", p.TurnId, "taskId", p.Request.TaskId,
                    "moduleId", p.Request.ModuleId,
                    "claimId", p.ClaimId, "prompt", p.Request.Prompt,
                    "modelHint", p.Request.Model, "effortHint", p.Request.Effort,
                    "scope", "Agent response only; no Unity write permissions granted.",
                    "instructions", "Return the result via workspace_agent_turn_complete with this one-time claimId. Work is not retried automatically.");
            }
        }

        internal static object Status(string turnId, string taskId, string moduleId,
            string clientId = null)
        {
            lock (Sync)
            {
                if (current == null)
                    return PlaytesterJson.Map("state", "not_active",
                        "instructions", "Review the authoritative Task journal; do not replay a turn.");
                var p = Require(turnId, taskId, moduleId, clientId);
                return PlaytesterJson.Map("turnId", p.TurnId,
                    "taskId", p.Request.TaskId, "moduleId", p.Request.ModuleId,
                    "state", p.State, "claimTokenReturned", false);
            }
        }

        internal static object Complete(string turnId, string taskId, string moduleId,
            string claimId, string status, string content, string clientId = null)
        {
            Pending p;
            WorkspaceAgentTurnResult result;
            lock (Sync)
            {
                p = Require(turnId, taskId, moduleId, clientId);
                if (p.State != "claimed" ||
                    string.IsNullOrWhiteSpace(claimId) ||
                    !string.Equals(p.ClaimId, claimId, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "Turn is not claimed with the supplied claim token.");
                if (status != "completed" && status != "failed")
                    throw new ArgumentException("Status must be completed or failed.");
                if (content == null || content.Length > MaxReplyLength ||
                    (status == "completed" && string.IsNullOrWhiteSpace(content)))
                    throw new ArgumentException("Invalid bounded provider response.");
                result = new WorkspaceAgentTurnResult(
                    WorkspaceExternalMcpAgentProvider.Id, p.Request.TaskId,
                    p.Request.ModuleId, p.ConversationId, p.TurnId,
                    status, status == "completed" ? content : "",
                    status == "failed" ? content : "", false);
                // Clear BEFORE resuming the coordinator; result is exactly-once.
                p.State = status;
                current = null;
            }
            p.Cancellation.Dispose();
            p.Expiration.Cancel();
            p.Completion.TrySetResult(result);
            return PlaytesterJson.Map("taskId", taskId, "turnId", turnId,
                "state", "received", "verified", false,
                "instructions", "Result delivered to the one shared Task Coordinator. Inspect Task journal for final verification.");
        }

        private static Pending Require(string turnId, string taskId, string moduleId,
            string clientId)
        {
            var p = current;
            if (p == null || string.IsNullOrWhiteSpace(turnId) ||
                !string.Equals(p.TurnId, turnId, StringComparison.Ordinal) ||
                !string.Equals(p.Request.TaskId, taskId, StringComparison.Ordinal) ||
                !string.Equals(p.Request.ModuleId, moduleId, StringComparison.Ordinal) ||
                (clientId != null &&
                 !string.Equals(p.AssignedClientId, clientId, StringComparison.Ordinal)))
                throw new InvalidOperationException(
                    "Turn is unavailable, assigned to another client or correlation IDs do not match.");
            return p;
        }

        internal static void DisconnectClient(string clientId, string reason)
        {
            Pending pending;
            lock (Sync) pending = current != null &&
                string.Equals(current.AssignedClientId, clientId, StringComparison.Ordinal) ?
                current : null;
            if (pending != null) Abort(pending, reason);
        }

        internal static void Disconnect(string reason)
        {
            Pending pending;
            lock (Sync) pending = current;
            if (pending != null)
                Abort(pending, string.IsNullOrWhiteSpace(reason) ?
                    "transport_disconnected" : reason);
        }

        private static void Abort(Pending p, string reason)
        {
            lock (Sync)
            {
                if (!ReferenceEquals(current, p)) return;
                current = null;
                p.State = reason;
            }
            p.Expiration.Cancel();
            p.Completion.TrySetResult(new WorkspaceAgentTurnResult(
                WorkspaceExternalMcpAgentProvider.Id, p.Request.TaskId,
                p.Request.ModuleId, p.ConversationId, p.TurnId,
                "unknown", "", reason + "; do not replay automatically.", true));
        }

        private static async Task ExpireAsync(Pending p)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(TimeoutSeconds),
                    p.Expiration.Token);
                Abort(p, "timed_out");
            }
            catch (OperationCanceledException) { }
            finally { p.Expiration.Dispose(); }
        }
    }
}
