using System;
using System.Collections.Generic;
using System.Text;

namespace UnityAIWorkspace.Editor
{
    // Stateless MCP 2026-07-28 request validation. No handshake fallback.
    internal static class WorkspaceMcpProtocol2026
    {
        internal const string Version = "2026-07-28";
        internal const string VersionKey = "io.modelcontextprotocol/protocolVersion";
        internal const string CapabilitiesKey = "io.modelcontextprotocol/clientCapabilities";
        internal const string ClientInfoKey = "io.modelcontextprotocol/clientInfo";
        internal const string ServerKey = "io.modelcontextprotocol/serverInfo";
        internal static readonly string[] SupportedVersions = { Version };

        internal static bool TryValidate(string body, string protocolHeader,
            string methodHeader, string nameHeader, out string error)
        {
            error = "";
            Dictionary<string, object> message;
            try { message = PlaytesterJson.Parse(body) as Dictionary<string, object>; }
            catch (Exception) { error = "Invalid JSON request body."; return false; }
            if (message == null || !message.TryGetValue("method", out var methodObject) ||
                !(methodObject is string method) || method.Length == 0)
            { error = "MCP request method is missing."; return false; }
            if (!string.Equals(protocolHeader, Version, StringComparison.Ordinal) ||
                !string.Equals(methodHeader, method, StringComparison.Ordinal))
            { error = "MCP version/method headers do not match the request."; return false; }
            if (!message.TryGetValue("params", out var paramsObject) ||
                !(paramsObject is Dictionary<string, object> parameters) ||
                !parameters.TryGetValue("_meta", out var metadataObject) ||
                !(metadataObject is Dictionary<string, object> metadata) ||
                !metadata.TryGetValue(ClientInfoKey, out var clientObject) ||
                !(clientObject is Dictionary<string, object> info) ||
                !(info.TryGetValue("name", out var clientName) &&
                  clientName is string && !string.IsNullOrWhiteSpace((string)clientName)) ||
                !(info.TryGetValue("version", out var clientVersion) &&
                  clientVersion is string && !string.IsNullOrWhiteSpace((string)clientVersion)))
            { error = "MCP clientInfo metadata is missing."; return false; }
            // The protocol revision travels in MCP-Protocol-Version. Modern
            // clients may also include it in _meta, but it is not required.
            if (metadata.TryGetValue(VersionKey, out var metadataVersion) &&
                !string.Equals(metadataVersion as string, Version, StringComparison.Ordinal))
            { error = "MCP metadata version disagrees with the protocol header."; return false; }

            var named = method == "tools/call" ||
                method == "resources/read" || method == "prompts/get";
            if (named)
            {
                var property = method == "resources/read" ? "uri" : "name";
                if (!parameters.TryGetValue(property, out var objectName) ||
                    !(objectName is string expectedName) ||
                    !TryDecodeHeader(nameHeader, out var providedName) ||
                    !string.Equals(expectedName, providedName, StringComparison.Ordinal))
                { error = "Mcp-Name does not match request parameters."; return false; }
            }
            else if (!string.IsNullOrEmpty(nameHeader))
            { error = "Unexpected Mcp-Name header."; return false; }
            return true;
        }

        private static bool TryDecodeHeader(string source, out string value)
        {
            value = null;
            if (string.IsNullOrEmpty(source)) return false;
            const string prefix = "=?base64?";
            const string suffix = "?=";
            if (source.StartsWith(prefix, StringComparison.Ordinal) &&
                source.EndsWith(suffix, StringComparison.Ordinal))
            {
                try
                {
                    var encoded = source.Substring(prefix.Length,
                        source.Length - prefix.Length - suffix.Length);
                    value = new UTF8Encoding(false, true).GetString(
                        Convert.FromBase64String(encoded));
                    return value.Length > 0;
                }
                catch (Exception) { return false; }
            }
            if (source[0] == ' ' || source[source.Length - 1] == ' ')
                return false;
            foreach (var character in source)
                if (character < 0x21 || character > 0x7e) return false;
            value = source;
            return true;
        }

        internal static object WrapResult(object result)
        {
            var map = result as Dictionary<string, object>;
            if (map == null) return result;
            map["resultType"] = "complete";
            map["_meta"] = PlaytesterJson.Map(ServerKey,
                PlaytesterJson.Map("name", "unity-ai-workspace", "version", "0.4.0"));
            return map;
        }

        internal static object Discover() => PlaytesterJson.Map(
            "resultType", "complete",
            "supportedVersions", new[] { Version },
            "capabilities", PlaytesterJson.Map("tools", PlaytesterJson.Map()),
            "instructions", "Call workspace_info and workspace_modules first. " +
                "Tool clients are separate from Agent Executors. " +
                "Agent turns must be registered, selected, polled, claimed and completed. " +
                "Never replay a turn with an uncertain result.",
            "ttlMs", 0,
            "cacheScope", "private",
            "_meta", PlaytesterJson.Map(ServerKey,
                PlaytesterJson.Map("name", "unity-ai-workspace", "version", "0.4.0")));
    }
}
