using System;
using System.Collections.Generic;

namespace UnityAIWorkspace.Editor
{
    // An authenticated client ID comes from its bearer credential.
    // A reported clientName is only a label; recent polling is not AI proof.
    internal static class WorkspaceExternalAgentClientPresence
    {
        private static readonly TimeSpan PollFreshness = TimeSpan.FromMinutes(2);
        private sealed class Session
        {
            internal string Name;
            internal DateTime LastPollUtc;
        }
        private static readonly Dictionary<string, Session> Sessions =
            new Dictionary<string, Session>(StringComparer.Ordinal);

        internal static bool RecentlyPolling =>
            IsRecentlyPolling(WorkspaceMcpClientRegistry.SelectedExecutorId);

        internal static bool IsRecentlyPolling(string clientId) =>
            !string.IsNullOrWhiteSpace(clientId) &&
            Sessions.TryGetValue(clientId, out var session) &&
            session.LastPollUtc != default(DateTime) &&
            DateTime.UtcNow - session.LastPollUtc < PollFreshness;

        internal static string DisplayStatus
        {
            get
            {
                var selected = WorkspaceMcpClientRegistry.SelectedExecutorId;
                if (string.IsNullOrEmpty(selected))
                    return "No external Agent executor selected. MCP tool clients remain available.";
                var client = Sessions.TryGetValue(selected, out var session) ?
                    session.Name : "Selected client";
                if (!Sessions.ContainsKey(selected))
                    return "Waiting for selected executor (" + client +
                        ") to register. MCP server alone is not an Agent.";
                if (!IsRecentlyPolling(selected))
                    return "Selected executor (" + client +
                        ") registered, but no recent polling observed.";
                return "Recent polling from selected executor (" + client +
                    "). AI inference is not independently verified.";
            }
        }

        internal static object Register(string clientId, string name,
            bool supportsTurnPolling)
        {
            if (!WorkspaceMcpClientRegistry.CanExecuteTurns(clientId))
                throw new InvalidOperationException("Client has read-only MCP access.");
            if (!supportsTurnPolling)
                throw new InvalidOperationException(
                    "An Agent executor requires turn polling support.");
            name = (name ?? "").Trim();
            if (name.Length < 2 || name.Length > 80 ||
                name.IndexOfAny(new[] { '\r', '\n', '\t', '<', '>' }) >= 0)
                throw new ArgumentException("Client label must be 2–80 plain characters.");
            Sessions[clientId] = new Session { Name = name };
            return PlaytesterJson.Map("registered", true,
                "clientId", clientId, "clientName", name, "ready", false,
                "selectedForTasks",
                    clientId == WorkspaceMcpClientRegistry.SelectedExecutorId,
                "pollFreshnessSeconds", (int)PollFreshness.TotalSeconds,
                "instructions", "Poll workspace_agent_turn_list. Only the " +
                    "executor selected in Unity can see and claim its turns.");
        }

        internal static void RecordPoll(string clientId)
        {
            if (!WorkspaceMcpClientRegistry.CanExecuteTurns(clientId))
                throw new InvalidOperationException("Read-only client cannot poll Agent turns.");
            if (Sessions.TryGetValue(clientId, out var session))
                session.LastPollUtc = DateTime.UtcNow;
        }

        internal static string StatusFor(string clientId)
        {
            if (!Sessions.TryGetValue(clientId, out var session))
                return "Not registered in current Editor session";
            return IsRecentlyPolling(clientId) ?
                "Polling recently · " + session.Name :
                "Registered; poll expired · " + session.Name;
        }

        internal static void Forget(string clientId) => Sessions.Remove(clientId);

        internal static void Reset() => Sessions.Clear();
    }
}
