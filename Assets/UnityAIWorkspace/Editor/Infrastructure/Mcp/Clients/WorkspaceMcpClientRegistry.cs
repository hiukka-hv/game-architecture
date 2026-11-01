using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class WorkspaceMcpClientCredential
    {
        public string id;
        public string name;
        public string tokenHash;
        public bool allowAgentTurns;
        public bool revoked;
    }

    [Serializable]
    internal sealed class WorkspaceMcpClientRegistryData
    {
        public string selectedExecutorId = "";
        public List<WorkspaceMcpClientCredential> clients =
            new List<WorkspaceMcpClientCredential>();
    }

    // New isolated credential registry: no legacy shared token or preference migration.
    internal static class WorkspaceMcpClientRegistry
    {
        private const int MaxClients = 24;
        private static readonly object Sync = new object();
        private static WorkspaceMcpClientRegistryData data;
        private static string Key => "UnityAIWorkspace.MCP.v2." +
            WorkspaceProjectIdentity.ProjectId + ".AuthorizedClients";

        internal static void Initialize()
        {
            lock (Sync)
            {
                if (data != null) return;
                try
                {
                    var json = EditorPrefs.GetString(Key, "");
                    data = string.IsNullOrWhiteSpace(json) ?
                        new WorkspaceMcpClientRegistryData() :
                        JsonUtility.FromJson<WorkspaceMcpClientRegistryData>(json);
                }
                catch (Exception)
                {
                    data = new WorkspaceMcpClientRegistryData();
                }
                if (data == null) data = new WorkspaceMcpClientRegistryData();
                if (data.clients == null)
                    data.clients = new List<WorkspaceMcpClientCredential>();
                if (string.IsNullOrWhiteSpace(data.selectedExecutorId) ||
                    !data.clients.Any(c => c.id == data.selectedExecutorId &&
                        !c.revoked && c.allowAgentTurns))
                    data.selectedExecutorId = "";
            }
        }

        internal static string SelectedExecutorId
        {
            get { Initialize(); lock (Sync) return data.selectedExecutorId; }
        }

        internal static IReadOnlyList<WorkspaceMcpClientCredential> Clients
        {
            get
            {
                Initialize();
                lock (Sync)
                    return data.clients.Select(c => new WorkspaceMcpClientCredential
                    {
                        id = c.id,
                        name = c.name,
                        allowAgentTurns = c.allowAgentTurns,
                        revoked = c.revoked
                    }).ToArray();
            }
        }

        internal static string Create(string name, bool allowAgentTurns)
        {
            name = (name ?? "").Trim();
            if (name.Length < 2 || name.Length > 64 ||
                name.Any(ch => char.IsControl(ch) || ch == '<' || ch == '>'))
                throw new ArgumentException("Client name must be 2–64 plain characters.");
            Initialize();
            lock (Sync)
            {
                if (data.clients.Count(c => !c.revoked) >= MaxClients)
                    throw new InvalidOperationException("Client limit reached.");
                var bytes = new byte[32];
                using (var generator = RandomNumberGenerator.Create())
                    generator.GetBytes(bytes);
                var token = BitConverter.ToString(bytes)
                    .Replace("-", "").ToLowerInvariant();
                data.clients.Add(new WorkspaceMcpClientCredential
                {
                    id = Guid.NewGuid().ToString("N"),
                    name = name,
                    tokenHash = Hash(token),
                    allowAgentTurns = allowAgentTurns
                });
                Save();
                return token;
            }
        }

        internal static void SelectExecutor(string clientId)
        {
            Initialize();
            lock (Sync)
            {
                if (WorkspaceExternalAgentTurnBroker.Busy)
                    throw new InvalidOperationException(
                        "Finish or review the active external turn before switching executor.");
                if (!string.IsNullOrEmpty(clientId) &&
                    !data.clients.Any(c => c.id == clientId &&
                        !c.revoked && c.allowAgentTurns))
                    throw new InvalidOperationException(
                        "The client is not an authorized Agent executor.");
                data.selectedExecutorId = clientId ?? "";
                Save();
            }
        }

        internal static void Revoke(string clientId)
        {
            Initialize();
            lock (Sync)
            {
                var entry = data.clients.FirstOrDefault(c =>
                    c.id == clientId && !c.revoked);
                if (entry == null)
                    throw new InvalidOperationException("Client not found.");
                entry.revoked = true;
                entry.tokenHash = "";
                if (data.selectedExecutorId == clientId)
                    data.selectedExecutorId = "";
                Save();
            }
            WorkspaceExternalAgentTurnBroker.DisconnectClient(clientId,
                "credential_revoked");
            WorkspaceExternalAgentClientPresence.Forget(clientId);
        }

        internal static void ForgetRevoked(string clientId)
        {
            Initialize();
            lock (Sync)
            {
                var entry = data.clients.FirstOrDefault(c =>
                    c.id == clientId && c.revoked);
                if (entry == null)
                    throw new InvalidOperationException("Revoke client first.");
                data.clients.Remove(entry);
                Save();
            }
        }

        internal static string Authenticate(string header)
        {
            Initialize();
            if (string.IsNullOrWhiteSpace(header) ||
                !header.StartsWith("Bearer ", StringComparison.Ordinal))
                return null;
            var token = header.Substring("Bearer ".Length);
            if (token.Length != 64) return null;
            var fingerprint = Hash(token);
            lock (Sync)
                foreach (var client in data.clients)
                    if (!client.revoked && FixedEquals(fingerprint, client.tokenHash))
                        return client.id;
            return null;
        }

        internal static bool CanExecuteTurns(string clientId)
        {
            if (string.IsNullOrWhiteSpace(clientId)) return false;
            Initialize();
            lock (Sync)
                return data.clients.Any(c => c.id == clientId &&
                    !c.revoked && c.allowAgentTurns);
        }

        internal static bool CanCall(string clientId, string tool)
        {
            if (string.IsNullOrWhiteSpace(clientId) ||
                string.IsNullOrWhiteSpace(tool)) return false;
            Initialize();
            lock (Sync)
            {
                if (!data.clients.Any(c => c.id == clientId && !c.revoked))
                    return false;
                if (tool.StartsWith("workspace_agent_", StringComparison.Ordinal))
                    return data.clients.Any(c => c.id == clientId &&
                        !c.revoked && c.allowAgentTurns);
                return tool == "workspace_info" ||
                    tool == "workspace_modules" ||
                    tool == "workspace_knowledge_status";
            }
        }

        private static void Save() => EditorPrefs.SetString(Key, JsonUtility.ToJson(data));

        private static string Hash(string token)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(
                    Encoding.UTF8.GetBytes(token)))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static bool FixedEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            var difference = 0;
            for (var i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }
    }
}
