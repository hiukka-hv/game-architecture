using System;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Claude is an independent direct CLI Agent. The shared MCP server can
    // remain stopped, or serve other clients, without affecting this provider.
    internal sealed class WorkspaceClaudeCliAgentProvider :
        IWorkspaceAgentProvider, IWorkspaceAgentProviderFeatures,
        IWorkspaceAgentConnectionState, IWorkspaceAgentReadOnlyChat,
        IWorkspaceAgentOperationalCapabilities
    {
        internal const string Id = "claude";
        public string ProviderId => Id;
        public string DisplayName => "Claude";
        public WorkspaceAgentTransportKind Transport => WorkspaceAgentTransportKind.LocalProcess;
        public bool SupportsModelSelection => false;
        public bool SupportsEffortSelection => false;
        public bool SupportsInteractiveChat => true;
        public bool SupportsTaskTurns => true;
        public bool RequiresClientPoll => false;
        public bool SupportsStreaming => false;
        // Token-based termination exists, but its end-to-end outcome is unverified.
        public bool SupportsCancellation => false;
        public bool RequiresAuthentication => true;
        // CLI authentication checks are explicit in Claude Setup, not automatic.
        public bool CanRefreshStatus => false;
        public void RefreshStatus() =>
            throw new NotSupportedException("Use Claude Setup for CLI sign-in checks.");
        public bool CanStartTurn => WorkspaceClaudeCliRuntime.CanStart;
        public string Status => WorkspaceClaudeCliRuntime.Status;
        public WorkspaceAgentConnectionSnapshot Connection =>
            new WorkspaceAgentConnectionSnapshot(
                WorkspaceClaudeCliRuntime.CheckingOrRunning ?
                    WorkspaceAgentConnectionPhase.Busy :
                WorkspaceClaudeCliRuntime.CanStart ?
                    WorkspaceAgentConnectionPhase.Ready :
                    WorkspaceAgentConnectionPhase.Disconnected,
                WorkspaceClaudeCliRuntime.CheckingOrRunning ? "Checking / running" :
                WorkspaceClaudeCliRuntime.CanStart ? "CLI authenticated" : "Check sign-in",
                Status);

        public Task<WorkspaceAgentTurnResult> RunTurnAsync(
            WorkspaceAgentTurnRequest request, CancellationToken token) =>
            WorkspaceClaudeCliRuntime.RunReadOnlyAsync(request, token);

        public Task<WorkspaceAgentTurnResult> RunReadOnlyChatAsync(
            WorkspaceAgentTurnRequest request, CancellationToken token)
        {
            if (request == null || request.ModuleId != "workspace-chat")
                throw new ArgumentException("Claude read-only Chat requires workspace-chat scope.");
            return WorkspaceClaudeCliRuntime.RunReadOnlyAsync(request, token);
        }
    }
    [WorkspaceAgentExtension]
    internal sealed class WorkspaceClaudeCliAgentExtension : IWorkspaceAgentExtension
    {
        public WorkspaceClaudeCliAgentExtension() { }
        public WorkspaceAgentRegistration Register() =>
            new WorkspaceAgentRegistration(new WorkspaceClaudeCliAgentProvider(),
                "Local", "Direct Native CLI", "Native Claude CLI, no MCP required",
                "Setup Claude", 20, context =>
                {
                    var view = new WorkspaceExternalAgentSetupView(
                        context.Close, () => context.Navigate("connections"));
                    var root = view.Build();
                    view.Show(WorkspaceClaudeCliAgentProvider.Id);
                    return new WorkspaceAgentSetupContent(root, view.Refresh);
                });
    }

}
