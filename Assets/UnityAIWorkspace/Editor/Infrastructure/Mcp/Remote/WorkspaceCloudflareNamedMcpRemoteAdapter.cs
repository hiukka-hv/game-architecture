using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Opt-in, locally managed Cloudflare Tunnel with an existing stable hostname.
    // Cloudflare account, DNS, credentials and ingress remain owned by cloudflared.
    internal sealed class WorkspaceCloudflareNamedMcpRemoteAdapter : IWorkspaceMcpQuickConnectAdapter
    {
        internal const string AdapterId = "cloudflare-named";
        private const string Prefix = "UnityAIWorkspace.MCP.Remote.CloudflareNamed.";
        private static readonly Regex TunnelIdentifier = new Regex(
            @"^[a-zA-Z0-9_-]{1,100}$", RegexOptions.CultureInvariant);
        private Process process;
        private Task<WorkspaceMcpRemoteProbe.Result> probe;
        private string credentialId;
        private string projectId;
        private string verifiedUrl;
        private string diagnostic = "Stopped";
        private double startedAt;

        internal static string ConfigPath
        {
            get
            {
                var saved = EditorPrefs.GetString(Prefix + "ConfigPath", "");
                if (!string.IsNullOrWhiteSpace(saved)) return saved;
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                foreach (var name in new[] { "config.yml", "config.yaml" })
                {
                    var candidate = Path.Combine(home, ".cloudflared", name);
                    if (File.Exists(candidate)) return candidate;
                }
                return "";
            }
            set => EditorPrefs.SetString(Prefix + "ConfigPath", (value ?? "").Trim());
        }

        internal static string TunnelName
        {
            get
            {
                var saved = EditorPrefs.GetString(Prefix + "TunnelName", "");
                if (!string.IsNullOrWhiteSpace(saved)) return saved;
                try
                {
                    var file = ConfigPath;
                    if (!File.Exists(file) || new FileInfo(file).Length > 65536)
                        return "";
                    foreach (var line in File.ReadAllLines(file))
                    {
                        var trimmed = line.Trim();
                        if (!trimmed.StartsWith("tunnel:",
                            StringComparison.OrdinalIgnoreCase)) continue;
                        var value = trimmed.Substring("tunnel:".Length)
                            .Split('#')[0].Trim().Trim('"');
                        return TunnelIdentifier.IsMatch(value) ? value : "";
                    }
                }
                catch (Exception) { }
                return "";
            }
            set => EditorPrefs.SetString(Prefix + "TunnelName", (value ?? "").Trim());
        }

        internal static string PublicOrigin
        {
            get => EditorPrefs.GetString(Prefix + "PublicOrigin", "");
            set => EditorPrefs.SetString(Prefix + "PublicOrigin", (value ?? "").Trim().TrimEnd('/'));
        }

        internal static bool CanConfigure(out string reason)
        {
            reason = "";
            if (!File.Exists(WorkspaceCloudflareMcpRemoteAdapter.FindExecutable()))
                reason = "Install cloudflared or choose its executable in Advanced.";
            else if (!File.Exists(ConfigPath))
                reason = "Choose your existing Cloudflare Tunnel config.yml.";
            else if (!TunnelIdentifier.IsMatch(TunnelName ?? ""))
                reason = "Enter a Cloudflare Tunnel name or UUID (letters, digits, - or _).";
            else if (!TryGetEndpoint(out _))
                reason = "Enter your HTTPS public hostname (for example https://mcp.example.com).";
            return string.IsNullOrEmpty(reason);
        }

        private static bool TryGetEndpoint(out string endpoint)
        {
            endpoint = "";
            if (!Uri.TryCreate(PublicOrigin, UriKind.Absolute, out var origin) ||
                origin.Scheme != Uri.UriSchemeHttps || origin.Port != 443 ||
                origin.AbsolutePath != "/" || origin.UserInfo.Length != 0 ||
                origin.Query.Length != 0 || origin.Fragment.Length != 0 ||
                string.IsNullOrWhiteSpace(origin.Host) ||
                origin.Host.IndexOf('.') < 0 ||
                origin.IsLoopback || origin.Host.Equals("localhost",
                    StringComparison.OrdinalIgnoreCase))
                return false;
            endpoint = origin.GetLeftPart(UriPartial.Authority).TrimEnd('/') + "/mcp";
            return true;
        }

        string IWorkspaceMcpQuickConnectAdapter.FindQuickConnectExecutable() =>
            WorkspaceCloudflareMcpRemoteAdapter.FindExecutable();
        void IWorkspaceMcpQuickConnectAdapter.SaveQuickConnectExecutable(string path) =>
            WorkspaceCloudflareMcpRemoteAdapter.ExecutablePath = path;
        string IWorkspaceMcpQuickConnectAdapter.MissingExecutableMessage =>
            "Install cloudflared or select its executable in Advanced.";
        bool IWorkspaceMcpQuickConnectAdapter.CanQuickConnect(out string reason) =>
            CanConfigure(out reason);

        public string Id => AdapterId;
        public string DisplayName => "Cloudflare Named Tunnel (stable URL)";
        public bool Active => process != null && !process.HasExited;
        public bool Running => Active && !string.IsNullOrWhiteSpace(verifiedUrl);
        public string PublicEndpoint => Running ? verifiedUrl : "";
        public string Status => diagnostic;
        public bool SupportsAuthenticatedHttps => true;
        public bool SupportsRevocation => true;

        public void Start(string localEndpoint)
        {
            if (process != null)
                throw new InvalidOperationException("Disconnect the existing tunnel first.");
            if (!Uri.TryCreate(localEndpoint, UriKind.Absolute, out var local) ||
                local.Scheme != Uri.UriSchemeHttp || !local.IsLoopback ||
                local.AbsolutePath != "/mcp")
                throw new InvalidOperationException("Local MCP endpoint must be loopback.");
            if (!CanConfigure(out var reason))
                throw new InvalidOperationException(reason);
            if (!TryGetEndpoint(out _))
                throw new InvalidOperationException("Invalid HTTPS hostname.");

            var executable = WorkspaceCloudflareMcpRemoteAdapter.FindExecutable();
            var arguments = "tunnel --config " + Quote(ConfigPath) +
                " run " + Quote(TunnelName);
            var start = new ProcessStartInfo(executable, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            var launched = new Process { StartInfo = start };
            try
            {
                // Drain both streams to prevent blocked child processes.
                launched.OutputDataReceived += (_, line) => { };
                launched.ErrorDataReceived += (_, line) => { };
                if (!launched.Start())
                    throw new InvalidOperationException("cloudflared did not start.");
                process = launched;
                verifiedUrl = null;
                credentialId = null;
                probe = null;
                projectId = WorkspaceProjectIdentity.ProjectId;
                diagnostic = "Starting Cloudflare Named Tunnel...";
                startedAt = EditorApplication.timeSinceStartup;
                launched.BeginErrorReadLine();
                launched.BeginOutputReadLine();
                EditorApplication.update += Update;
            }
            catch
            {
                try { if (!launched.HasExited) launched.Kill(); }
                catch (Exception) { }
                launched.Dispose();
                process = null;
                throw;
            }
        }

        private void Update()
        {
            if (process == null) return;
            // Also cover listeners stopped outside the MCP Connections page.
            if (!WorkspaceMcpService.Running)
            {
                diagnostic = "Local MCP stopped; remote tunnel closed.";
                Cleanup(true);
                return;
            }
            if (process.HasExited)
            {
                var exitCode = process.ExitCode;
                diagnostic = "Cloudflare Named Tunnel exited (" + exitCode +
                    "). Check config.yml, credentials, DNS and whether the tunnel is already running.";
                Cleanup(false);
                return;
            }
            if (probe != null)
            {
                if (!probe.IsCompleted) return;
                var result = probe.IsFaulted || probe.IsCanceled ?
                    new WorkspaceMcpRemoteProbe.Result { Reason = "External HTTPS probe failed." } :
                    probe.Result;
                probe = null;
                RevokeProbeCredential();
                if (result.Verified)
                {
                    verifiedUrl = result.Url;
                    diagnostic = "Verified stable HTTPS URL + bearer authorization";
                }
                else
                {
                    diagnostic = "Named Tunnel verification failed: " + result.Reason +
                        " Check hostname ingress to the local MCP port.";
                    Cleanup(true);
                }
                return;
            }
            if (Running) return;
            if (EditorApplication.timeSinceStartup - startedAt > 75)
            {
                diagnostic = "Named Tunnel connection timed out. Check Cloudflare routing.";
                Cleanup(true);
                return;
            }
            if (EditorApplication.timeSinceStartup - startedAt < 2) return;
            try
            {
                if (!TryGetEndpoint(out var endpoint))
                    throw new InvalidOperationException("Invalid HTTPS public hostname.");
                var token = WorkspaceMcpClientRegistry.Create(
                    "Remote connectivity verification", false);
                credentialId = WorkspaceMcpClientRegistry.Authenticate("Bearer " + token);
                if (string.IsNullOrEmpty(credentialId))
                    throw new InvalidOperationException("Could not create verification credential.");
                diagnostic = "Verifying stable HTTPS endpoint and bearer permission...";
                probe = WorkspaceMcpRemoteProbe.VerifyAsync(endpoint, token, projectId);
            }
            catch (Exception ex)
            {
                RevokeProbeCredential();
                diagnostic = "Named Tunnel verification could not start: " + ex.GetType().Name;
                Cleanup(true);
            }
        }

        private void RevokeProbeCredential()
        {
            var id = credentialId;
            credentialId = null;
            if (string.IsNullOrEmpty(id)) return;
            try
            {
                WorkspaceMcpClientRegistry.Revoke(id);
                WorkspaceMcpClientRegistry.ForgetRevoked(id);
            }
            catch (Exception)
            {
                UnityEngine.Debug.LogWarning(
                    "[Unity AI Workspace] Named Tunnel probe credential cleanup failed.");
            }
        }

        private static string Quote(string value) =>
            "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";

        public void Stop()
        {
            Cleanup(true);
            diagnostic = "Stopped";
        }

        private void Cleanup(bool stopChild)
        {
            EditorApplication.update -= Update;
            var prior = process;
            process = null;
            verifiedUrl = null;
            probe = null;
            RevokeProbeCredential();
            if (prior == null) return;
            try
            {
                if (stopChild && !prior.HasExited)
                {
                    prior.Kill();
                    prior.WaitForExit(1500);
                }
            }
            catch (Exception) { }
            prior.Dispose();
        }
    }
}
