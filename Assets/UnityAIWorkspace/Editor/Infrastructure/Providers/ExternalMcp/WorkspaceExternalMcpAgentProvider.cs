using System;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Transport metadata is independent of the provider's vendor/model.
    // New ACP, SDK or API adapters implement the same IWorkspaceAgentProvider.
    internal enum WorkspaceAgentTransportKind { LocalProcess, McpInbound, Acp, Sdk, Api, A2A }

    internal interface IWorkspaceAgentProviderFeatures
    {
        WorkspaceAgentTransportKind Transport { get; }
        bool SupportsModelSelection { get; }
        bool SupportsEffortSelection { get; }
        bool SupportsInteractiveChat { get; }
        bool SupportsTaskTurns { get; }
        bool RequiresClientPoll { get; }
    }

    // Compatibility adapter for external Agent task turns. The shared MCP
    // server is independent of this selectable provider and can serve tool
    // clients even while Codex or another direct Agent is active.
    internal sealed class WorkspaceExternalMcpAgentProvider :
        IWorkspaceAgentProvider, IWorkspaceAgentProviderFeatures,
        IWorkspaceAgentConnectionState, IWorkspaceAgentOperationalCapabilities
    {
        internal const string Id = "external-mcp";
        public string ProviderId => Id;
        public string DisplayName => "External Agent (MCP)";
        public WorkspaceAgentTransportKind Transport => WorkspaceAgentTransportKind.McpInbound;
        public bool SupportsModelSelection => false;
        public bool SupportsEffortSelection => false;
        public bool SupportsInteractiveChat => true;
        public bool SupportsTaskTurns => true;
        public bool RequiresClientPoll => true;
        public bool SupportsStreaming => false;
        public bool SupportsCancellation => false;
        public bool RequiresAuthentication => true; // Authorized MCP executor/client.
        public bool CanRefreshStatus => false; // Current status is a polling snapshot.
        public void RefreshStatus() =>
            throw new NotSupportedException("External MCP presence updates through polling.");

        public bool CanStartTurn =>
            WorkspaceMcpService.Running &&
            WorkspaceMcpClientRegistry.CanExecuteTurns(
                WorkspaceMcpClientRegistry.SelectedExecutorId) &&
            WorkspaceExternalAgentClientPresence.RecentlyPolling &&
            !EditorApplication.isCompiling &&
            !WorkspaceExternalAgentTurnBroker.Busy;

        public string Status =>
            !WorkspaceMcpService.Running ? "MCP server stopped. Start it in MCP Connections." :
            WorkspaceExternalAgentTurnBroker.Busy ?
                "Turn pending/claimed by external client." :
            WorkspaceExternalAgentClientPresence.DisplayStatus;

        public WorkspaceAgentConnectionSnapshot Connection
        {
            get
            {
                if (!WorkspaceMcpService.Running)
                {
                    var error = WorkspaceMcpService.LastError;
                    return string.IsNullOrWhiteSpace(error) ?
                        new WorkspaceAgentConnectionSnapshot(
                            WorkspaceAgentConnectionPhase.Disconnected, "Disconnected",
                            "MCP listener stopped. Open MCP Connections to start it.") :
                        new WorkspaceAgentConnectionSnapshot(
                            WorkspaceAgentConnectionPhase.Error, "Error", error);
                }
                if (WorkspaceExternalAgentTurnBroker.Busy)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Busy, "Busy",
                        "An external turn is pending or claimed. Do not replay uncertain turns.");
                if (EditorApplication.isCompiling)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Connecting, "Reloading",
                        "Unity is compiling; the external Agent cannot start a new turn.");
                if (CanStartTurn)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Ready, "Recent poll observed",
                        WorkspaceExternalAgentClientPresence.DisplayStatus);
                return new WorkspaceAgentConnectionSnapshot(
                    WorkspaceAgentConnectionPhase.Disconnected, "Waiting for client",
                    "MCP listener is running, but no recent registered external client poll " +
                    "was observed. " + WorkspaceExternalAgentClientPresence.DisplayStatus);
            }
        }

        public Task<WorkspaceAgentTurnResult> RunTurnAsync(
            WorkspaceAgentTurnRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();
            if (!CanStartTurn)
                throw new InvalidOperationException(Status);
            return WorkspaceExternalAgentTurnBroker.Begin(request, cancellationToken);
        }
    }
    [WorkspaceAgentExtension]
    internal sealed class WorkspaceExternalMcpAgentExtension : IWorkspaceAgentExtension
    {
        public WorkspaceExternalMcpAgentExtension() { }
        public WorkspaceAgentRegistration Register() =>
            new WorkspaceAgentRegistration(new WorkspaceExternalMcpAgentProvider(),
                "External", "Authorized MCP client executor",
                "Authorized external client, Agent turn polling and completion",
                "Setup External Agent", 30, context =>
                {
                    var view = new WorkspaceExternalAgentSetupView(
                        context.Close, () => context.Navigate("connections"));
                    var root = view.Build();
                    view.Show(WorkspaceExternalMcpAgentProvider.Id);
                    return new WorkspaceAgentSetupContent(root, view.Refresh);
                });
    }

}
