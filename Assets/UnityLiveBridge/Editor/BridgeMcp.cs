using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    internal static class BridgeMcp
    {
        internal const string PreferredProtocolVersion = "2025-11-25";
        internal static bool SupportsProtocol(string version)
        {
            return version == PreferredProtocolVersion || version == "2025-06-18" || version == "2025-03-26";
        }
        internal static bool AcceptsProtocolHeader(string version, string body)
        {
            if (version == null || SupportsProtocol(version)) return true;
            // Initialization must be able to negotiate a supported version from the JSON-RPC body.
            try
            {
                var message = BridgeJson.Parse(body) as Dictionary<string, object>;
                var parameters = Get(message, "params") as Dictionary<string, object>;
                object id = Get(message, "id");
                return (Get(message, "jsonrpc") as string) == "2.0" &&
                    (Get(message, "method") as string) == "initialize" &&
                    (id is long || id is string) && Get(parameters, "protocolVersion") is string;
            }
            catch (FormatException) { return false; }
        }
        private static List<object> tools;
        private static readonly Dictionary<string, Dictionary<string, object>> byName = new Dictionary<string, Dictionary<string, object>>();
        public static string Secret { get; private set; }
        public static DateTime LastExternalCallUtc { get; private set; }
        public static void Initialize()
        {
            LastExternalCallUtc = default(DateTime);
            string path = Path.Combine(BridgePaths.StateRoot, "NativeMcp.json");
            try { Secret = Get(BridgeJson.Parse(File.ReadAllText(path)) as Dictionary<string, object>, "secret") as string; } catch { Secret = null; }
            if (string.IsNullOrEmpty(Secret) || !System.Text.RegularExpressions.Regex.IsMatch(Secret, "^[a-f0-9]{64}$"))
            {
                byte[] bytes = new byte[32]; using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                Secret = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
                BridgePaths.WriteState(path, BridgeJson.Stringify(BridgeJson.Map("secret", Secret)));
            }
            tools = BridgeJson.Parse(File.ReadAllText(Path.Combine(BridgePaths.ProjectRoot, BridgePaths.ToolRoot, "Tools", "mcp_tools.json"))) as List<object>;
            if (tools == null) throw new Exception("Missing MCP tool catalog; reinstall the complete bridge folder.");
            byName.Clear(); foreach (var item in tools) { var tool = (Dictionary<string, object>)item; byName.Add((string)tool["name"], tool); }
        }
        internal static object Get(Dictionary<string, object> map, string key) { object value; return map != null && map.TryGetValue(key, out value) ? value : null; }
        internal static string Error(object id, int code, string message) { return BridgeJson.Stringify(BridgeJson.Map("jsonrpc", "2.0", "id", id, "error", BridgeJson.Map("code", code, "message", message))); }
        public static string Dispatch(string body, bool localProbe)
        {
            object parsed; try { parsed = BridgeJson.Parse(body); } catch { return Error(null, -32700, "Invalid JSON."); }
            var message = parsed as Dictionary<string, object>;
            if (message == null) return Error(null, -32600, "JSON-RPC object required.");
            object id = Get(message, "id"); string method = Get(message, "method") as string;
            if (id != null && !(id is long) && !(id is string)) return Error(null, -32600, "Invalid request ID.");
            if ((Get(message, "jsonrpc") as string) != "2.0" || method == null) return Error(id, -32600, "Invalid JSON-RPC request.");
            if (!message.ContainsKey("id")) return null;
            object paramsValue = Get(message, "params");
            var parameters = paramsValue == null ? new Dictionary<string, object>() : paramsValue as Dictionary<string, object>;
            if (parameters == null) return Error(id, -32602, "params must be an object.");
            object result;
            if (method == "initialize")
            {
                string version = Get(parameters, "protocolVersion") as string;
                if (!SupportsProtocol(version)) version = PreferredProtocolVersion;
                result = BridgeJson.Map("protocolVersion", version, "capabilities", BridgeJson.Map("tools", BridgeJson.Map()),
                    "serverInfo", BridgeJson.Map("name", "unity-live-bridge", "version", BridgeMetadata.Version),
                    "instructions", "Call unity_project_info first. Read current files/properties before staging. Apply authorized edits in scope, then verify compile state and Console. Scene edits remain dirty until saved in Unity. Never request private connection URLs or tokens.");
            }
            else if (method == "ping") result = BridgeJson.Map();
            else if (method == "tools/list") result = BridgeJson.Map("tools", tools);
            else if (method == "tools/call")
            {
                string name = Get(parameters, "name") as string; Dictionary<string, object> tool;
                if (name == null || !byName.TryGetValue(name, out tool)) return Error(id, -32602, "Unknown tool.");
                try
                {
                    object arguments = parameters.ContainsKey("arguments") ? parameters["arguments"] : BridgeJson.Map();
                    Validate(arguments, (Dictionary<string, object>)tool["inputSchema"], "arguments");
                    var args = (Dictionary<string, object>)arguments;
                    if (name == "unity_stage_changes")
                        foreach (Dictionary<string, object> change in (List<object>)args["changes"])
                            foreach (string key in (string)change["kind"] == "write_file" ? new[] { "path", "expectedHash", "content" } : new[] { "objectId", "propertyPath", "expectedValue", "value" })
                                if (!change.ContainsKey(key)) throw new BridgeFault("invalid_arguments", "Change is missing " + key);
                    var request = JsonUtility.FromJson<BridgeRequest>(BridgeJson.Stringify(args)); request.action = name.Substring(6);
                    if (request.limit == 0) request.limit = 100;
                    var reply = BridgeActions.Run(request);
                    object data = reply.ok ? BridgeJson.Parse(reply.resultJson) : BridgeJson.Map("code", reply.code, "message", reply.message);
                    result = ToolResult(data, !reply.ok);
                    if (!localProbe) LastExternalCallUtc = DateTime.UtcNow;
                }
                catch (BridgeFault error) { result = ToolResult(BridgeJson.Map("code", error.Code, "message", error.Message), true); }
                catch (Exception) { result = ToolResult(BridgeJson.Map("code", "editor_error", "message", "Editor request failed. Check Console and proposal status before retrying."), true); }
            }
            else if (method == "resources/list") result = BridgeJson.Map("resources", new object[0]);
            else if (method == "resources/templates/list") result = BridgeJson.Map("resourceTemplates", new object[0]);
            else if (method == "prompts/list") result = BridgeJson.Map("prompts", new object[0]);
            else return Error(id, -32601, "Method not found.");
            return BridgeJson.Stringify(BridgeJson.Map("jsonrpc", "2.0", "id", id, "result", result));
        }
        private static object ToolResult(object data, bool error)
        {
            return BridgeJson.Map("content", new[] { BridgeJson.Map("type", "text", "text", BridgeJson.Stringify(data)) }, "structuredContent", data, "isError", error);
        }
        internal static void Validate(object value, Dictionary<string, object> spec, string label)
        {
            string type = (string)spec["type"];
            if (type == "object")
            {
                var map = value as Dictionary<string, object>; if (map == null) Invalid(label);
                var fields = (Dictionary<string, object>)spec["properties"];
                foreach (string key in (List<object>)spec["required"]) if (!map.ContainsKey(key)) Invalid(label + "." + key);
                foreach (var pair in map) { if (!fields.ContainsKey(pair.Key)) Invalid(label + "." + pair.Key); Validate(pair.Value, (Dictionary<string, object>)fields[pair.Key], label + "." + pair.Key); }
            }
            else if (type == "string") { if (!(value is string) || ((string)value).Length > Convert.ToInt32(spec.ContainsKey("maxLength") ? spec["maxLength"] : 1048576)) Invalid(label); }
            else if (type == "integer") { if (!(value is long) || (long)value < (long)spec["minimum"] || (long)value > (long)spec["maximum"]) Invalid(label); }
            else if (type == "array")
            {
                var list = value as List<object>; if (list == null) Invalid(label);
                if (list.Count < (long)spec["minItems"] || list.Count > (long)spec["maxItems"]) Invalid(label);
                foreach (var item in list) Validate(item, (Dictionary<string, object>)spec["items"], label + "[]");
            }
            if (spec.ContainsKey("enum") && !((List<object>)spec["enum"]).Contains(value)) Invalid(label);
        }
        private static void Invalid(string label) { throw new BridgeFault("invalid_arguments", "Invalid or missing " + label); }
    }
}
