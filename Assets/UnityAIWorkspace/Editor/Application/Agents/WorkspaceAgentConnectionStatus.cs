using System;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // UI-only state; never used as proof of identity, authorization or task completion.
    internal enum WorkspaceAgentConnectionPhase
    {
        Disconnected,
        Connecting,
        Ready,
        Busy,
        Error
    }

    internal sealed class WorkspaceAgentConnectionSnapshot
    {
        internal WorkspaceAgentConnectionPhase Phase { get; }
        internal string Label { get; }
        internal string Detail { get; }

        internal WorkspaceAgentConnectionSnapshot(
            WorkspaceAgentConnectionPhase phase, string label, string detail)
        {
            Phase = phase;
            Label = string.IsNullOrWhiteSpace(label) ? phase.ToString() : label;
            Detail = detail ?? "";
        }
    }

    // Optional UI adapter; future providers declare their own connection semantics.
    internal interface IWorkspaceAgentConnectionState
    {
        WorkspaceAgentConnectionSnapshot Connection { get; }
    }

    internal static class WorkspaceAgentConnectionStatus
    {
        internal static WorkspaceAgentConnectionSnapshot From(IWorkspaceAgentProvider provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (provider is IWorkspaceAgentConnectionState specialized)
                return specialized.Connection;
            return new WorkspaceAgentConnectionSnapshot(
                provider.CanStartTurn ?
                    WorkspaceAgentConnectionPhase.Ready :
                    WorkspaceAgentConnectionPhase.Disconnected,
                provider.CanStartTurn ? "Ready" : "Unavailable",
                provider.Status);
        }
    }
}
