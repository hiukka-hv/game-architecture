using System;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Provider-independent, one-turn-at-a-time execution boundary for Workspace
    // Chat and Task execution. The Task session remains the work owner.
    // This runner never starts a runtime, logs in, writes a journal or retries.
    internal static class WorkspaceAgentTurnRunner
    {
        private static readonly object Sync = new object();
        private static string activeKey;
        private static string activeProvider;

        internal static bool Busy
        {
            get { lock (Sync) return activeKey != null; }
        }

        internal static string Status
        {
            get
            {
                lock (Sync)
                    return activeKey == null ? "Idle" :
                        "Running one " + activeProvider + " Agent turn";
            }
        }

        internal static Task<WorkspaceAgentTurnResult> RunAsync(
            IWorkspaceAgentProvider provider, WorkspaceAgentTurnRequest request,
            CancellationToken cancellationToken)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            return RunAsync(provider, request, cancellationToken,
                () => provider.RunTurnAsync(request, cancellationToken));
        }

        // Codex Chat retains the existing isolated read-only inquiry method;
        // other providers use RunTurnAsync. Both use the same turn guard.
        internal static async Task<WorkspaceAgentTurnResult> RunAsync(
            IWorkspaceAgentProvider provider, WorkspaceAgentTurnRequest request,
            CancellationToken cancellationToken,
            Func<Task<WorkspaceAgentTurnResult>> invoke)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (invoke == null) throw new ArgumentNullException(nameof(invoke));
            cancellationToken.ThrowIfCancellationRequested();
            if (!provider.CanStartTurn)
                throw new InvalidOperationException(
                    "Agent is not ready: " + provider.Status);
            var key = Guid.NewGuid().ToString("N");
            lock (Sync)
            {
                if (activeKey != null)
                    throw new InvalidOperationException(
                        "Another Workspace Agent turn is running. Do not dispatch twice.");
                activeKey = key;
                activeProvider = provider.ProviderId;
            }

            try
            {
                // Do not retry after any exception: the external outcome may
                // already be unknown. The caller must review the Journal/Chat.
                cancellationToken.ThrowIfCancellationRequested();
                var response = await invoke();
                if (response == null ||
                    !string.Equals(response.ProviderId, provider.ProviderId,
                        StringComparison.Ordinal) ||
                    !string.Equals(response.TaskId, request.TaskId,
                        StringComparison.Ordinal) ||
                    !string.Equals(response.ModuleId, request.ModuleId,
                        StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "Agent response correlation mismatch. Outcome requires review.");
                // Cancellation is a request. Preserve a correlated terminal result even
                // when it races with Stop; the caller records interrupted/unknown explicitly.
                return response;
            }
            finally
            {
                lock (Sync)
                {
                    if (activeKey == key)
                    {
                        activeKey = null;
                        activeProvider = null;
                    }
                }
            }
        }
    }
}
