using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    internal static class BridgeNativeChecks
    {
        [MenuItem("Tools/Unity Live Bridge/Run Native MCP Checks")]
        public static void Run()
        {
            var settings = BridgeSettings.instance;
            string savedOrigin = settings.fixedBaseUrl; int savedPort = settings.fixedLocalPort;
            try
            {
                settings.fixedBaseUrl = "https://unity.example.com"; settings.fixedLocalPort = 8766;
                BridgeSetup.ValidateFixedEndpoint();
                foreach (string invalidOrigin in new[] { "http://unity.example.com", "https://example.trycloudflare.com", "https://unity.example.com/mcp", "https://user@unity.example.com", "https://unity.example.com?secret=x" })
                {
                    settings.fixedBaseUrl = invalidOrigin; bool rejected = false;
                    try { BridgeSetup.ValidateFixedEndpoint(); } catch (Exception) { rejected = true; }
                    Require(rejected, "Reject invalid fixed origin");
                }
                settings.fixedBaseUrl = "https://unity.example.com"; settings.fixedLocalPort = 0;
                bool badPort = false; try { BridgeSetup.ValidateFixedEndpoint(); } catch (Exception) { badPort = true; }
                Require(badPort, "Reject dynamic port in fixed mode");
            }
            finally { settings.fixedBaseUrl = savedOrigin; settings.fixedLocalPort = savedPort; }
            Require(BridgeNgrok.ExtractErrorCode("secret-token ERR_NGROK_4018 https://private/path") == "ERR_NGROK_4018", "ngrok diagnostics retain error code only");
            Require(BridgeNgrok.ExtractErrorCode("secret-token without error code") == "", "ngrok diagnostics omit raw output");
            BridgeMcp.Initialize();
            var original = BridgeJson.Map("text", "Unicode 🍜\n\\\"", "values", new object[] { 1L, true, null, -1.25 });
            string json = BridgeJson.Stringify(original);
            Require(BridgeJson.Stringify(BridgeJson.Parse(json)) == json, "Unicode JSON roundtrip");
            foreach (string invalid in new[] { "{", "[1,]", "{\"x\":1,\"x\":2}", "01", "NaN", "true false", "\"bad\nstring\"" })
            { bool rejected = false; try { BridgeJson.Parse(invalid); } catch (FormatException) { rejected = true; } Require(rejected, "Strict JSON rejection"); }
            Require(BridgeMcp.Dispatch("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", true) == null, "No notification reply");
            var init = Call("initialize", BridgeJson.Map("protocolVersion", "2025-06-18"));
            Require((string)init["protocolVersion"] == "2025-06-18", "Version negotiation");
            foreach (string requested in new[] { "2025-03-26", "2025-06-18", "2025-11-25", "2099-01-01" })
            {
                string initialize = BridgeJson.Stringify(BridgeJson.Map("jsonrpc", "2.0", "id", 1, "method", "initialize", "params", BridgeJson.Map("protocolVersion", requested)));
                Require(BridgeMcp.AcceptsProtocolHeader(requested, initialize), "Initialize reaches negotiation with " + requested);
                var negotiated = Call("initialize", BridgeJson.Map("protocolVersion", requested));
                string expected = BridgeMcp.SupportsProtocol(requested) ? requested : BridgeMcp.PreferredProtocolVersion;
                Require((string)negotiated["protocolVersion"] == expected, "Correct negotiated version");
                Require(BridgeMcp.AcceptsProtocolHeader(expected, "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}"), "Post-initialize supported header");
            }
            Require(!BridgeMcp.AcceptsProtocolHeader("2099-01-01", "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}"), "Unknown operation version rejected");
            Require(!BridgeMcp.AcceptsProtocolHeader("2099-01-01", "{"), "Malformed initialization cannot bypass version check");
            var list = Call("tools/list", BridgeJson.Map()); Require(((List<object>)list["tools"]).Count == 13, "13 native tools");
            var invalidCall = Call("tools/call", BridgeJson.Map("name", "unity_get_console", "arguments", BridgeJson.Map("limit", true)));
            Require((bool)invalidCall["isError"], "Schema rejects bool as integer");
            var info = Call("tools/call", BridgeJson.Map("name", "unity_project_info", "arguments", BridgeJson.Map()));
            Require(!(bool)info["isError"], "Real project_info dispatch");
            Require(BridgeMcp.LastExternalCallUtc == default(DateTime), "Local checks do not claim ChatGPT connection");
            Require(BridgeSetup.Quote("a b\\") == "\"a b\\\\\"", "Process arguments preserve trailing slash");
            string redacted = BridgeDiagnostics.Redact("https://example.test/" + BridgeMcp.Secret + "/mcp " + BridgeMcp.Secret);
            Require(!redacted.Contains(BridgeMcp.Secret) && !redacted.Contains("example.test"), "Diagnostics redact endpoint and secret");
            Require(BridgeDiagnostics.Redact(null) == "", "Diagnostics handle missing error text");
            Debug.Log("Unity Live Bridge native checks passed: strict JSON, MCP initialize/tools, schema rejection, real project dispatch, local-probe status and argument quoting. Run Start to test actual HTTP/tunnel.");
        }
        private static Dictionary<string, object> Call(string method, Dictionary<string, object> parameters)
        {
            var response = (Dictionary<string, object>)BridgeJson.Parse(BridgeMcp.Dispatch(BridgeJson.Stringify(BridgeJson.Map("jsonrpc", "2.0", "id", 1, "method", method, "params", parameters)), true));
            Require(!response.ContainsKey("error"), "RPC response"); return (Dictionary<string, object>)response["result"];
        }
        private static void Require(bool condition, string label) { if (!condition) throw new Exception("Native MCP check failed: " + label); }
    }
}
