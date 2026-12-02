using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    /// <summary>Loopback TCP transport; all Unity API calls are dispatched on Editor update.</summary>
    [InitializeOnLoad]
    internal static class BridgeHost
    {
        private static readonly object trafficGate = new object();
        private static readonly Queue<string> traffic = new Queue<string>();
        public static string TrafficReport
        {
            get { lock (trafficGate) return "External HTTP requests (UTC, last 80 events; setup probes excluded):\n" + (traffic.Count == 0 ? "No requests recorded in this Editor domain.\n" : string.Join("\n", traffic.ToArray()) + "\n"); }
        }
        public static void ClearTraffic() { lock (trafficGate) traffic.Clear(); }
        private static void RecordTraffic(string detail)
        {
            lock (trafficGate)
            {
                while (traffic.Count >= 80) traffic.Dequeue();
                traffic.Enqueue(DateTime.UtcNow.ToString("HH:mm:ss.fff") + " " + detail);
            }
        }
        private sealed class Pending
        {
            public readonly object gate = new object();
            public readonly ManualResetEvent completed = new ManualResetEvent(false);
            public string body;
            public string session;
            public string reply;
            public bool cancelled;
            public bool mcp, localProbe;
            public DateTime deadline;
        }
        private static readonly ConcurrentQueue<Pending> queue = new ConcurrentQueue<Pending>();
        private static TcpListener listener;
        private static Thread thread;
        private static volatile bool running;
        private const int MaxConnections = 16;
        private const int RequestReadSeconds = 10;
        private static int activeConnections;
        private static string token;
        private static volatile string publicHost = "";
        public static string LocalMcpUrl { get { return "http://127.0.0.1:" + Port + "/" + BridgeMcp.Secret + "/mcp"; } }
        public static void SetPublicHost(string host) { publicHost = host ?? ""; }
        public static string SessionId { get; private set; }
        public static int Port { get; private set; }
        public static bool Running { get { return running; } }
        public static string LastError { get; private set; }
        private static string DescriptorPath { get { return Path.Combine(BridgePaths.StateRoot, "Editor.json"); } }
        static BridgeHost()
        {
            EditorApplication.update += Pump;
            AssemblyReloadEvents.beforeAssemblyReload += () => Stop(false);
            EditorApplication.quitting += () => Stop(false);
            Application.logMessageReceived += (message, stack, type) => { if (running) BridgeActions.Log(type.ToString(), message, stack); };
            CompilationPipeline.assemblyCompilationFinished += (assembly, messages) => {
                if (!running) return;
                foreach (var message in messages) BridgeActions.Log(message.type.ToString(), message.file + ":" + message.line + " " + message.message);
            };
            EditorApplication.delayCall += () => { if (BridgeSettings.instance.enabled) Start(); };
        }
        public static void Start()
        {
            if (running) return;
            try
            {
                byte[] bytes = new byte[32]; using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                token = Convert.ToBase64String(bytes); SessionId = Guid.NewGuid().ToString("N");
                BridgeMcp.Initialize();
                int previousPort = BridgeSettings.instance.useFixedEndpoint ? BridgeSettings.instance.fixedLocalPort : SessionState.GetInt("UnityLiveBridge.Port", 0);
                listener = new TcpListener(IPAddress.Loopback, previousPort);
                try { listener.Start(16); } catch (SocketException) { listener.Stop(); if (BridgeSettings.instance.useFixedEndpoint) throw; listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(16); }
                Port = ((IPEndPoint)listener.LocalEndpoint).Port; SessionState.SetInt("UnityLiveBridge.Port", Port);
                BridgePaths.WriteState(DescriptorPath, JsonUtility.ToJson(new BridgeDescriptor { port = Port, token = token, sessionId = SessionId }));
                running = true; LastError = ""; BridgeSettings.instance.enabled = true; BridgeSettings.instance.Persist();
                var acceptingListener = listener;
                thread = new Thread(() => Accept(acceptingListener)) { IsBackground = true, Name = "Unity Live Bridge" }; thread.Start();
            }
            catch (Exception error) { LastError = error.Message; running = false; if (listener != null) listener.Stop(); }
        }
        public static void Stop(bool disable = true)
        {
            running = false; if (listener != null) listener.Stop(); listener = null;
            Pending pending;
            while (queue.TryDequeue(out pending)) Complete(pending, pending.mcp ? BridgeMcp.Error(null, -32000, "Unity is reloading. Reconnect and inspect proposal status.") : JsonUtility.ToJson(BridgeReply.Failure("editor_reloading", "Unity is closing/reloading. Reconnect and read proposal status before retrying writes.")));
            try { if (File.Exists(DescriptorPath)) File.Delete(DescriptorPath); } catch (IOException) { }
            if (disable) { BridgeSettings.instance.enabled = false; BridgeSettings.instance.Persist(); }
        }
        private static void Accept(TcpListener acceptingListener)
        {
            while (running)
            {
                try
                {
                    var client = acceptingListener.AcceptTcpClient();
                    // Bound concurrent connections so slow or idle clients cannot exhaust the thread pool.
                    if (Interlocked.Increment(ref activeConnections) > MaxConnections) { Interlocked.Decrement(ref activeConnections); client.Close(); continue; }
                    ThreadPool.QueueUserWorkItem(_ => { try { Handle(client); } finally { Interlocked.Decrement(ref activeConnections); } });
                }
                catch (SocketException) { break; }
                catch (ObjectDisposedException) { break; }
            }
        }
        private static void Handle(TcpClient client)
        {
            using (client)
            {
                client.ReceiveTimeout = 5000; client.SendTimeout = 5000;
                bool localProbe = false; string stage = "headers"; string route = "unknown";
                try
                {
                    using (var stream = client.GetStream())
                    {
                        Action<int, string> respond = (status, payload) => {
                            if (!localProbe) RecordTraffic(route + " / " + stage + " / HTTP " + status);
                            Reply(stream, status, payload);
                        };
                        string acceptedSession = SessionId;
                        var headerBytes = new List<byte>();
                        DateTime readDeadline = DateTime.UtcNow.AddSeconds(RequestReadSeconds);
                        while (headerBytes.Count < 16384)
                        {
                            if (DateTime.UtcNow > readDeadline) return;
                            int next = stream.ReadByte(); if (next < 0) return; headerBytes.Add((byte)next);
                            int n = headerBytes.Count;
                            if (n >= 4 && headerBytes[n - 4] == 13 && headerBytes[n - 3] == 10 && headerBytes[n - 2] == 13 && headerBytes[n - 1] == 10) break;
                        }
                        if (headerBytes.Count >= 16384) { respond(413, "{}"); return; }
                        string[] lines = Encoding.ASCII.GetString(headerBytes.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
                        string[] first = lines[0].Split(' ');
                        if (first.Length != 3) { respond(400, "{}"); return; }
                        stage = "route";
                        bool mcp = ConstantTimeEquals(first[1], "/" + BridgeMcp.Secret + "/mcp");
                        route = mcp ? "MCP" : first[1] == "/rpc" ? "RPC" : "unknown path";
                        if (!mcp && first[1] != "/rpc") { respond(404, "{}"); return; }
                        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (string line in lines)
                        {
                            int separator = line.IndexOf(':'); if (separator > 0) headers[line.Substring(0, separator)] = line.Substring(separator + 1).Trim();
                        }
                        string probe;
                        localProbe = headers.TryGetValue("X-ULB-Probe", out probe) && probe == SessionId;
                        if (!localProbe) RecordTraffic(route + " / received " + (first[0] == "POST" ? "POST" : first[0] == "GET" ? "GET" : "other method"));
                        stage = "authorization";
                        string auth;
                        if (!mcp && (!headers.TryGetValue("Authorization", out auth) || !ConstantTimeEquals(auth, "Bearer " + token))) { respond(401, "{}"); return; }
                        stage = "origin";
                        if (headers.ContainsKey("Origin")) { respond(403, "{}"); return; }
                        stage = "host";
                        string hostHeader; Uri hostUri;
                        if (!headers.TryGetValue("Host", out hostHeader) || !Uri.TryCreate("http://" + hostHeader, UriKind.Absolute, out hostUri) ||
                            (hostUri.Host != "localhost" && hostUri.Host != "127.0.0.1" && hostUri.Host != publicHost)) { respond(403, "{}"); return; }
                        stage = "HTTP method";
                        if (first[0] != "POST") { respond(405, "{}"); return; }
                        stage = "Transfer-Encoding unsupported";
                        if (headers.ContainsKey("Transfer-Encoding")) { respond(400, "{}"); return; }
                        stage = "Content-Type";
                        string contentType;
                        if (!headers.TryGetValue("Content-Type", out contentType) || !contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase)) { respond(415, "{}"); return; }
                        stage = "Content-Length";
                        string size; int length;
                        if (!headers.TryGetValue("Content-Length", out size) || !int.TryParse(size, out length) || length < 1 || length > 1048576) { respond(413, "{}"); return; }
                        stage = "read body";
                        var body = new byte[length]; int offset = 0;
                        while (offset < length) { if (DateTime.UtcNow > readDeadline) return; int read = stream.Read(body, offset, length - offset); if (read == 0) return; offset += read; }
                        string bodyText = new UTF8Encoding(false, true).GetString(body);
                        stage = "MCP-Protocol-Version";
                        string protocol; headers.TryGetValue("MCP-Protocol-Version", out protocol);
                        if (mcp && !localProbe)
                        {
                            string safeVersion = protocol == null ? "absent" : System.Text.RegularExpressions.Regex.IsMatch(protocol, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}\z") ? protocol : "unrecognized format";
                            RecordTraffic("MCP / protocol header " + safeVersion);
                        }
                        if (mcp && !BridgeMcp.AcceptsProtocolHeader(protocol, bodyText))
                        {
                            respond(400, BridgeMcp.Error(null, -32600, "Unsupported MCP protocol header. Supported: 2025-11-25, 2025-06-18, 2025-03-26. Initialize first to negotiate."));
                            return;
                        }
                        stage = "queue";
                        if (queue.Count > 32) { respond(503, "{}"); return; }
                        var pending = new Pending { session = acceptedSession, mcp = mcp, localProbe = localProbe, body = bodyText, deadline = DateTime.UtcNow.AddSeconds(30) };
                        stage = "dispatch";
                        queue.Enqueue(pending);
                        bool ready = pending.completed.WaitOne(32000);
                        string result;
                        lock (pending.gate)
                        {
                            result = ready ? pending.reply : "{\"ok\":false,\"code\":\"timeout\",\"message\":\"Unity is not responding. Check proposal status before retrying a write.\"}";
                            pending.cancelled = true; pending.completed.Dispose();
                        }
                        respond(ready ? (result == null ? 202 : 200) : 503, result);
                    }
                }
                catch (Exception error) { if (!localProbe) RecordTraffic(route + " / " + stage + " / " + error.GetType().Name); }
            }
        }
        private static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null) return false;
            int difference = a.Length ^ b.Length; int length = Math.Min(a.Length, b.Length);
            for (int i = 0; i < length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }
        private static void Reply(NetworkStream stream, int status, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json ?? "");
            byte[] headers = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + " Result\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
            stream.Write(headers, 0, headers.Length); stream.Write(body, 0, body.Length);
        }
        private static void Complete(Pending pending, string reply)
        {
            lock (pending.gate) { if (pending.cancelled) return; pending.reply = reply; pending.completed.Set(); }
        }
        private static void Pump()
        {
            if (!running) return;
            for (int i = 0; i < 4; i++)
            {
                Pending pending; if (!queue.TryDequeue(out pending)) break;
                lock (pending.gate) { if (pending.cancelled || DateTime.UtcNow > pending.deadline) continue; }
                if (pending.session != SessionId)
                {
                    Complete(pending, pending.mcp ? BridgeMcp.Error(null, -32000, "Editor session changed. Read proposal status before retrying.") : JsonUtility.ToJson(BridgeReply.Failure("editor_reloading", "Editor session changed.")));
                    continue;
                }
                if (pending.mcp)
                {
                    try
                    {
                        if (!pending.localProbe)
                        {
                            Dictionary<string, object> message = null;
                            try { message = BridgeJson.Parse(pending.body) as Dictionary<string, object>; } catch (FormatException) { }
                            string method = BridgeMcp.Get(message, "method") as string;
                            string safeMethod = method == "initialize" || method == "notifications/initialized" || method == "tools/list" || method == "tools/call" || method == "ping" ? method : "other";
                            RecordTraffic("MCP / dispatch " + safeMethod);
                        }
                        Complete(pending, BridgeMcp.Dispatch(pending.body, pending.localProbe));
                    }
                    catch (Exception) { Complete(pending, BridgeMcp.Error(null, -32603, "Internal Editor error.")); }
                    continue;
                }
                BridgeReply reply;
                try
                {
                    var request = JsonUtility.FromJson<BridgeRequest>(pending.body);
                    // FromJson supplies default(T) for absent fields, not field initializers.
                    if (request != null && request.limit == 0) request.limit = 100;
                    reply = request == null ? BridgeReply.Failure("invalid_request", "Empty request.") : BridgeActions.Run(request);
                }
                catch (Exception) { reply = BridgeReply.Failure("invalid_request", "Invalid request JSON."); }
                Complete(pending, JsonUtility.ToJson(reply));
            }
        }
    }
}
