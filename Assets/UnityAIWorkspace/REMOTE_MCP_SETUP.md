# Unity AI Workspace — Remote MCP Connections

Current implementation: 2026-10-30 · Unity 6000.3.10f1 · Villians-Escape

## Choose a connection method

The MCP Server and client credentials are shared; the **Remote Transport** is a separate selectable adapter. Open **Tools > Unity AI Workspace > Open > MCP Connections**. Select a **Connection method**, press **Connect** and approve exposing the local MCP endpoint to the Internet. The tool will start the Local MCP listener when needed and create a restricted Tool Client credential only if no active read-only client exists. Once external HTTPS and bearer authorization have been verified, **Copy URL** becomes available. Use **Disconnect** to stop the tunnel without revoking ordinary client credentials.

Current transport adapters:

| Connection method | Requirements | URL | Use |
| --- | --- | --- | --- |
| Cloudflare Quick Tunnel | Install `cloudflared`, **no Cloudflare account/domain** | Random `https://*.trycloudflare.com/mcp` | Development or temporary testing; no SSE, no uptime guarantee, hostname changes on restart |
| ngrok | Install and authenticate ngrok CLI once | ngrok HTTPS hostname; reserved URL optional | Local/remote testing using preconfigured ngrok account |

Adapters are independent of Codex, Claude, and the external Agent provider. To add new transports later, implement `IWorkspaceMcpRemoteAdapter`, register it in `WorkspaceMcpRemoteAccess`, and reuse `WorkspaceMcpRemoteProbe.VerifyAsync`.

### Cloudflare Quick Tunnel

- **Official installation guide:** https://developers.cloudflare.com/tunnel/downloads/
- The tool searches system PATH, common Windows install paths, Downloads and the saved executable path. Downloaded Windows filenames like `cloudflared-windows-amd64.exe` are recognized without renaming.
- If the CLI is missing, the **Install cloudflared · official guide** button appears on the main card. The actual executable can also be chosen in **Advanced**.
- No Cloudflare account, domain, tunnel token, or Dashboard setup is required for Quick Tunnel. This is **not** a named, managed Cloudflare Tunnel.
- Caveat: Cloudflare Quick Tunnels are development-only and do **not** support Server-Sent Events (SSE), so not every external MCP client works with them; the Workspace 2026 implementation uses stateless JSON HTTP requests.

### ngrok

- The tool auto-detects ngrok. If not installed or authenticated, install/configure it in ngrok CLI once.
- Advanced allows a reserved HTTPS hostname. An existing tunnel serving the same reserved hostname must be stopped before starting another.
- Tunnel logs and authentication tokens are **not** copied into Unity source or ChatGPT prompts. The ngrok process is managed by this Editor.

### Shared security and verification

1. All public endpoint access requires individual **Bearer credentials**. An anonymous public request must be rejected with HTTP 401, followed by a restricted bearer-authenticated `workspace_info` request that returns the expected current project ID. Only then is the public URL marked **verified**.
2. The temporary restricted probe credential is revoked after validation. No public tunnel or model request is opened merely by visiting the MCP page.
3. If a client credential was created on Connect, the token is copied once and can be copied again only while the same Editor page retains it in memory. **Save it in the MCP client's secure settings**. Existing tokens are hashed and cannot be recovered.
4. Remote connection to clients that **require OAuth login** (rather than manual Bearer header configuration) is **not yet available**. A tunnel alone is not an OAuth authorization gateway. No direct gameplay/editor-edit commands are exposed through the current MCP tool list.
5. The managed tunnel is explicitly approved by the user, never automatically restarted across Unity compile/domain reload, and is stopped when the Editor quits or reloads. If the process quits, status must not pretend the URL remains valid.

## Latest QA evidence

`[MCP multi-provider QA] PASS; adapters=2, selector=True, connect=True, copy=True, unchanged=True, ngrokAvailable=True, cloudflaredAvailable=False; no external process or model turn launched.`

This verifies registration, UI selection, and safe preflight. On the test computer, **ngrok was found, while cloudflared was not**. It does not prove either remote tunnel has been successfully started and verified from outside Unity. A live external client smoke test is pending explicit user Connect.

## Remaining work

- Cloudflare Named Tunnel + Access/OAuth gateway for managed production-style remote access and clients requiring OAuth.
- Real end-to-end remote AI client validation, including client protocol compatibility and actual Agent Executor polling/response.
- Responsive Unity Editor visual inspection and font overlap QA at various window widths.
- The Codex `turn/start` fault remains a separate Agent runtime task.
