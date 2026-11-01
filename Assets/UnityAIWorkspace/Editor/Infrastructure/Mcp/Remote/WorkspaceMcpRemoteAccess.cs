using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Remote adapters wrap the shared loopback listener. They do not own MCP
    // tools, Agent accounts, Task lifecycles or client credentials.
    internal interface IWorkspaceMcpRemoteAdapter
    {
        string Id { get; }
        string DisplayName { get; }
        bool Active { get; }
        bool Running { get; }
        string PublicEndpoint { get; }
        string Status { get; }
        bool SupportsAuthenticatedHttps { get; }
        bool SupportsRevocation { get; }
        void Start(string localEndpoint);
        void Stop();
    }

    // Only CLI-backed transports opt in to one-click Quick Connect.
    // The generic MCP remote registry does not need to know executable paths.
    internal interface IWorkspaceMcpQuickConnectAdapter : IWorkspaceMcpRemoteAdapter
    {
        string FindQuickConnectExecutable();
        void SaveQuickConnectExecutable(string path);
        string MissingExecutableMessage { get; }
        bool CanQuickConnect(out string reason);
    }

    // Registration is explicit: an unavailable implementation is never
    // presented as a functional ngrok/Cloudflare/custom connection.
    internal static class WorkspaceMcpRemoteAccess
    {
        private static readonly Dictionary<string, IWorkspaceMcpRemoteAdapter> Adapters =
            new Dictionary<string, IWorkspaceMcpRemoteAdapter>(StringComparer.Ordinal);
        private static string activeId;
        private static string lastId;

        static WorkspaceMcpRemoteAccess()
        {
            Register(new WorkspaceNgrokMcpRemoteAdapter());
            Register(new WorkspaceCloudflareMcpRemoteAdapter());
            Register(new WorkspaceCloudflareNamedMcpRemoteAdapter());
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
        }

        internal static IReadOnlyList<IWorkspaceMcpRemoteAdapter> Available =>
            Adapters.Values.OrderBy(a => a.DisplayName, StringComparer.Ordinal).ToArray();

        internal static string ActiveId
        {
            get
            {
                // A failed/stopped process must never block a new connection.
                if (activeId != null &&
                    (!Adapters.TryGetValue(activeId, out var adapter) || !adapter.Active))
                {
                    lastId = activeId;
                    activeId = null;
                }
                return activeId;
            }
        }
        internal static bool Running => ActiveId != null &&
            Adapters.TryGetValue(activeId, out var adapter) && adapter.Running;

        internal static string PublicEndpoint
        {
            get
            {
                if (!Running) return "";
                return Adapters[activeId].PublicEndpoint ?? "";
            }
        }

        internal static void Register(IWorkspaceMcpRemoteAdapter adapter)
        {
            if (adapter == null || string.IsNullOrWhiteSpace(adapter.Id) ||
                string.IsNullOrWhiteSpace(adapter.DisplayName))
                throw new ArgumentException("Remote adapter must have an ID and name.");
            if (Adapters.ContainsKey(adapter.Id))
                throw new InvalidOperationException("Duplicate MCP Remote Adapter: " + adapter.Id);
            if (adapter.Running)
                throw new InvalidOperationException("Register a stopped adapter first.");
            Adapters.Add(adapter.Id, adapter);
        }

        internal static bool CanStart(string adapterId, out string reason)
        {
            reason = "";
            if (!Adapters.TryGetValue(adapterId ?? "", out var adapter))
            {
                reason = "Remote adapter is not installed.";
                return false;
            }
            if (ActiveId != null)
            {
                reason = "Another remote adapter already owns the active connection.";
                return false;
            }
            if (!WorkspaceMcpService.Running)
            {
                reason = "Start the local MCP server first.";
                return false;
            }
            if (!adapter.SupportsAuthenticatedHttps || !adapter.SupportsRevocation)
            {
                reason = "Adapter must provide authenticated HTTPS ingress and revocation.";
                return false;
            }
            if (WorkspaceExternalAgentTurnBroker.Busy)
            {
                reason = "Cannot expose an in-progress Agent turn.";
                return false;
            }

            if (!WorkspaceMcpClientRegistry.Clients.Any(c => !c.revoked))
            {
                reason = "Create a dedicated authorized MCP client first.";
                return false;
            }
            if (adapterId == WorkspaceNgrokMcpRemoteAdapter.AdapterId &&
                !System.IO.File.Exists(WorkspaceNgrokMcpRemoteAdapter.FindExecutable()))
            {
                reason = "Install ngrok or select its executable.";
                return false;
            }
            if (adapterId == WorkspaceCloudflareMcpRemoteAdapter.AdapterId &&
                !System.IO.File.Exists(WorkspaceCloudflareMcpRemoteAdapter.FindExecutable()))
            {
                reason = "Install cloudflared or select its executable.";
                return false;
            }
            if (adapterId == WorkspaceCloudflareNamedMcpRemoteAdapter.AdapterId &&
                !WorkspaceCloudflareNamedMcpRemoteAdapter.CanConfigure(out reason))
                return false;
            // Each adapter must verify the public HTTPS route using an actual
            // restricted MCP bearer credential before it reports Running.
            return true;
        }

        internal static void Start(string adapterId)
        {
            if (!CanStart(adapterId, out var reason))
                throw new InvalidOperationException(reason);
            var adapter = Adapters[adapterId];
            try
            {
                adapter.Start(WorkspaceMcpService.Endpoint);
                // HTTPS validation is asynchronous; the adapter only exposes
                // PublicEndpoint after verifying actual remote tool identity.
                activeId = adapterId;
                lastId = adapterId;
            }
            catch
            {
                try { adapter.Stop(); } catch (Exception) { }
                throw;
            }
        }

        internal static void Stop()
        {
            var previous = activeId;
            activeId = null;
            lastId = null;
            if (previous == null || !Adapters.TryGetValue(previous, out var adapter))
                return;
            try { adapter.Stop(); }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning(
                    "[Unity AI Workspace] Failed to stop remote adapter " +
                    previous + ": " + ex.GetType().Name);
            }
        }

        internal static string Status
        {
            get
            {
                var id = ActiveId ?? lastId;
                return id != null && Adapters.TryGetValue(id, out var adapter) ?
                    adapter.DisplayName + " · " + adapter.Status :
                    "Local only. No public MCP endpoint is active in Workspace.";
            }
        }
    }
}
