using System;

namespace UnityAIWorkspace.Editor
{
    // Shared MCP service boundary. This is not an AI Provider or a Task executor.
    // Modern-only local transport. Credentials belong to dedicated MCP clients.
    internal interface IWorkspaceMcpLocalTransport
    {
        bool Running { get; }
        int Port { get; set; }
        string Endpoint { get; }
        string LastError { get; }
        void Start();
        void Stop();
    }

    internal sealed class WorkspaceLoopbackMcpTransport : IWorkspaceMcpLocalTransport
    {
        public bool Running => PlaytesterConnection.Running;
        public int Port
        {
            get => PlaytesterConnection.Port;
            set => PlaytesterConnection.Port = value;
        }
        public string Endpoint => PlaytesterConnection.Endpoint;
        public string LastError => PlaytesterConnection.LastError;
        public void Start() => PlaytesterConnection.Start();
        public void Stop() => PlaytesterConnection.Stop();
    }

    internal static class WorkspaceMcpService
    {
        private static readonly IWorkspaceMcpLocalTransport Local =
            new WorkspaceLoopbackMcpTransport();

        internal static bool Running => Local.Running;
        internal static string Endpoint => Local.Endpoint;
        internal static string LastError => Local.LastError;
        internal static int Port
        {
            get => Local.Port;
            set => Local.Port = value;
        }
        internal static void Start() => Local.Start();
        internal static void Stop()
        {
            // Closing the listener must also close any public tunnel.
            WorkspaceMcpRemoteAccess.Stop();
            Local.Stop();
        }

        // A running local listener is not a public URL or an active Agent.
        internal static string AccessSummary =>
            Running ? "Local MCP listener active (loopback only)" :
                "Local MCP listener stopped";
    }
}
