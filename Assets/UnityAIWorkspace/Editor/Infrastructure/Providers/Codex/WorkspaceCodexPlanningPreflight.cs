using System;
using System.Collections.Generic;

namespace UnityAIWorkspace.Editor
{
    // Fail-closed gate for E2 planning. A read-only Codex sandbox does NOT
    // disable configured MCP/app tools, so inspect the effective task thread
    // before any model turn is submitted.
    internal static class WorkspaceCodexPlanningPreflight
    {
        internal static bool HasVerifiedNoMcpServers(
            Dictionary<string, object> result, out string reason)
        {
            reason = "Codex MCP inventory could not be verified.";
            if (result == null || !result.TryGetValue("data", out var value) ||
                !(value is List<object> servers))
                return false;

            if (result.TryGetValue("nextCursor", out var cursor) && cursor != null)
            {
                reason = "Codex MCP inventory was paginated; cannot establish an empty tool set.";
                return false;
            }

            if (servers.Count != 0)
            {
                reason = "Planning is blocked: the Codex thread has configured MCP servers. " +
                    "Start an isolated planning provider without MCP tools.";
                return false;
            }

            reason = "";
            return true;
        }
    }
}
