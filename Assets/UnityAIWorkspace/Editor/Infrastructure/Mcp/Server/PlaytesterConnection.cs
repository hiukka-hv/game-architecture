using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [InitializeOnLoad]
    internal static class PlaytesterConnection
    {
        private const string Version = WorkspaceMcpProtocol2026.Version;
        private static readonly ConcurrentQueue<Work> Queue = new ConcurrentQueue<Work>();
        private static HttpListener listener;
        private static int clients, queued;
        private static string preferenceKey;
        private static string sessionId = Guid.NewGuid().ToString("N");
        public static string LastError { get; private set; }
        public static bool Running => listener != null && listener.IsListening;
        public static int Port { get => EditorPrefs.GetInt(Key + "Port", 8767); set => EditorPrefs.SetInt(Key + "Port", value); }
        private static string Key => preferenceKey ?? (preferenceKey = "UnityAIWorkspace.MCP.v2." + WorkspaceProjectIdentity.ProjectId + ".");
        public static string Endpoint => "http://127.0.0.1:" + Port + "/mcp";
        private sealed class Work
        {
            public string body;
            public string clientId;
            public DateTime deadline;
            public int state;
            public TaskCompletionSource<string> result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        static PlaytesterConnection()
        {
            EditorApplication.update += Pump;
            AssemblyReloadEvents.beforeAssemblyReload += () => Stop(false);
            EditorApplication.quitting += () => Stop(true);
            EditorApplication.delayCall += () => { if (SessionState.GetBool(Key + "Wanted", false)) Start(); };
        }
        public static void Start()
        {
            if (Running) return;
            if (Port < 1024 || Port > 65535) throw new InvalidOperationException("Port must be 1024–65535.");
            WorkspaceMcpClientRegistry.Initialize();
            var current = new HttpListener();
            try
            {
                current.Prefixes.Add("http://127.0.0.1:" + Port + "/");
                current.Start();
                listener = current; LastError = null;
                SessionState.SetBool(Key + "Wanted", true);
                _ = Listen(current);
            }
            catch (Exception ex)
            {
                current.Close();
                LastError = "Cannot start loopback listener on port " + Port + " (" + ex.GetType().Name + ").";
                throw new InvalidOperationException(LastError);
            }
        }
        public static void Stop(bool clearWanted = true)
        {
            if (clearWanted) SessionState.SetBool(Key + "Wanted", false);
            var current = listener; listener = null;
            if (current != null) { try { current.Close(); } catch (Exception) { } }
            WorkspaceExternalAgentTurnBroker.Disconnect(
                clearWanted ? "mcp_server_stopped" : "unity_domain_reload");
            while (Queue.TryDequeue(out var work))
            {
                Interlocked.Decrement(ref queued);
                Interlocked.Exchange(ref work.state, 2);
                work.result.TrySetResult(null);
            }
            WorkspaceExternalAgentClientPresence.Reset();
        }
        private static async Task Listen(HttpListener current)
        {
            while (current.IsListening)
            {
                HttpListenerContext context;
                try { context = await current.GetContextAsync().ConfigureAwait(false); }
                catch (Exception) { break; }
                if (Interlocked.Increment(ref clients) > 8)
                {
                    Interlocked.Decrement(ref clients); context.Response.StatusCode = 503; context.Response.Close(); continue;
                }
                _ = Serve(context);
            }
        }
        private static async Task Serve(HttpListenerContext context)
        {
            var phase = "request";
            try
            {
                var request = context.Request;
                if (request.Url.AbsolutePath != "/mcp") { Reply(context, 404, null); return; }
                phase = "origin";
                var origin = request.Headers["Origin"];
                if (origin != null && !ValidOrigin(origin)) { Reply(context, 403, null); return; }
                phase = "authentication";
                var authenticatedClientId = WorkspaceMcpClientRegistry.Authenticate(
                    request.Headers["Authorization"]);
                if (authenticatedClientId == null)
                { context.Response.Headers["WWW-Authenticate"] = "Bearer"; Reply(context, 401, null); return; }
                if (request.HttpMethod != "POST") { context.Response.Headers["Allow"] = "POST"; Reply(context, 405, null); return; }
                if (request.ContentType == null || !request.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                { Reply(context, 415, null); return; }
                var protocol = request.Headers["MCP-Protocol-Version"];
                if (!string.Equals(protocol, Version, StringComparison.Ordinal))
                {
                    Reply(context, 400, Error(null, -32022,
                        "MCP 2026-07-28 is required. Old initialize clients are not supported."));
                    return;
                }
                phase = "read-body";
                var read = ReadBody(request.InputStream);
                if (await Task.WhenAny(read, Task.Delay(5000)).ConfigureAwait(false) != read) { Reply(context, 408, null); return; }
                var body = await read.ConfigureAwait(false);
                if (!WorkspaceMcpProtocol2026.TryValidate(body, protocol,
                        request.Headers["Mcp-Method"], request.Headers["Mcp-Name"],
                        out var validationError))
                {
                    Reply(context, 400, Error(null, -32020, validationError));
                    return;
                }
                if (Interlocked.Increment(ref queued) > 32)
                { Interlocked.Decrement(ref queued); Reply(context, 503, null); return; }
                var work = new Work
                {
                    body = body, clientId = authenticatedClientId,
                    deadline = DateTime.UtcNow.AddSeconds(10)
                };
                phase = "dispatch-queue";
                Queue.Enqueue(work);
                var winner = await Task.WhenAny(work.result.Task, Task.Delay(10000)).ConfigureAwait(false);
                if (winner != work.result.Task)
                {
                    var prior = Interlocked.CompareExchange(ref work.state, 2, 0);
                    Reply(context, 503, Error(null, -32000, prior == 0 ? "Request expired before execution." : "Outcome unknown; inspect command ID and evidence before retrying.")); return;
                }
                var result = await work.result.Task.ConfigureAwait(false);
                phase = "write-response";
                Reply(context, result == null ? 202 : 200, result);
            }
            catch (InvalidDataException) { Reply(context, 413, null); }
            catch (Exception ex)
            {
                // Safe server diagnostics: no request bodies, URLs or bearer data.
                UnityEngine.Debug.LogWarning("[Unity AI Workspace MCP] HTTP 500 " +
                    "phase=" + phase + " category=" + ex.GetType().Name);
                try { Reply(context, 500, Error(null, -32603, "Connection request failed.")); }
                catch (Exception) { }
            }
            finally { Interlocked.Decrement(ref clients); }
        }
        private static bool ValidOrigin(string value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return false;
            return uri.IsLoopback &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
        private static async Task<string> ReadBody(Stream input)
        {
            using (var memory = new MemoryStream())
            {
                var buffer = new byte[8192]; int count;
                while ((count = await input.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    if (memory.Length + count > 262144) throw new InvalidDataException();
                    memory.Write(buffer, 0, count);
                }
                return new UTF8Encoding(false, true).GetString(memory.ToArray());
            }
        }
        private static void Reply(HttpListenerContext context, int status, string body)
        {
            var response = context.Response;
            response.StatusCode = status; response.Headers["Cache-Control"] = "no-store";
            if (body != null)
            {
                var bytes = Encoding.UTF8.GetBytes(body); response.ContentType = "application/json";
                response.ContentLength64 = bytes.Length; response.OutputStream.Write(bytes, 0, bytes.Length);
            }
            response.Close();
        }
        private static void Pump()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var deadline = EditorApplication.timeSinceStartup + 0.004;
            while (EditorApplication.timeSinceStartup < deadline && Queue.TryDequeue(out var work))
            {
                Interlocked.Decrement(ref queued);
                if (DateTime.UtcNow > work.deadline || Interlocked.CompareExchange(ref work.state, 1, 0) != 0)
                { work.result.TrySetResult(Error(null, -32000, "Request expired before execution.")); continue; }
                try { work.result.TrySetResult(Dispatch(work.body, work.clientId)); }
                catch (Exception) { work.result.TrySetResult(Error(null, -32603, "MCP dispatch failed; inspect request state before retrying.")); }
            }
        }
        private static object Get(Dictionary<string, object> map, string key) => map != null && map.TryGetValue(key, out var value) ? value : null;
        private static string Error(object id, int code, string message) => PlaytesterJson.Stringify(PlaytesterJson.Map("jsonrpc", "2.0", "id", id, "error", PlaytesterJson.Map("code", code, "message", message)));
        private static object Schema(params object[] fields) => PlaytesterJson.Map("type", "object", "properties", PlaytesterJson.Map(fields), "required", new object[0], "additionalProperties", false);
        private static object Tool(string name, string description, object schema, bool readOnly) => PlaytesterJson.Map("name", name, "description", description, "inputSchema", schema,
            "annotations", PlaytesterJson.Map("readOnlyHint", readOnly, "destructiveHint", false, "openWorldHint", false));
        private static object RequiredSchema(string[] required, params object[] fields) => PlaytesterJson.Map("type", "object", "properties", PlaytesterJson.Map(fields), "required", required, "additionalProperties", false);
        private static object TextSchema(int limit) => PlaytesterJson.Map("type", "string", "maxLength", limit);
        private static object[] Tools() => new[]
        {
            Tool("workspace_info", "Read Unity Workspace identity, connection mode and Unity editor status (read-only).", Schema(), true),
            Tool("workspace_modules", "List enabled Workspace Modules and their verified task executor availability. No action permissions granted.", Schema(), true),
            Tool("workspace_knowledge_status", "Read project knowledge indexing and freshness status only. No source or secret content.", Schema(), true),
            Tool("workspace_agent_client_register", "Declare a real external MCP client able to poll Agent turns. Does not verify AI identity or grant permissions.", RequiredSchema(new[] { "clientName", "supportsTurnPolling" }, "clientName", TextSchema(80), "supportsTurnPolling", PlaytesterJson.Map("type", "boolean")), false),
            Tool("workspace_agent_turn_list", "List pending turns from the selected External MCP Agent provider. Tasks use the SAME Workspace Task journal.", Schema(), true),
            Tool("workspace_agent_turn_claim", "Claim one Agent turn once. Returns task-bound context and a one-time claim token; no added Unity permissions.", RequiredSchema(new[] { "turnId", "taskId", "moduleId" }, "turnId", TextSchema(64), "taskId", TextSchema(80), "moduleId", TextSchema(100)), false),
            Tool("workspace_agent_turn_status", "Read pending/claimed turn status without replaying, submitting or exposing claim secrets.", RequiredSchema(new[] { "turnId", "taskId", "moduleId" }, "turnId", TextSchema(64), "taskId", TextSchema(80), "moduleId", TextSchema(100)), true),
            Tool("workspace_agent_turn_complete", "Return one turn result to the shared Task Engine; never mark a Task complete without host verification.", RequiredSchema(new[] { "turnId", "taskId", "moduleId", "claimId", "status", "content" }, "turnId", TextSchema(64), "taskId", TextSchema(80), "moduleId", TextSchema(100), "claimId", TextSchema(64), "status", PlaytesterJson.Map("type", "string", "enum", new[] { "completed", "failed" }), "content", TextSchema(20000)), false)

        };
        private static string Dispatch(string body, string clientId)
        {
            Dictionary<string, object> message;
            try { message = PlaytesterJson.Parse(body) as Dictionary<string, object>; }
            catch (FormatException) { return Error(null, -32700, "Invalid JSON."); }
            if (message == null) return Error(null, -32600, "JSON-RPC object required.");
            var id = Get(message, "id");
            var method = Get(message, "method") as string;
            if ((Get(message, "jsonrpc") as string) != "2.0" || method == null || (id != null && !(id is long) && !(id is string))) return Error(null, -32600, "Invalid JSON-RPC request.");
            if (!message.ContainsKey("id")) return null;
            var parameters = Get(message, "params") as Dictionary<string, object>;
            if (Get(message, "params") != null && parameters == null) return Error(id, -32602, "Parameters must be an object.");
            object result;
            switch (method)
            {
                case "server/discover":
                    result = WorkspaceMcpProtocol2026.Discover();
                    break;
                case "ping": result = PlaytesterJson.Map(); break;
                case "tools/list":
                    result = PlaytesterJson.Map("tools", Tools().Where(t =>
                        WorkspaceMcpClientRegistry.CanCall(clientId,
                            (string)((Dictionary<string, object>)t)["name"])).ToArray());
                    var list = (Dictionary<string, object>)result;
                    list["ttlMs"] = 0;
                    list["cacheScope"] = "private";
                    break;
                case "resources/list": result = PlaytesterJson.Map("resources", new object[0]); break;
                case "resources/templates/list": result = PlaytesterJson.Map("resourceTemplates", new object[0]); break;
                case "prompts/list": result = PlaytesterJson.Map("prompts", new object[0]); break;
                case "tools/call":
                    try
                    {
                        var name = Get(parameters, "name") as string;
                        var args = Get(parameters, "arguments") as Dictionary<string, object> ?? new Dictionary<string, object>();
                        var data = Call(name, args, clientId);
                        var error = data is Dictionary<string, object> map && (Get(map, "status") as string) == "error";
                        result = PlaytesterJson.Map("content", new[] { PlaytesterJson.Map("type", "text", "text", PlaytesterJson.Stringify(data)) }, "structuredContent", data, "isError", error);
                    }
                    catch (Exception ex)
                    {
                        result = PlaytesterJson.Map("content", new[] { PlaytesterJson.Map("type", "text", "text", "MCP request rejected: " + ex.GetType().Name) }, "isError", true);
                    }
                    break;
                default: return Error(id, -32601, "Unknown method.");
            }
            return PlaytesterJson.Stringify(PlaytesterJson.Map("jsonrpc", "2.0",
                "id", id, "result",
                WorkspaceMcpProtocol2026.WrapResult(result)));
        }
        private static object Call(string name, Dictionary<string, object> args,
            string clientId)
        {
            if (!WorkspaceMcpClientRegistry.CanCall(clientId, name))
                throw new InvalidOperationException("Client is not permitted to call this tool.");
            if (name == "workspace_info")
            {
                CheckKeys(args);
                return PlaytesterJson.Map(
                    "projectId", WorkspaceProjectIdentity.ProjectId,
                    "projectName", Path.GetFileName(Path.GetDirectoryName(Application.dataPath)),
                    "unityVersion", Application.unityVersion, "sessionId", sessionId,
                    "mcpRunning", Running, "playing", EditorApplication.isPlaying,
                    "compiling", EditorApplication.isCompiling,
                    "agentRequiredForMcp", false,
                    "workspaceTasksThroughMcp", true,
                    "unifiedMcpAgentProvider", true,
                    "externalClientPollingRequired", true,
                    "externalClientRecentlyPolling", WorkspaceExternalAgentClientPresence.RecentlyPolling,
                    "externalClientStatus", WorkspaceExternalAgentClientPresence.DisplayStatus,
                    "taskHandoffRequiresExplicitCreation", false,
                    "taskResultRequiresIndependentVerification", true,
                    "scope", "Provider-independent local MCP tools and authorized external Agent-turn transport");
            }
            if (name == "workspace_modules")
            {
                CheckKeys(args);
                return PlaytesterJson.Map("modules",
                    WorkspaceModuleTemplateStore.All().Where(x => x.enabled)
                        .Select(x => (object)PlaytesterJson.Map(
                            "id", x.id, "name", x.name, "description", x.description,
                            "methodReady", true,
                            "taskToolsAvailable", WorkspaceAgentProviderHost.Active is IWorkspaceAgentToolSession))
                        .ToArray());
            }
            if (name == "workspace_knowledge_status")
            {
                CheckKeys(args);
                var inventory = WorkspaceKnowledgeInventoryService.Latest;
                return PlaytesterJson.Map("revision", inventory?.revision ?? "",
                    "indexed", inventory != null,
                    "structuralCurrent", WorkspaceKnowledgeReadinessService.StructuralCurrent,
                    "automaticSync", WorkspaceKnowledgeInventoryService.AutoSync,
                    "contentsIncluded", false);
            }
            if (name == "workspace_agent_client_register")
            {
                CheckKeys(args, "clientName", "supportsTurnPolling");
                return WorkspaceExternalAgentClientPresence.Register(
                    clientId, Get(args, "clientName") as string,
                    Get(args, "supportsTurnPolling") is bool allowed && allowed);
            }
            if (name == "workspace_agent_turn_list")
            {
                CheckKeys(args);
                WorkspaceExternalAgentClientPresence.RecordPoll(clientId);
                return PlaytesterJson.Map(
                    "pending", WorkspaceExternalAgentTurnBroker.List(clientId),
                    "automaticDispatch", false,
                    "instructions", "External clients must poll and explicitly claim turns. MCP itself is not an Agent.");
            }
            if (name == "workspace_agent_turn_claim")
            {
                CheckKeys(args, "turnId", "taskId", "moduleId");
                return WorkspaceExternalAgentTurnBroker.Claim(
                    Get(args, "turnId") as string,
                    Get(args, "taskId") as string,
                    Get(args, "moduleId") as string, clientId);
            }
            if (name == "workspace_agent_turn_status")
            {
                CheckKeys(args, "turnId", "taskId", "moduleId");
                return WorkspaceExternalAgentTurnBroker.Status(
                    Get(args, "turnId") as string,
                    Get(args, "taskId") as string,
                    Get(args, "moduleId") as string, clientId);
            }
            if (name == "workspace_agent_turn_complete")
            {
                CheckKeys(args, "turnId", "taskId", "moduleId",
                    "claimId", "status", "content");
                return WorkspaceExternalAgentTurnBroker.Complete(
                    Get(args, "turnId") as string,
                    Get(args, "taskId") as string,
                    Get(args, "moduleId") as string,
                    Get(args, "claimId") as string,
                    Get(args, "status") as string,
                    Get(args, "content") as string, clientId);
            }
            throw new InvalidOperationException("Unknown tool.");
        }
        private static void CheckKeys(Dictionary<string, object> args, params string[] keys)
        {
            if (args.Count != keys.Length) throw new InvalidOperationException("Unexpected arguments.");
            foreach (var key in keys) if (!args.ContainsKey(key)) throw new InvalidOperationException("Missing argument.");
        }
    }
}
