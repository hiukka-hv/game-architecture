using System;

namespace UnityAIWorkspace.Editor
{
    // Read-only presentation of the ONE Workspace Agent. This view does not
    // change ProviderId, grant MCP permissions, or attest model identity.
    internal sealed class WorkspaceAgentUiSnapshot
    {
        internal readonly string Choice;
        internal readonly string Name;
        internal readonly string Group;
        internal readonly string Transport;
        internal readonly string Status;
        internal readonly string Detail;
        internal readonly bool TransportAvailable;
        internal readonly bool CanDispatchTurn;

        internal WorkspaceAgentUiSnapshot(string choice, string name, string group,
            string transport, string status, string detail,
            bool transportAvailable, bool canDispatchTurn)
        {
            Choice = choice;
            Name = name;
            Group = group;
            Transport = transport;
            Status = status;
            Detail = detail;
            TransportAvailable = transportAvailable;
            CanDispatchTurn = canDispatchTurn;
        }
    }

    // MCP tool access and Workspace Agent-turn execution are different
    // capabilities. Polling is a transport signal, not a model readiness proof.
    internal static class WorkspaceAgentUiState
    {
        internal static WorkspaceAgentUiSnapshot Current
        {
            get
            {
                var entry = WorkspaceAgentProviderHost.Registration(
                    WorkspaceAgentSettings.ProviderId);
                var provider = entry.Provider;
                var connection = WorkspaceAgentConnectionStatus.From(provider);
                return new WorkspaceAgentUiSnapshot(entry.ProviderId,
                    provider.DisplayName, entry.Group, entry.TransportDescription,
                    connection.Label, connection.Detail, provider.CanStartTurn,
                    provider.CanStartTurn);
            }
        }

        internal static string McpAccessSummary
        {
            get
            {
                var clients = WorkspaceMcpClientRegistry.Clients;
                var authorized = 0;
                var executors = 0;
                foreach (var client in clients)
                {
                    if (client.revoked) continue;
                    authorized++;
                    if (client.allowAgentTurns) executors++;
                }
                return authorized + " authorized clients · " + executors +
                    " Agent-turn eligible · " +
                    (WorkspaceExternalAgentClientPresence.RecentlyPolling ?
                        "selected executor polling" : "no selected executor poll");
            }
        }
    }
}
