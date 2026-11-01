using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace UnityAIWorkspace.Editor
{
    // Shared external HTTPS bearer authorization probe for every Remote MCP adapter.
    internal static class WorkspaceMcpRemoteProbe
    {
        internal sealed class Result
        {
            internal bool Verified;
            internal string Url;
            internal string Reason;
        }

        internal static async Task<Result> VerifyAsync(
            string endpoint, string token, string expectedProject)
        {
            var result = new Result { Url = endpoint,
                Reason = "Remote endpoint did not return matching Workspace identity." };
            using (var handler = new HttpClientHandler {
                AllowAutoRedirect = false, UseProxy = false })
            using (var client = new HttpClient(handler) {
                Timeout = TimeSpan.FromSeconds(12) })
            {
                for (var attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        // Public requests without a bearer token must be rejected.
                        // Never mark a tunnel verified solely because it has HTTPS.
                        using (var anonymous = new HttpRequestMessage(
                            HttpMethod.Post, endpoint))
                        {
                            anonymous.Headers.TryAddWithoutValidation(
                                "MCP-Protocol-Version",
                                WorkspaceMcpProtocol2026.Version);
                            anonymous.Headers.TryAddWithoutValidation(
                                "Mcp-Method", "server/discover");
                            anonymous.Headers.TryAddWithoutValidation(
                                "ngrok-skip-browser-warning", "true");
                            anonymous.Content = new StringContent("{}",
                                Encoding.UTF8, "application/json");
                            using (var anonymousResponse = await client.SendAsync(
                                anonymous).ConfigureAwait(false))
                            {
                                if (anonymousResponse.StatusCode !=
                                    HttpStatusCode.Unauthorized)
                                    return new Result {
                                        Reason = "Unauthenticated remote request was not rejected with HTTP 401." };
                            }
                        }
                        // No secret is put in the URL, process arguments or logs.
                        var requestId = Guid.NewGuid().ToString("N");
                        var payload = PlaytesterJson.Stringify(PlaytesterJson.Map(
                            "jsonrpc", "2.0", "id", requestId,
                            "method", "tools/call", "params", PlaytesterJson.Map(
                                "name", "workspace_info",
                                "arguments", PlaytesterJson.Map(),
                                "_meta", PlaytesterJson.Map(
                                    WorkspaceMcpProtocol2026.ClientInfoKey,
                                    PlaytesterJson.Map("name", "unity-remote-check",
                                        "version", "1")))));
                        using (var request = new HttpRequestMessage(
                            HttpMethod.Post, endpoint))
                        {
                            request.Headers.TryAddWithoutValidation(
                                "Authorization", "Bearer " + token);
                            request.Headers.TryAddWithoutValidation(
                                "MCP-Protocol-Version", WorkspaceMcpProtocol2026.Version);
                            request.Headers.TryAddWithoutValidation(
                                "Mcp-Method", "tools/call");
                            request.Headers.TryAddWithoutValidation(
                                "Mcp-Name", "workspace_info");
                            request.Headers.TryAddWithoutValidation(
                                "ngrok-skip-browser-warning", "true");
                            request.Content = new StringContent(
                                payload, Encoding.UTF8, "application/json");
                            using (var response = await client.SendAsync(
                                request).ConfigureAwait(false))
                            {
                                if (response.StatusCode == HttpStatusCode.OK)
                                {
                                    var body = await response.Content
                                        .ReadAsStringAsync().ConfigureAwait(false);
                                    if (body.Length > 64000)
                                        return new Result { Reason = "Response too large." };
                                    var envelope = PlaytesterJson.Parse(body) as
                                        Dictionary<string, object>;
                                    if (envelope != null &&
                                        string.Equals(envelope["id"] as string,
                                            requestId, StringComparison.Ordinal) &&
                                        envelope.TryGetValue("result", out var data) &&
                                        data is Dictionary<string, object> responseResult &&
                                        responseResult.TryGetValue(
                                            "structuredContent", out var structured) &&
                                        structured is Dictionary<string, object> fields &&
                                        string.Equals(fields["projectId"] as string,
                                            expectedProject, StringComparison.Ordinal))
                                    {
                                        result.Verified = true;
                                        return result;
                                    }
                                    return result;
                                }
                                if ((int)response.StatusCode == 401 ||
                                    (int)response.StatusCode == 403)
                                    return new Result {
                                        Reason = "Gateway blocked the bearer credential." };
                                if ((int)response.StatusCode >= 300 &&
                                    (int)response.StatusCode < 400)
                                    return new Result {
                                        Reason = "Unexpected authentication redirect." };
                            }
                        }
                    }
                    catch (Exception) { }
                    if (attempt < 2)
                        await Task.Delay(1000).ConfigureAwait(false);
                }
            }
            return result;
        }

    }
}
