using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace UnityLiveBridge.Editor
{
    [InitializeOnLoad]
    internal static class BridgeDiagnostics
    {
        private const string ReportKey = "UnityLiveBridge.Diagnostics";
        private static IEnumerator<AsyncOperation> routine;
        private static AsyncOperation waiting;
        private static UnityWebRequest activeRequest;
        public static bool Busy { get { return routine != null; } }
        public static string Report { get { return SessionState.GetString(ReportKey, ""); } }
        static BridgeDiagnostics()
        {
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.quitting += Cancel;
        }
        public static string Redact(string value)
        {
            value = value ?? "";
            if (!string.IsNullOrEmpty(BridgeMcp.Secret)) value = value.Replace(BridgeMcp.Secret, "[secret]");
            value = Regex.Replace(value, @"https?://\S+", "[endpoint]");
            return Regex.Replace(value, @"\b[a-fA-F0-9]{64}\b", "[secret]");
        }
        internal static void Log(string line) { SessionState.SetString(ReportKey, Report + Redact(line) + "\n"); }
        internal static void BeginReport(string source)
        {
            SessionState.SetString(ReportKey, BridgeMetadata.DisplayName + " " + BridgeMetadata.Version + " diagnostics\nUTC: " + DateTime.UtcNow.ToString("O") + "\nUnity: " + Application.unityVersion + "\nSource: " + source + "\n");
        }
        [MenuItem("Tools/Unity Live Bridge/Diagnose Connection")]
        private static void OpenAndStart() { BridgeWindow.Open(); Start(); }
        public static void Start()
        {
            if (Busy) return;
            if (BridgeSetup.Busy) return;
            BeginReport("Diagnose Connection");
            Log("Setup: " + BridgeSetup.Status + "\n" + BridgeSetup.Detail);
            routine = Run().GetEnumerator();
        }
        public static void Cancel()
        {
            if (!Busy) return;
            Log("CANCELLED: stopped or assembly reload; run Diagnose again.");
            Finish();
        }
        private static void Finish()
        {
            if (activeRequest != null) activeRequest.Abort();
            if (routine != null) routine.Dispose();
            routine = null; activeRequest = null; waiting = null;
        }
        private static void Tick()
        {
            if (!Busy || (waiting != null && !waiting.isDone)) return;
            try
            {
                if (routine.MoveNext()) waiting = routine.Current;
                else Finish();
            }
            catch (Exception error) { Log("FAIL: " + error.GetType().Name + " / " + error.Message); Finish(); }
        }
        private static IEnumerable<AsyncOperation> Run()
        {
            if (!BridgeHost.Running) throw new Exception("Local server stopped. Press Start Editor Bridge first; setup details are shown above.");
            foreach (var wait in CheckEndpoint(BridgeHost.LocalMcpUrl, "LOCAL", Log, r => activeRequest = r)) yield return wait;
            if (string.IsNullOrEmpty(BridgeSetup.PublicUrl)) throw new Exception("No HTTPS tunnel URL. Complete setup first.");
            foreach (var wait in CheckEndpoint(BridgeSetup.PublicUrl + "/" + BridgeMcp.Secret + "/mcp", "HTTPS", Log, r => activeRequest = r)) yield return wait;
            Log("PASS: local and public MCP handshake, tools and project session. This does not prove reachability from ChatGPT or successful plugin registration.");
        }
        // Shared by diagnostics and setup; all operations are read-only.
        internal static IEnumerable<AsyncOperation> CheckEndpoint(string url, string label, Action<string> log, Action<UnityWebRequest> track)
        {
            string session = BridgeHost.SessionId;
            string version = null;
            string[] methods = { "initialize", "notifications/initialized", "tools/list", "tools/call" };
            for (int step = 0; step < methods.Length; step++)
            {
                string method = methods[step];
                var message = BridgeJson.Map("jsonrpc", "2.0", "method", method);
                if (step != 1) message["id"] = step + 1;
                if (step == 0) message["params"] = BridgeJson.Map("protocolVersion", BridgeMcp.PreferredProtocolVersion, "capabilities", BridgeJson.Map(), "clientInfo", BridgeJson.Map("name", "unity-bridge-diagnostics", "version", BridgeMetadata.Version));
                else if (step == 3) message["params"] = BridgeJson.Map("name", "unity_project_info", "arguments", BridgeJson.Map());
                string stage = label + " / " + method;
                log("CHECK: " + stage);
                using (var request = new UnityWebRequest(url, "POST"))
                {
                    track(request);
                    try
                    {
                        request.timeout = BridgeSettings.instance.ConnectionTimeout;
                        request.redirectLimit = 0;
                        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(BridgeJson.Stringify(message)));
                        request.downloadHandler = new DownloadHandlerBuffer();
                        request.SetRequestHeader("Content-Type", "application/json");
                        request.SetRequestHeader("Accept", "application/json, text/event-stream");
                        request.SetRequestHeader("X-ULB-Probe", session);
                        request.SetRequestHeader("MCP-Protocol-Version", version ?? BridgeMcp.PreferredProtocolVersion);
                        yield return request.SendWebRequest();
                        if (request.result != UnityWebRequest.Result.Success)
                            throw new Exception(stage + ": HTTP " + request.responseCode + " / " + request.result + " / " + Redact(request.error) + ". " + Hint(request.responseCode));
                        if (session != BridgeHost.SessionId) throw new Exception(stage + ": Unity session changed; retry.");
                        if (step == 1)
                        {
                            if (request.responseCode != 202) throw new Exception(stage + ": expected HTTP 202, received " + request.responseCode);
                        }
                        else
                        {
                            Dictionary<string, object> response;
                            try { response = BridgeJson.Parse(request.downloadHandler.text) as Dictionary<string, object>; }
                            catch { throw new Exception(stage + ": HTTP " + request.responseCode + ", invalid JSON response (body omitted). Check tunnel/proxy."); }
                            var result = BridgeMcp.Get(response, "result") as Dictionary<string, object>;
                            if (BridgeMcp.Get(response, "error") != null) throw new Exception(stage + ": JSON-RPC error (body omitted).");
                            if (result == null || !Equals(BridgeMcp.Get(response, "id"), (long)(step + 1)) || (BridgeMcp.Get(response, "jsonrpc") as string) != "2.0") throw new Exception(stage + ": invalid JSON-RPC result/id.");
                            if (step == 0)
                            {
                                version = BridgeMcp.Get(result, "protocolVersion") as string;
                                if (!BridgeMcp.SupportsProtocol(version)) throw new Exception(stage + ": unsupported negotiated protocol.");
                            }
                            if (step == 2)
                            {
                                var tools = BridgeMcp.Get(result, "tools") as List<object>;
                                if (tools == null || tools.Count != 13) throw new Exception(stage + ": expected 13 tools.");
                            }
                            if (step == 3)
                            {
                                var data = BridgeMcp.Get(result, "structuredContent") as Dictionary<string, object>;
                                if (!Equals(BridgeMcp.Get(result, "isError"), false) || (BridgeMcp.Get(data, "sessionId") as string) != session) throw new Exception(stage + ": project read failed or wrong Unity session.");
                            }
                        }
                        log("PASS: " + stage + " / HTTP " + request.responseCode);
                    }
                    finally { track(null); }
                }
            }
        }
        private static string Hint(long code)
        {
            if (code == 0) return "No HTTP response: inspect DNS, TLS, connection or timeout; keep Editor responsive.";
            if (code == 401 || code == 403) return "Authentication/host/origin rejected; verify tunnel routing.";
            if (code == 404) return "Endpoint not found; verify current bridge path.";
            if (code >= 500) return "Tunnel/upstream unavailable or Editor timed out.";
            return "Server rejected the MCP HTTP request.";
        }
    }
}
