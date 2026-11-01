using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Codex provider adapter. Protocol details remain provider-local;
    // modules and Task Coordinator depend on provider-neutral contracts.
    internal sealed class WorkspaceCodexAgentProvider :
        IWorkspaceAgentProvider, IWorkspaceAgentProviderFeatures,
        IWorkspaceAgentConnectionState, IWorkspaceAgentReadOnlyChat,
        IWorkspaceAgentModelCatalog, IWorkspaceAgentOperationalCapabilities,
        IWorkspaceAgentToolSession, IWorkspaceAgentTaskControlCapabilities
    {
        internal const string Id = "codex";
        public string ProviderId => Id;
        public string DisplayName => "Codex";
        public WorkspaceAgentTransportKind Transport =>
            WorkspaceAgentTransportKind.LocalProcess;
        public bool SupportsModelSelection => true;
        public bool SupportsEffortSelection => true;
        public bool SupportsInteractiveChat => true;
        public bool SupportsTaskTurns => true;
        public bool RequiresClientPoll => false;
        // Streaming and end-to-end cancellation are not yet certified.
        public bool SupportsStreaming => false;
        public bool SupportsCancellation => false;
        public bool SupportsNativeStopRequests => true;
        public string TaskControlSummary =>
            "Workspace queues requests locally. Live steering is unavailable. " +
            "Stop blocks new host Tools and requests native interruption; wait for the correlated terminal result. " +
            "This does not guarantee rollback or end-to-end cancellation.";
        public bool RequiresAuthentication => true;
        public bool CanRefreshStatus => WorkspaceCodexPlanningHost.Ready &&
            !WorkspaceCodexPlanningHost.Busy;
        public void RefreshStatus()
        {
            if (!CanRefreshStatus)
                throw new InvalidOperationException("Codex status refresh is unavailable.");
            WorkspaceCodexPlanningHost.RefreshAccount();
        }
        public bool CanStartTurn =>
            WorkspaceCodexPlanningHost.Ready && WorkspaceCodexPlanningHost.SignedIn &&
            !WorkspaceCodexPlanningHost.Busy;
        public string Status => WorkspaceCodexPlanningHost.Status;
        public IReadOnlyList<string> AvailableModels => WorkspaceCodexPlanningHost.Models;
        public IReadOnlyList<string> EffortsFor(string model) =>
            model != null && WorkspaceCodexPlanningHost.Efforts.TryGetValue(model,
                out var supported) ? supported : (IReadOnlyList<string>)Array.Empty<string>();
        public bool CanRefresh => WorkspaceCodexPlanningHost.Ready &&
            !WorkspaceCodexPlanningHost.Busy;
        public void Refresh() => WorkspaceCodexPlanningHost.RefreshModels();

        public WorkspaceAgentConnectionSnapshot Connection
        {
            get
            {
                var status = WorkspaceCodexPlanningHost.Status ?? "";
                if (status.IndexOf("uncertain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    status.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    status.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    status.IndexOf("exited", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    status.IndexOf("unavailable", StringComparison.OrdinalIgnoreCase) >= 0)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Error, "Error", status);
                if (WorkspaceCodexPlanningHost.Busy)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Busy, "Busy",
                        status);
                if (CanStartTurn)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Ready, "Ready",
                        "Codex Planning Host is signed in and available for Chat/Tasks.");
                if (WorkspaceCodexPlanningHost.LoginPending)
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Connecting, "Sign-in pending",
                        "Finish Codex authentication in your browser.");
                if (status.StartsWith("Starting", StringComparison.OrdinalIgnoreCase) ||
                    status.StartsWith("Initializing", StringComparison.OrdinalIgnoreCase) ||
                    status.StartsWith("Connecting", StringComparison.OrdinalIgnoreCase) ||
                    status.StartsWith("Requesting", StringComparison.OrdinalIgnoreCase))
                    return new WorkspaceAgentConnectionSnapshot(
                        WorkspaceAgentConnectionPhase.Connecting, "Connecting", status);
                return new WorkspaceAgentConnectionSnapshot(
                    WorkspaceAgentConnectionPhase.Disconnected,
                    WorkspaceCodexPlanningHost.Ready ? "Sign-in required" : "Disconnected",
                    WorkspaceCodexPlanningHost.Ready ?
                        "Codex Planning Host is connected but not signed in." : status);
            }
        }

        public async Task<WorkspaceAgentTurnResult> RunReadOnlyChatAsync(
            WorkspaceAgentTurnRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.ModuleId != "workspace-chat")
                throw new ArgumentException("Read-only Chat requires workspace-chat scope.");
            if (!CanStartTurn) throw new InvalidOperationException(Status);
            cancellationToken.ThrowIfCancellationRequested();
            var reply = await WorkspaceCodexPlanningHost.RunInquiryAsync(
                request.TaskId, request.Prompt, request.Model, request.Effort,
                cancellationToken);
            return ToTurnResult(reply, request,
                "Codex inquiry correlation mismatch. Review outcome before retrying.");
        }

        public async Task<WorkspaceAgentTurnResult> RunTurnAsync(
            WorkspaceAgentTurnRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();
            if (!CanStartTurn)
                throw new InvalidOperationException("Isolated Codex Planning Host is not connected, signed in and idle.");
            var reply = await WorkspaceCodexPlanningHost.RunTurnAsync(
                request.TaskId, request.ModuleId, request.Prompt,
                request.Model, request.Effort, cancellationToken);
            return ToTurnResult(reply, request,
                "Codex result is missing or belongs to another task.");
        }
        public string IsolationSummary =>
            "Isolated read-only Codex profile; shell, apps, plugins and MCP disabled. " +
            "Only approved Workspace dynamic Tools are dispatched. Native OS isolation is not certified.";

        public async Task<WorkspaceAgentTurnResult> RunToolSessionAsync(
            WorkspaceAgentTurnRequest request, WorkspaceAgentSessionContext context,
            CancellationToken cancellationToken)
        {
            if (!CanStartTurn) throw new InvalidOperationException(Status);
            var result = await WorkspaceCodexPlanningHost.RunSessionAsync(request.TaskId,
                request.ModuleId, request.Prompt, request.Model, request.Effort, context, cancellationToken);
            return ToTurnResult(result, request, "Task session result correlation mismatch.");
        }

        private static WorkspaceAgentTurnResult ToTurnResult(
            WorkspaceTaskCodexResult reply, WorkspaceAgentTurnRequest request,
            string correlationError)
        {
            if (reply == null || reply.TaskId != request.TaskId ||
                reply.ModuleId != request.ModuleId)
                throw new InvalidOperationException(correlationError);
            return new WorkspaceAgentTurnResult(Id, reply.TaskId, reply.ModuleId,
                reply.ThreadId, reply.TurnId, reply.Status, reply.Text, reply.Error,
                reply.OutcomeUnknown);
        }
    }

    // Provider registration is discovered through explicit Editor extensions.
    // No provider is selected, authenticated or started by registration.
    internal static class WorkspaceAgentProviderHost
    {
        private static readonly WorkspaceAgentPluginRegistry Plugins =
            WorkspaceAgentPluginRegistry.Discover();

        internal static IReadOnlyList<IWorkspaceAgentProvider> Available => Plugins.Providers;
        internal static IReadOnlyList<WorkspaceAgentRegistration> Registrations =>
            Plugins.Registrations;
        internal static WorkspaceAgentRegistration Registration(string id) => Plugins.Resolve(id);
        internal static bool Contains(string id) => Plugins.Contains(id);
        internal static IWorkspaceAgentProvider Active =>
            Plugins.CoreRegistry.Resolve(WorkspaceAgentSettings.ProviderId);
    }
    [WorkspaceAgentExtension]
    internal sealed class WorkspaceCodexAgentExtension : IWorkspaceAgentExtension
    {
        public WorkspaceCodexAgentExtension() { }
        public WorkspaceAgentRegistration Register() =>
            new WorkspaceAgentRegistration(new WorkspaceCodexAgentProvider(),
                "Local", "Direct App Server", "Codex isolated local App Server",
                "Setup Codex", 10, context =>
                {
                    var view = new WorkspaceAgentSetupView(
                        context.Require<WorkspaceCodexRuntimeController>(), context.Navigate, context.Close);
                    return new WorkspaceAgentSetupContent(view.Build(), view.Refresh);
                });
    }

}
