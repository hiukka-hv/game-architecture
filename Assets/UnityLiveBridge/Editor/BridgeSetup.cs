using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Process = System.Diagnostics.Process;

namespace UnityLiveBridge.Editor
{
    /// <summary>Editor-update setup workflow. No Python, terminal, admin install, or model API key.</summary>
    [InitializeOnLoad]
    internal static class BridgeSetup
    {
        private const string TunnelVersion = "2026.8.3";
        private static IEnumerator<AsyncOperation> routine;
        private static AsyncOperation waiting;
        private static UnityWebRequest request;
        private static Process tunnel;
        private static TunnelRecord record;
        private static bool openBrowser;
        private static double nextMonitor;
        private static int reconnects;
        private static bool fixedEndpointActive;
        private static bool ngrokActive;
        public static string Status { get; private set; } = "Not started";
        public static string Detail { get; private set; } = "Press Start to set up and verify the connection.";
        public static float Progress { get; private set; }
        public static bool Busy { get { return routine != null; } }
        public static bool Ready { get; private set; }
        public static bool Failed { get; private set; }
        public static string PublicUrl { get; private set; }
        public static string PrivateUrl { get { return Ready ? PublicUrl + "/" + BridgeMcp.Secret + "/mcp" : ""; } }
        private static string SetupRoot { get { return Path.Combine(BridgePaths.StateRoot, "Setup"); } }
        private static string RecordPath { get { return Path.Combine(SetupRoot, "Tunnel.json"); } }
        private static string LogPath { get { return Path.Combine(SetupRoot, "tunnel.log"); } }
        [Serializable] private sealed class TunnelRecord { public int pid, port; public long started; public string executable, url; }
        [Serializable] private sealed class InstallRecord { public string asset, hash; }
        static BridgeSetup()
        {
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += PauseForReload;
            EditorApplication.quitting += () => { PauseForReload(); BridgeNgrok.Stop(); StopTunnel(); };
            EditorApplication.delayCall += () => { if (BridgeSettings.instance.autoSetup && BridgeSettings.instance.enabled) Start(false); };
        }
        public static void Start(bool interactive = true)
        {
            if (Busy || BridgeDiagnostics.Busy) return;
            Failed = false; Ready = false; openBrowser = interactive;
            BridgeDiagnostics.BeginReport("Start Editor Bridge (automatic diagnostics)");
            BridgeDiagnostics.Log("CHECK: setup in progress; previous report cleared.");
            if (interactive) reconnects = 0;
            BridgeSettings.instance.autoSetup = true; BridgeSettings.instance.enabled = true; BridgeSettings.instance.Persist();
            routine = Setup().GetEnumerator();
        }
        public static void Stop()
        {
            BridgeDiagnostics.Cancel(); PauseForReload(); BridgeNgrok.Stop(); StopTunnel(); BridgeHost.Stop();
            BridgeSettings.instance.autoSetup = false; BridgeSettings.instance.Persist();
            BridgeDiagnostics.Log("STALE: bridge stopped after this report. Start again to refresh.");
            Ready = false; Failed = false; Status = "Stopped"; Detail = "MCP and tunnel disconnected."; Progress = 0;
        }
        private static void PauseForReload()
        {
            if (request != null) request.Abort();
            if (routine != null) routine.Dispose(); routine = null; waiting = null; request = null;
            // The owned tunnel is retained across assembly reload so its public hostname stays stable.
        }
        private static void Tick()
        {
            if (routine != null)
            {
                try
                {
                    if (request != null && request.downloadedBytes > 200UL * 1024 * 1024) throw new Exception("Download exceeded the 200 MiB safety limit. Verify the download source.");
                    if (waiting != null && !waiting.isDone) return;
                    if (routine.MoveNext()) waiting = routine.Current;
                    else { routine.Dispose(); routine = null; waiting = null; }
                }
                catch (Exception error)
                {
                    PauseForReload(); Failed = true; Ready = false; Status = "Setup failed";
                    Detail = Sanitize(error.Message) + "\nPress Start to retry. Verified downloads will be reused.";
                    if (ngrokActive && !string.IsNullOrEmpty(BridgeNgrok.ErrorCode)) Detail += "\nngrok: " + BridgeNgrok.ErrorCode;
                    BridgeDiagnostics.Log("FAIL: setup / " + Detail);
                    BridgeNgrok.Stop(); StopTunnel();
                }
            }
            if (Ready && (!fixedEndpointActive || ngrokActive) && EditorApplication.timeSinceStartup >= nextMonitor)
            {
                nextMonitor = EditorApplication.timeSinceStartup + 5;
                if (ngrokActive ? !BridgeNgrok.Running : tunnel == null || Exited(tunnel))
                {
                    Ready = false;
                    if (++reconnects <= BridgeSettings.instance.ReconnectAttempts) { Detail = "Tunnel disconnected. Reconnecting; update the ChatGPT URL if it changes."; Start(false); }
                    else { Failed = true; Status = "Tunnel repeatedly disconnected"; Detail = "Check the network, then press Start to retry."; }
                }
            }
        }
        private static void Step(string status, string detail, float progress) { Status = status; Detail = detail; Progress = progress; }
        private static IEnumerable<AsyncOperation> Setup()
        {
            Step("1/5 · Check project", "Checking scope and settings write access...", 0.05f);
            Directory.CreateDirectory(SetupRoot);
            fixedEndpointActive = BridgeSettings.instance.useFixedEndpoint;
            ngrokActive = fixedEndpointActive && BridgeSettings.instance.manageNgrok;
            if (!ngrokActive) BridgeNgrok.Stop();
            if (fixedEndpointActive)
            {
                ValidateFixedEndpoint();
                if (BridgeHost.Running && BridgeHost.Port != BridgeSettings.instance.fixedLocalPort) BridgeHost.Stop();
            }
            foreach (string root in BridgeSettings.instance.readRoots) BridgePaths.Normalize(root);
            foreach (string root in BridgeSettings.instance.writeRoots) BridgePaths.Normalize(root);
            string check = Path.Combine(SetupRoot, "write-check.tmp"); File.WriteAllText(check, "ok"); File.Delete(check);
            DateTime deadline = DateTime.UtcNow.AddSeconds(120);
            while (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { if (DateTime.UtcNow > deadline) throw new Exception("Unity is still compiling or importing. Check Console and retry."); yield return null; }
            BridgeHost.Start(); if (!BridgeHost.Running) throw new Exception("Editor bridge: " + BridgeHost.LastError);
            Step("2/5 · Local MCP", "Checking MCP and reading the project through loopback...", 0.2f);
            foreach (var wait in Probe(BridgeHost.LocalMcpUrl, 3)) yield return wait;
            foreach (var wait in BridgeDiagnostics.CheckEndpoint(BridgeHost.LocalMcpUrl, "LOCAL", line => { Detail = line; BridgeDiagnostics.Log(line); }, r => request = r)) yield return wait;

            Step("3/5 · Prepare tunnel", "Downloading cloudflared if needed. No Python or administrator access required.", 0.35f);
            if (fixedEndpointActive)
            {
                StopTunnel();
                PublicUrl = BridgeSettings.instance.fixedBaseUrl.Trim().TrimEnd('/');
                if (ngrokActive) BridgeNgrok.Start(BridgeHost.Port, PublicUrl);
                Step("4/5 · Fixed HTTPS", ngrokActive ? "Starting ngrok with the configured stable domain..." : "Using your externally managed tunnel. Ensure it routes to the configured loopback port.", 0.65f);
            }
            else
            {
            AttachOwnedTunnel();
            if (tunnel != null && record.port == BridgeHost.Port && !string.IsNullOrEmpty(record.url))
            { PublicUrl = record.url; }
            else
            {
                StopTunnel();
                string asset, expected; SelectAsset(out asset, out expected);
                string directory = Path.Combine(SetupRoot, TunnelVersion); Directory.CreateDirectory(directory);
                string executable = Path.Combine(directory, Application.platform == RuntimePlatform.WindowsEditor ? "cloudflared.exe" : "cloudflared");
                string installedPath = Path.Combine(directory, "installed.json");
                bool installed = false;
                try { var installedRecord = JsonUtility.FromJson<InstallRecord>(File.ReadAllText(installedPath)); installed = installedRecord.asset == asset && File.Exists(executable) && BridgePaths.HashFile(executable) == installedRecord.hash; } catch { }
                if (!installed)
                {
                    string archive = Path.Combine(directory, asset + ".download");
                    string url = "https://github.com/cloudflare/cloudflared/releases/download/" + TunnelVersion + "/" + asset;
                    foreach (var wait in Download(url, archive, expected)) yield return wait;
                    if (asset.EndsWith(".tgz", StringComparison.Ordinal)) ExtractTunnel(archive, executable);
                    else { if (File.Exists(executable)) File.Delete(executable); File.Move(archive, executable); }
                    if (File.Exists(archive)) File.Delete(archive);
                    if (Application.platform != RuntimePlatform.WindowsEditor)
                        foreach (var wait in RunUtility("/bin/chmod", "700 " + Quote(executable), 10)) yield return wait;
                    BridgePaths.WriteState(installedPath, JsonUtility.ToJson(new InstallRecord { asset = asset, hash = BridgePaths.HashFile(executable) }));
                }
                foreach (var wait in RunUtility(executable, "--version", 15)) yield return wait;
                Step("4/5 · Connect HTTPS", "Starting a Quick Tunnel without a Cloudflare account...", 0.65f);
                if (File.Exists(LogPath)) File.Delete(LogPath);
                tunnel = Process.Start(new ProcessStartInfo {
                    FileName = executable,
                    Arguments = "tunnel --no-autoupdate --protocol http2 --loglevel info --logfile " + Quote(LogPath) + " --url http://127.0.0.1:" + BridgeHost.Port,
                    WorkingDirectory = SetupRoot, UseShellExecute = false, CreateNoWindow = true
                });
                if (tunnel == null) throw new Exception("Could not start cloudflared.");
                record = new TunnelRecord { pid = tunnel.Id, started = tunnel.StartTime.ToUniversalTime().Ticks, port = BridgeHost.Port, executable = executable, url = "" };
                SaveRecord();
                deadline = DateTime.UtcNow.AddSeconds(BridgeSettings.instance.TunnelStartupTimeout); PublicUrl = null;
                while (string.IsNullOrEmpty(PublicUrl))
                {
                    if (Exited(tunnel)) throw new Exception("cloudflared exited. Check Setup/tunnel.log, network access, antivirus and existing cloudflared configuration.");
                    string log = ReadLog(); Match match = Regex.Match(log, @"https://[a-z0-9]+(?:-[a-z0-9]+)*\.trycloudflare\.com\b");
                    if (match.Success) PublicUrl = match.Value;
                    if (DateTime.UtcNow > deadline) throw new Exception("Tunnel URL was not available before the startup timeout. Check Cloudflare access and your .cloudflared configuration.");
                    yield return null;
                }
                record.url = PublicUrl; SaveRecord();
            }
            }
            Uri publicUri;
            if (!Uri.TryCreate(PublicUrl, UriKind.Absolute, out publicUri) || publicUri.Scheme != "https" || (!fixedEndpointActive && !publicUri.Host.EndsWith(".trycloudflare.com", StringComparison.Ordinal))) throw new Exception("Invalid tunnel address.");
            BridgeHost.SetPublicHost(publicUri.Host);
            var settings = BridgeSettings.instance;
            if (!string.Equals(settings.publicBaseUrl, PublicUrl, StringComparison.OrdinalIgnoreCase))
            {
                settings.previousPublicBaseUrl = settings.publicBaseUrl;
                settings.publicBaseUrl = PublicUrl;
                settings.endpointChangedUtc = DateTime.UtcNow.ToString("O");
                settings.Persist();
            }
            BridgeDiagnostics.Log("CHECK: endpoint host / " + publicUri.Host);
            if (!string.IsNullOrEmpty(settings.previousPublicBaseUrl))
                BridgeDiagnostics.Log("CHECK: previous endpoint host / " + new Uri(settings.previousPublicBaseUrl).Host + " / changed UTC " + settings.endpointChangedUtc);
            Step("5/5 · Verify HTTPS", "Checking public MCP and matching the Unity session...", 0.85f);
            foreach (var wait in Probe(PublicUrl + "/" + BridgeMcp.Secret + "/mcp", 8)) yield return wait;
            foreach (var wait in BridgeDiagnostics.CheckEndpoint(PublicUrl + "/" + BridgeMcp.Secret + "/mcp", "HTTPS", line => { Detail = line; BridgeDiagnostics.Log(line); }, r => request = r)) yield return wait;
            Ready = true; Failed = false; Progress = 1;
            BridgeDiagnostics.Log("PASS: automatic local + HTTPS MCP checks completed. ChatGPT plugin registration is not verified.");
            Status = "Ready to connect to ChatGPT";
            Detail = "MCP and HTTPS checks passed. Copy URL, add Unity Live Bridge in ChatGPT Plugins, then select it in your conversation.";
            if (openBrowser)
            {
                EditorGUIUtility.systemCopyBuffer = PrivateUrl;
                Application.OpenURL(BridgeMetadata.ChatGPTPluginsUrl);
                Detail = "Private URL copied and ChatGPT Plugins opened. Add the URL using None/No authentication, then select the plugin in chat.";
            }
        }
        internal static void ValidateFixedEndpoint()
        {
            var settings = BridgeSettings.instance;
            Uri uri;
            if (!Uri.TryCreate(settings.fixedBaseUrl.Trim(), UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
                uri.AbsolutePath != "/" || uri.Host.EndsWith(".trycloudflare.com", StringComparison.OrdinalIgnoreCase))
                throw new Exception("Enter a stable HTTPS origin, for example https://unity.example.com, without a path, credentials, query or fragment. Quick Tunnel domains are not fixed endpoints.");
            if (settings.fixedLocalPort < 1024 || settings.fixedLocalPort > 65535)
                throw new Exception("Fixed local port must be between 1024 and 65535.");
        }
        public static bool NeedsEndpointAcknowledgement
        {
            get { return Ready && BridgeSettings.instance.acknowledgedEndpointHash != EndpointHash; }
        }
        private static string EndpointHash
        {
            get { using (var sha = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(PrivateUrl))); }
        }
        public static void AcknowledgeEndpoint()
        {
            if (!Ready) return;
            BridgeSettings.instance.acknowledgedEndpointHash = EndpointHash;
            BridgeSettings.instance.Persist();
        }
        private static IEnumerable<AsyncOperation> Download(string url, string destination, string hash)
        {
            if (File.Exists(destination) && BridgePaths.HashFile(destination) == hash) yield break;
            for (int attempt = 1; attempt <= BridgeSettings.instance.DownloadAttempts; attempt++)
            {
                if (File.Exists(destination)) File.Delete(destination);
                using (var download = UnityWebRequest.Get(url))
                {
                    request = download; download.timeout = BridgeSettings.instance.DownloadTimeout; download.downloadHandler = new DownloadHandlerFile(destination); download.SetRequestHeader("User-Agent", "UnityLiveBridge/" + BridgeMetadata.Version);
                    Detail = "Downloading cloudflared from Cloudflare GitHub (attempt " + attempt + "/" + BridgeSettings.instance.DownloadAttempts + ")...";
                    yield return download.SendWebRequest(); request = null;
                    if (download.result == UnityWebRequest.Result.Success && File.Exists(destination) && BridgePaths.HashFile(destination) == hash) yield break;
                }
                if (File.Exists(destination)) File.Delete(destination);
                if (attempt < BridgeSettings.instance.DownloadAttempts) { DateTime next = DateTime.UtcNow.AddSeconds(attempt * 2); while (DateTime.UtcNow < next) yield return null; }
            }
            throw new Exception("cloudflared download or SHA-256 verification failed after retries. Check github.com access; unverified files will not run.");
        }
        private static IEnumerable<AsyncOperation> Probe(string url, int attempts)
        {
            // Tools/call tests the main-thread dispatcher, not merely that a TCP port is open.
            string payload = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"unity_project_info\",\"arguments\":{}}}";
            string error = "No response";
            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                using (var probe = new UnityWebRequest(url, "POST"))
                {
                    request = probe; probe.timeout = BridgeSettings.instance.ConnectionTimeout; probe.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload)); probe.downloadHandler = new DownloadHandlerBuffer();
                    probe.SetRequestHeader("Content-Type", "application/json"); probe.SetRequestHeader("Accept", "application/json, text/event-stream"); probe.SetRequestHeader("X-ULB-Probe", BridgeHost.SessionId);
                    yield return probe.SendWebRequest(); request = null;
                    bool verified = false;
                    if (probe.result == UnityWebRequest.Result.Success)
                    {
                        try
                        {
                            var response = BridgeJson.Parse(probe.downloadHandler.text) as Dictionary<string, object>;
                            var result = BridgeMcp.Get(response, "result") as Dictionary<string, object>;
                            var data = BridgeMcp.Get(result, "structuredContent") as Dictionary<string, object>;
                            verified = (BridgeMcp.Get(data, "sessionId") as string) == BridgeHost.SessionId && Equals(BridgeMcp.Get(result, "isError"), false);
                            error = "MCP response did not match the project or Unity session.";
                        }
                        catch { error = "MCP returned invalid JSON."; }
                    }
                    else error = "HTTP " + probe.responseCode + " / " + probe.error;
                    if (verified) yield break;
                }
                if (attempt < attempts) { DateTime next = DateTime.UtcNow.AddSeconds(2); while (DateTime.UtcNow < next) yield return null; }
            }
            throw new Exception("MCP check failed: " + error);
        }
        private static IEnumerable<AsyncOperation> RunUtility(string executable, string args, int seconds)
        {
            using (var process = Process.Start(new ProcessStartInfo { FileName = executable, Arguments = args, UseShellExecute = false, CreateNoWindow = true }))
            {
                if (process == null) throw new Exception("Could not start the helper process.");
                DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
                try
                {
                    while (!process.HasExited) { if (DateTime.UtcNow > deadline) throw new Exception("Helper process timed out."); yield return null; }
                    if (process.ExitCode != 0) throw new Exception("Helper process returned error " + process.ExitCode + ". Check executable permissions and operating system support.");
                }
                finally { if (!Exited(process)) try { process.Kill(); } catch { } }
            }
        }
        private static void AttachOwnedTunnel()
        {
            if (tunnel != null && !Exited(tunnel)) return;
            tunnel = null; record = null;
            try
            {
                var saved = JsonUtility.FromJson<TunnelRecord>(File.ReadAllText(RecordPath));
                string root = Path.GetFullPath(SetupRoot) + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(saved.executable).StartsWith(root, StringComparison.Ordinal)) return;
                var process = Process.GetProcessById(saved.pid);
                if (process.StartTime.ToUniversalTime().Ticks != saved.started || !string.Equals(Path.GetFullPath(process.MainModule.FileName), Path.GetFullPath(saved.executable), Application.platform == RuntimePlatform.WindowsEditor ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) { process.Dispose(); return; }
                tunnel = process; record = saved;
            }
            catch { }
        }
        private static void StopTunnel()
        {
            AttachOwnedTunnel();
            if (tunnel != null) { try { if (!tunnel.HasExited) tunnel.Kill(); } catch { } tunnel.Dispose(); tunnel = null; }
            record = null; PublicUrl = null;
            try { if (File.Exists(RecordPath)) File.Delete(RecordPath); } catch { }
        }
        private static bool Exited(Process process) { try { return process.HasExited; } catch { return true; } }
        private static void SaveRecord() { BridgePaths.WriteState(RecordPath, JsonUtility.ToJson(record)); }
        private static string ReadLog()
        {
            try { using (var stream = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var reader = new StreamReader(stream)) { if (stream.Length > 262144) stream.Seek(-262144, SeekOrigin.End); return reader.ReadToEnd(); } } catch (IOException) { return ""; }
        }
        private static string Sanitize(string message) { return string.IsNullOrEmpty(BridgeMcp.Secret) ? message : message.Replace(BridgeMcp.Secret, "[private]"); }
        internal static string Quote(string value)
        {
            var output = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value) { if (c == '\\') { slashes++; continue; } if (c == '"') { output.Append('\\', slashes * 2 + 1).Append(c); slashes = 0; continue; } output.Append('\\', slashes).Append(c); slashes = 0; }
            return output.Append('\\', slashes * 2).Append('"').ToString();
        }
        private static void SelectAsset(out string asset, out string hash)
        {
            bool arm = SystemInfo.processorType.IndexOf("ARM", StringComparison.OrdinalIgnoreCase) >= 0 || SystemInfo.processorType.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0;
            if (Application.platform == RuntimePlatform.WindowsEditor) { asset = "cloudflared-windows-amd64.exe"; hash = "83e726ed18ea78c5ad5213c4c3a3a27051393950d2bc8ed4de69bec12d14eaae"; }
            else if (Application.platform == RuntimePlatform.OSXEditor && arm) { asset = "cloudflared-darwin-arm64.tgz"; hash = "50a04624531e7a98ddb65f1223905e32f84e7488ed3ee8dadcd3260aa8932603"; }
            else if (Application.platform == RuntimePlatform.OSXEditor) { asset = "cloudflared-darwin-amd64.tgz"; hash = "936aa4ed783b0e191fac48e7140c34605b25d8d5c0495c3599c90e350ae6e4c4"; }
            else if (Application.platform == RuntimePlatform.LinuxEditor && arm) { asset = "cloudflared-linux-arm64"; hash = "4bcfd35521a7cbc545ebfd5d57334a71ee180e2a64874981f374c81472118391"; }
            else if (Application.platform == RuntimePlatform.LinuxEditor) { asset = "cloudflared-linux-amd64"; hash = "f29324fe934d1e100617484c78deef803c4dc2cd351d645bbde42e96b4fccc5e"; }
            else throw new Exception("Automatic setup is unavailable on this operating system.");
        }
        private static void ExtractTunnel(string archive, string destination)
        {
            // Extract only the named regular file to a fixed destination; never trust archive paths.
            using (var input = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress))
            {
                var header = new byte[512]; long total = 0;
                while (true)
                {
                    ReadExact(input, header, 512); string name = Encoding.UTF8.GetString(header, 0, 100).TrimEnd('\0');
                    if (string.IsNullOrEmpty(name)) break;
                    long size = Convert.ToInt64(Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' '), 8);
                    if (size < 0 || size > 160L * 1024 * 1024 || (total += size + 512) > 200L * 1024 * 1024) throw new Exception("Tunnel archive exceeded the safety limit.");
                    bool selected = (name == "cloudflared" || name == "./cloudflared") && (header[156] == 0 || header[156] == '0');
                    using (var output = selected ? File.Create(destination) : null)
                    {
                        var buffer = new byte[8192]; long remaining = size;
                        while (remaining > 0) { int count = (int)Math.Min(buffer.Length, remaining); ReadExact(input, buffer, count); if (output != null) output.Write(buffer, 0, count); remaining -= count; }
                    }
                    int padding = (int)((512 - size % 512) % 512); if (padding > 0) ReadExact(input, header, padding);
                    if (selected) return;
                }
            }
            throw new Exception("cloudflared executable was not found in the verified archive.");
        }
        private static void ReadExact(Stream input, byte[] buffer, int count) { int offset = 0; while (offset < count) { int read = input.Read(buffer, offset, count - offset); if (read <= 0) throw new EndOfStreamException("Tunnel archive is incomplete."); offset += read; } }
    }
}
