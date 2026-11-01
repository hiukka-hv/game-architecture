using System;
using System.IO;
using System.Linq;

namespace UnityAIWorkspace.Editor
{
    // One explicit user action configures only the minimum remote transport.
    // Never starts a public tunnel without confirmation from the UI.
    internal static class WorkspaceMcpQuickConnect
    {
        private static bool TryResolveCliAdapter(string providerId,
            out IWorkspaceMcpQuickConnectAdapter adapter)
        {
            adapter = WorkspaceMcpRemoteAccess.Available
                .FirstOrDefault(a => a.Id == providerId) as IWorkspaceMcpQuickConnectAdapter;
            return adapter != null;
        }

        internal static bool CanStart(string providerId, out string reason)
        {
            reason = "";
            if (WorkspaceMcpRemoteAccess.ActiveId != null)
            {
                reason = "Remote connection already started.";
                return false;
            }
            if (WorkspaceExternalAgentTurnBroker.Busy)
            {
                reason = "An external Agent turn is active; finish or review it first.";
                return false;
            }
            if (!TryResolveCliAdapter(providerId, out var adapter))
            {
                reason = "Selected remote transport is unavailable or does not support Quick Connect.";
                return false;
            }
            var binary = adapter.FindQuickConnectExecutable();
            if (string.IsNullOrWhiteSpace(binary) || !File.Exists(binary))
            {
                reason = adapter.MissingExecutableMessage;
                return false;
            }
            return adapter.CanQuickConnect(out reason);
        }

        // Returns a NEW one-time read-only credential only if no tool-client
        // credential exists. Existing clients and executor selection are intact.
        internal static string Start(string providerId)
        {
            if (!CanStart(providerId, out var reason))
                throw new InvalidOperationException(reason);

            if (!TryResolveCliAdapter(providerId, out var adapter))
                throw new InvalidOperationException("Selected transport cannot use Quick Connect.");
            var binary = adapter.FindQuickConnectExecutable();
            var startedLocal = false;
            var createdId = "";
            string newToken = null;
            try
            {
                if (!WorkspaceMcpService.Running)
                {
                    WorkspaceMcpService.Start();
                    startedLocal = true;
                }
                if (!WorkspaceMcpClientRegistry.Clients.Any(
                    c => !c.revoked && !c.allowAgentTurns))
                {
                    newToken = WorkspaceMcpClientRegistry.Create(
                        "Remote MCP Tool Client", false);
                    createdId = WorkspaceMcpClientRegistry.Authenticate(
                        "Bearer " + newToken);
                    if (string.IsNullOrEmpty(createdId))
                        throw new InvalidOperationException(
                            "Could not create the restricted MCP credential.");
                }
                // Persist the selected CLI only after the explicit Start action.
                adapter.SaveQuickConnectExecutable(binary);
                WorkspaceMcpRemoteAccess.Start(providerId);
                return newToken;
            }
            catch
            {
                if (!string.IsNullOrEmpty(createdId))
                {
                    try
                    {
                        WorkspaceMcpClientRegistry.Revoke(createdId);
                        WorkspaceMcpClientRegistry.ForgetRevoked(createdId);
                    }
                    catch (Exception) { }
                }
                if (startedLocal && WorkspaceMcpRemoteAccess.ActiveId == null)
                {
                    try { WorkspaceMcpService.Stop(); }
                    catch (Exception) { }
                }
                throw;
            }
        }
    }
}
