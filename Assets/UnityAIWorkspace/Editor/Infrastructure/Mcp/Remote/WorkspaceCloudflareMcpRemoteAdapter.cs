using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Short-lived development-only Cloudflare Quick Tunnel.
    // Requires cloudflared executable, but NO account/domain or token.
    // It provides HTTPS transport, NOT OAuth identity or access controls.
    internal sealed class WorkspaceCloudflareMcpRemoteAdapter : IWorkspaceMcpQuickConnectAdapter
    {
        internal const string AdapterId = "cloudflare-quick";
        private const string Preference = "UnityAIWorkspace.MCP.Remote.Cloudflare.Executable";
        private static readonly Regex QuickUrl = new Regex(
            @"https://[a-z0-9-]+\.trycloudflare\.com(?:/|\b)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant |
            RegexOptions.Compiled);
        private readonly object sync = new object();
        private Process process;
        private Task<WorkspaceMcpRemoteProbe.Result> probe;
        private string candidateUrl;
        private string verifiedUrl;
        private string credentialId;
        private string projectId;
        private string diagnostic = "Stopped";
        private double startedAt;

        internal static string ExecutablePath
        {
            get => EditorPrefs.GetString(Preference, "");
            set => EditorPrefs.SetString(Preference, (value ?? "").Trim());
        }

        internal static string FindExecutable()
        {
            if (File.Exists(ExecutablePath)) return ExecutablePath;
            var windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
            var names = windows ? new[]
            {
                "cloudflared.exe", "cloudflared-windows-amd64.exe",
                "cloudflared-windows-arm64.exe", "cloudflared-windows-386.exe"
            } : new[] { "cloudflared" };
            var folders = (Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator).Where(x => !string.IsNullOrWhiteSpace(x));
            var local = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);
            var home = Environment.GetFolderPath(
                Environment.SpecialFolder.UserProfile);
            folders = folders.Concat(new[]
            {
                Path.Combine(local, "Microsoft", "WinGet", "Links"),
                Path.Combine(home, "scoop", "shims"),
                Path.Combine(home, ".cloudflared"),
                Path.Combine(local, "cloudflared"),
                Path.Combine(home, "Downloads")
            });
            foreach (var dir in folders)
            {
                foreach (var name in names)
                {
                    try
                    {
                        var file = Path.Combine(dir.Trim().Trim('"'), name);
                        if (File.Exists(file)) return file;
                    }
                    catch (Exception) { }
                }
            }
            return "";
        }

        string IWorkspaceMcpQuickConnectAdapter.FindQuickConnectExecutable() => FindExecutable();
        void IWorkspaceMcpQuickConnectAdapter.SaveQuickConnectExecutable(string path) =>
            ExecutablePath = path;
        string IWorkspaceMcpQuickConnectAdapter.MissingExecutableMessage =>
            "Install cloudflared or select its executable in Advanced.";
        bool IWorkspaceMcpQuickConnectAdapter.CanQuickConnect(out string reason)
        {
            reason = "";
            return true;
        }

        public string Id => AdapterId;
        public string DisplayName => "Cloudflare Quick Tunnel";
        public string Status => diagnostic;
        public bool SupportsAuthenticatedHttps => true;
        public bool SupportsRevocation => true;
        public bool Active => process != null && !process.HasExited;
        public bool Running => Active &&
            !string.IsNullOrEmpty(verifiedUrl);
        public string PublicEndpoint => Running ? verifiedUrl : "";

        public void Start(string localEndpoint)
        {
            if (process != null) throw new InvalidOperationException(
                "Cloudflare tunnel is already starting or running.");
            if (!Uri.TryCreate(localEndpoint, UriKind.Absolute, out var uri) ||
                !uri.IsLoopback || uri.Scheme != Uri.UriSchemeHttp ||
                uri.AbsolutePath != "/mcp")
                throw new InvalidOperationException(
                    "Remote transport may forward only the local MCP listener.");

            var executable = FindExecutable();
            if (!File.Exists(executable))
                throw new InvalidOperationException(
                    "cloudflared was not found. Install it or browse to the executable.");
            var args = "tunnel --url http://127.0.0.1:" + uri.Port;
            var info = new ProcessStartInfo(executable, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            var launched = new Process { StartInfo = info };
            try
            {
                launched.OutputDataReceived += (_, line) => Capture(line.Data);
                launched.ErrorDataReceived += (_, line) => Capture(line.Data);
                if (!launched.Start()) throw new InvalidOperationException(
                    "cloudflared failed to launch.");
                process = launched;
                candidateUrl = null;
                verifiedUrl = null;
                credentialId = null;
                probe = null;
                projectId = WorkspaceProjectIdentity.ProjectId;
                diagnostic = "Starting Cloudflare Quick Tunnel...";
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

        // Called on background process reader threads. Never accesses Unity APIs.
        private void Capture(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length > 10000) return;
            var match = QuickUrl.Match(line);
            if (!match.Success) return;
            var origin = match.Value.TrimEnd('/');
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || uri.Port != 443 ||
                !uri.Host.EndsWith(".trycloudflare.com",
                    StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/")
                return;
            lock (sync) candidateUrl = origin + "/mcp";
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
                var exit = process.ExitCode;
                diagnostic = "cloudflared stopped (exit " + exit +
                    "). Check CLI installation, internet or local config.";
                Cleanup(false);
                return;
            }
            if (probe != null)
            {
                if (!probe.IsCompleted) return;
                var result = probe.IsFaulted || probe.IsCanceled ?
                    new WorkspaceMcpRemoteProbe.Result {
                        Reason = "External HTTPS request failed." } : probe.Result;
                probe = null;
                RevokeProbeCredential();
                if (result.Verified)
                {
                    verifiedUrl = result.Url;
                    diagnostic = "Verified HTTPS + bearer authorization · remote active";
                }
                else
                {
                    diagnostic = "Remote verification failed: " + result.Reason;
                    Cleanup(true);
                }
                return;
            }
            if (Running) return;
            if (EditorApplication.timeSinceStartup - startedAt > 55)
            {
                diagnostic = "Cloudflare Quick Tunnel timed out. Check cloudflared, " +
                    "network access and local config.yml.";
                Cleanup(true);
                return;
            }
            string candidate;
            lock (sync) candidate = candidateUrl;
            if (string.IsNullOrEmpty(candidate) ||
                !diagnostic.StartsWith("Starting Cloudflare", StringComparison.Ordinal))
                return;
            try
            {
                var token = WorkspaceMcpClientRegistry.Create(
                    "Remote connectivity verification", false);
                credentialId = WorkspaceMcpClientRegistry.Authenticate(
                    "Bearer " + token);
                if (string.IsNullOrEmpty(credentialId))
                    throw new InvalidOperationException("Could not create probe credential.");
                diagnostic = "Verifying external HTTPS and bearer permission...";
                probe = WorkspaceMcpRemoteProbe.VerifyAsync(
                    candidate, token, projectId);
            }
            catch (Exception ex)
            {
                RevokeProbeCredential();
                diagnostic = "Verification could not start: " + ex.GetType().Name;
                Cleanup(true);
            }
        }

        private void RevokeProbeCredential()
        {
            var id = credentialId;
            credentialId = null;
            if (string.IsNullOrWhiteSpace(id)) return;
            try
            {
                WorkspaceMcpClientRegistry.Revoke(id);
                WorkspaceMcpClientRegistry.ForgetRevoked(id);
            }
            catch (Exception)
            {
                UnityEngine.Debug.LogWarning(
                    "[Unity AI Workspace] Cloudflare probe credential cleanup failed.");
            }
        }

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
            lock (sync) candidateUrl = null;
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
