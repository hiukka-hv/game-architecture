using System;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Read-only Chat routes through an optional provider-owned inquiry path.
    // Other Agents use their normal turn contract. No model or transport
    // implementation is hard-coded into the shared Chat gateway.
    internal static class WorkspaceChatProviderGateway
    {
        internal static bool SupportsChat(IWorkspaceAgentProvider provider) =>
            provider is IWorkspaceAgentProviderFeatures features &&
            features.SupportsInteractiveChat;

        internal static bool CanSend =>
            SupportsChat(WorkspaceAgentProviderHost.Active) &&
            WorkspaceAgentProviderHost.Active.CanStartTurn &&
            !WorkspaceAgentTurnRunner.Busy;

        internal static Task<WorkspaceAgentTurnResult> RunAsync(
            string messageId, string prompt, string model, string effort,
            CancellationToken cancellationToken)
        {
            var provider = WorkspaceAgentProviderHost.Active;
            var request = new WorkspaceAgentTurnRequest(
                messageId, "workspace-chat", prompt, model, effort);
            return RunForProviderAsync(provider, request, cancellationToken);
        }

        // Testable without changing the active Agent or contacting a real model.
        internal static Task<WorkspaceAgentTurnResult> RunForProviderAsync(
            IWorkspaceAgentProvider provider, WorkspaceAgentTurnRequest request,
            CancellationToken cancellationToken)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (request == null || request.ModuleId != "workspace-chat")
                throw new ArgumentException("A Workspace Chat request is required.");
            if (!SupportsChat(provider))
                throw new InvalidOperationException(
                    "The selected Agent Provider does not support Workspace Chat.");
            if (!provider.CanStartTurn)
                throw new InvalidOperationException(provider.Status);
            cancellationToken.ThrowIfCancellationRequested();
            WorkspaceAgentModelSelection.Validate(provider, request.Model, request.Effort);
            if (provider is IWorkspaceAgentReadOnlyChat inquiry)
                return WorkspaceAgentTurnRunner.RunAsync(provider, request,
                    cancellationToken, () => inquiry.RunReadOnlyChatAsync(
                        request, cancellationToken));
            return WorkspaceAgentTurnRunner.RunAsync(provider, request,
                cancellationToken);
        }
    }
}
