using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Optional provider-owned execution path for read-only Workspace Chat.
    // Providers without it use the normal IWorkspaceAgentProvider.RunTurnAsync.
    internal interface IWorkspaceAgentReadOnlyChat
    {
        Task<WorkspaceAgentTurnResult> RunReadOnlyChatAsync(
            WorkspaceAgentTurnRequest request, CancellationToken cancellationToken);
    }

    // Catalog is provided by the selected Agent, never inferred from Codex
    // outside its adapter. This does not select a different Provider per module.
    internal interface IWorkspaceAgentModelCatalog
    {
        IReadOnlyList<string> AvailableModels { get; }
        IReadOnlyList<string> EffortsFor(string model);
        bool CanRefresh { get; }
        void Refresh();
    }

    // Optional operational capabilities are owned by each adapter, not inferred
    // from CLI/SDK/MCP transport names. Unsupported features remain disabled.
    internal interface IWorkspaceAgentOperationalCapabilities
    {
        bool SupportsStreaming { get; }
        bool SupportsCancellation { get; }
        bool RequiresAuthentication { get; }
        bool CanRefreshStatus { get; }
        void RefreshStatus();
    }

    internal sealed class WorkspaceAgentCapabilitySnapshot
    {
        internal readonly bool Chat, Tasks, Model, Effort, Streaming, Cancellation;
        internal readonly bool AuthenticationRequired, CanRefreshStatus, RequiresClientPoll;

        internal WorkspaceAgentCapabilitySnapshot(IWorkspaceAgentProvider provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            var features = provider as IWorkspaceAgentProviderFeatures;
            var operations = provider as IWorkspaceAgentOperationalCapabilities;
            Chat = features != null && features.SupportsInteractiveChat;
            Tasks = features != null && features.SupportsTaskTurns;
            Model = features != null && features.SupportsModelSelection &&
                provider is IWorkspaceAgentModelCatalog;
            Effort = Model && features.SupportsEffortSelection;
            RequiresClientPoll = features != null && features.RequiresClientPoll;
            Streaming = operations != null && operations.SupportsStreaming;
            Cancellation = operations != null && operations.SupportsCancellation;
            AuthenticationRequired = operations != null && operations.RequiresAuthentication;
            CanRefreshStatus = operations != null && operations.CanRefreshStatus;
        }
    }

    internal static class WorkspaceAgentModelSelection
    {
        internal static void Validate(IWorkspaceAgentProvider provider,
            string model, string effort)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            model = model ?? "";
            effort = effort ?? "";
            var features = provider as IWorkspaceAgentProviderFeatures;
            if (features == null)
            {
                if (model.Length != 0 || effort.Length != 0)
                    throw new InvalidOperationException(
                        "This Agent does not advertise configurable model settings.");
                return;
            }
            if ((!features.SupportsModelSelection && model.Length != 0) ||
                (!features.SupportsEffortSelection && effort.Length != 0))
                throw new InvalidOperationException(
                    "Selected Agent does not support the requested model or reasoning effort.");
            if (model.Length == 0 && effort.Length != 0)
                throw new InvalidOperationException(
                    "Choose an explicit model before overriding reasoning effort.");
            var catalog = provider as IWorkspaceAgentModelCatalog;
            if (catalog == null)
            {
                if (model.Length != 0 || effort.Length != 0)
                    throw new InvalidOperationException(
                        "Selected Agent has no verified model catalog. Use Agent defaults.");
                return;
            }
            if (model.Length != 0 && !Contains(catalog.AvailableModels, model))
                throw new InvalidOperationException(
                    "Selected model is unavailable in the active Agent catalog.");
            if (effort.Length != 0 && !Contains(catalog.EffortsFor(model), effort))
                throw new InvalidOperationException(
                    "Selected reasoning effort is unavailable for this Agent model.");
        }

        private static bool Contains(IReadOnlyList<string> values, string wanted)
        {
            if (values == null) return false;
            for (var i = 0; i < values.Count; i++)
                if (string.Equals(values[i], wanted, StringComparison.Ordinal))
                    return true;
            return false;
        }
    }
}
