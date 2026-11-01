using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Optional, opt-in ngrok transport. Never starts the public tunnel on
    // compile, domain reload or Play; only an explicit Start action does that.
    // No auth token is saved in project source, process args or logs.
    internal sealed class WorkspaceNgrokMcpRemoteAdapter : IWorkspaceMcpQuickConnectAdapter
    {
        internal const string AdapterId = "ngrok";
        private const string Preferences = "UnityAIWorkspace.MCP.Remote.Ngrok.";
        private readonly object sync = new object();
        private Process process;
        private Task<WorkspaceMcpRemoteProbe.Result> probe;
        private string candidateUrl;
        private string verifiedUrl;
        private string diagnostic = "Stopped";
        private string probeClientId;
        private string localProjectId;
        private double startedAt;
        private string failureCategory;

        internal static string ExecutablePath
        {
            get => EditorPrefs.GetString(Preferences + "Executable", "");
            set => EditorPrefs.SetString(Preferences + "Executable", (value ?? "").Trim());
        }

        internal static string PreferredUrl
        {
            get => EditorPrefs.GetString(Preferences + "PreferredUrl", "");
            set
            {
                var url = (value ?? "").Trim().TrimEnd('/');
                if (url.Length != 0 &&
                    (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
                     parsed.Scheme != Uri.UriSchemeHttps ||
                     parsed.AbsolutePath != "/" || parsed.Query.Length != 0 ||
                     parsed.Fragment.Length != 0 || parsed.UserInfo.Length != 0))
                    throw new InvalidOperationException(
                        "Reserved URL must be an HTTPS origin, without path or credentials.");
                EditorPrefs.SetString(Preferences + "PreferredUrl", url);
            }
        }

        internal static string FindExecutable()
        {
            var file = Environment.OSVersion.Platform == PlatformID.Win32NT ?
                "ngrok.exe" : "ngrok";
            var saved = ExecutablePath;
            if (File.Exists(saved)) return saved;
            var folders = (Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator)
                .Where(x => !string.IsNullOrWhiteSpace(x));
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var candidates = folders.Concat(new[]
            {
                Path.Combine(local, "Microsoft", "WinGet", "Links"),
                Path.Combine(local, "ngrok"),
                Path.Combine(profile, "scoop", "shims")
            });
            foreach (var directory in candidates)
            {
                try
                {
                    var match = Path.Combine(directory.Trim().Trim('"'), file);
                    if (File.Exists(match)) return match;
                }
                catch (Exception) { }
            }
            return "";
        }

        string IWorkspaceMcpQuickConnectAdapter.FindQuickConnectExecutable() => FindExecutable();
        void IWorkspaceMcpQuickConnectAdapter.SaveQuickConnectExecutable(string path) =>
            ExecutablePath = path;
        string IWorkspaceMcpQuickConnectAdapter.MissingExecutableMessage =>
            "Install or configure ngrok. Check Advanced settings.";
        bool IWorkspaceMcpQuickConnectAdapter.CanQuickConnect(out string reason)
        {
            reason = "";
            return true;
        }

        public string Id => AdapterId;
        public string DisplayName => "ngrok (manual bearer clients)";
        public bool SupportsAuthenticatedHttps => true;
        public bool SupportsRevocation => true;
        public bool Active => process != null && !process.HasExited;
        public bool Running => Active &&
            !string.IsNullOrEmpty(verifiedUrl);
        public string PublicEndpoint => Running ? verifiedUrl : "";
        public string Status => diagnostic;
        internal bool Started => process != null && !process.HasExited;

        public void Start(string localEndpoint)
        {
            if (process != null)
                throw new InvalidOperationException("Stop the existing tunnel first.");
            if (!Uri.TryCreate(localEndpoint, UriKind.Absolute, out var local) ||
                !local.IsLoopback || local.Scheme != Uri.UriSchemeHttp ||
                local.AbsolutePath != "/mcp")
                throw new InvalidOperationException("Local MCP endpoint is not loopback.");
            var executable = ExecutablePath;
            if (!File.Exists(executable))
                throw new InvalidOperationException("Choose an installed ngrok executable.");
            var args = "http " + local.Port +
                " --log stdout --log-format json --inspect=false";
            if (!string.IsNullOrWhiteSpace(PreferredUrl))
                args += " --url " + Quote(PreferredUrl);
            var info = new ProcessStartInfo(executable, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            // ngrok's config holds its auth token; the Editor never injects it.
            var instance = new Process { StartInfo = info };
            try
            {
                instance.OutputDataReceived += (_, line) => Capture(line.Data);
                instance.ErrorDataReceived += (_, line) => Capture(line.Data);
                if (!instance.Start())
                    throw new InvalidOperationException("ngrok did not start.");
                process = instance;
                failureCategory = "";
                startedAt = EditorApplication.timeSinceStartup;
                localProjectId = WorkspaceProjectIdentity.ProjectId;
                diagnostic = "Starting ngrok · awaiting HTTPS endpoint";
                candidateUrl = null;
                verifiedUrl = null;
                instance.BeginOutputReadLine();
                instance.BeginErrorReadLine();
                EditorApplication.update += Update;
            }
            catch (Exception)
            {
                try { if (!instance.HasExited) instance.Kill(); }
                catch (Exception) { }
                instance.Dispose();
                process = null;
                throw;
            }
        }

        // Executed on background reader threads. Never calls Unity/Editor APIs.
        private void Capture(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length > 8192) return;
            try
            {
                var map = PlaytesterJson.Parse(line) as Dictionary<string, object>;
                if (map == null) return;
                var error = map.TryGetValue("err", out var errorValue) ?
                    errorValue as string : "";
                if (!string.IsNullOrEmpty(error))
                {
                    var category = error.Contains("ERR_NGROK_334") ?
                        "Endpoint already in use" :
                        error.Contains("ERR_NGROK_4018") ?
                        "ngrok authentication not configured" :
                        error.IndexOf("authentication", StringComparison.OrdinalIgnoreCase) >= 0 ?
                        "ngrok authentication rejected" :
                        "ngrok tunnel startup failed";
                    lock (sync) failureCategory = category;
                    return;
                }
                if (!string.Equals(map.TryGetValue("msg", out var msg) ?
                        msg as string : "", "started tunnel", StringComparison.Ordinal))
                    return;
                var url = map.TryGetValue("url", out var urlValue) ?
                    urlValue as string : null;
                if (!ValidUrl(url)) return;
                lock (sync) candidateUrl = url.TrimEnd('/') + "/mcp";
            }
            catch (Exception) { }
        }

        private static bool ValidUrl(string value) =>
            Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            uri.Port == 443 && uri.AbsolutePath == "/" &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            string.IsNullOrEmpty(uri.Query) &&
            string.IsNullOrEmpty(uri.Fragment);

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
                string category;
                lock (sync) category = failureCategory;
                diagnostic = "ngrok stopped (exit code " + process.ExitCode +
                    ") · " + (string.IsNullOrEmpty(category) ?
                        "check account/config and endpoint ownership" : category);
                Cleanup(false);
                return;
            }
            if (probe != null)
            {
                if (!probe.IsCompleted) return;
                var result = probe.IsFaulted || probe.IsCanceled ?
                    new WorkspaceMcpRemoteProbe.Result { Reason = "Remote verification failed." } :
                    probe.Result;
                probe = null;
                RevokeProbeCredential();
                if (result.Verified)
                {
                    verifiedUrl = result.Url;
                    diagnostic = "Verified HTTPS + bearer authorization · remote active";
                }
                else
                {
                    diagnostic = "Remote verification failed: " + result.Reason +
                        " · stop the tunnel before retrying";
                }
                return;
            }
            if (Running) return;
            if (string.IsNullOrEmpty(verifiedUrl) &&
                EditorApplication.timeSinceStartup - startedAt > 40)
            {
                diagnostic = "No verified HTTPS endpoint within startup timeout. " +
                    "Check ngrok configuration and endpoint ownership.";
                return;
            }
            string selected;
            lock (sync) selected = candidateUrl;
            if (string.IsNullOrEmpty(selected) ||
                !diagnostic.StartsWith("Starting ngrok", StringComparison.Ordinal))
                return;
            try
            {
                var token = WorkspaceMcpClientRegistry.Create(
                    "Remote connectivity verification", false);
                probeClientId = WorkspaceMcpClientRegistry.Authenticate("Bearer " + token);
                if (string.IsNullOrEmpty(probeClientId))
                    throw new InvalidOperationException("Probe identity missing.");
                diagnostic = "Checking remote HTTPS endpoint and token permissions...";
                var expected = localProjectId;
                probe = WorkspaceMcpRemoteProbe.VerifyAsync(selected, token, expected);
            }
            catch (Exception ex)
            {
                RevokeProbeCredential();
                diagnostic = "Cannot verify remote security: " + ex.GetType().Name;
            }
        }

        private void RevokeProbeCredential()
        {
            if (string.IsNullOrEmpty(probeClientId)) return;
            var id = probeClientId;
            probeClientId = null;
            try
            {
                WorkspaceMcpClientRegistry.Revoke(id);
                WorkspaceMcpClientRegistry.ForgetRevoked(id);
            }
            catch (Exception)
            {
                UnityEngine.Debug.LogWarning(
                    "[Unity AI Workspace] Remote probe credential cleanup failed.");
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
            var old = process;
            process = null;
            verifiedUrl = null;
            lock (sync) candidateUrl = null;
            probe = null;
            RevokeProbeCredential();
            if (old != null)
            {
                try
                {
                    if (stopChild && !old.HasExited)
                    {
                        old.Kill();
                        old.WaitForExit(1500);
                    }
                }
                catch (Exception) { }
                old.Dispose();
            }
        }

        private static string Quote(string value) =>
            "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
    }
}
