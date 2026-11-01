# Managed External MCP Agent Runner (local pilot)

The MCP server is independent of the AI vendor. This optional client
runs a polling loop with one of the installed CLI Agent adapters.

## Start from Unity

1. Open Tools > Unity AI Workspace > Agent, and select **External Agent (MCP)**.
2. Open **Shared MCP Server > Setup** and start the local MCP listener.
3. In **Managed Local Agent Runner**, select Codex or Claude, confirm
   Python and the native Agent executable paths, and click **Start local runner**.
4. Wait for the selected client to report recent polling before
   submitting an approved read-only Chat or Test Task.
5. Click **Stop local runner** to revoke its temporary credential.

The Codex adapter reuses the native Codex executable configured in
Agent Setup when available; CLI authentication may still require its
own sign-in. Claude must have a compatible native CLI installed.
Python requires no third-party dependencies.

The runner source is stored as `workspace_mcp_runner.py.txt`; Unity
copies it to OS temporary storage only when explicitly started.
Neither model prompts nor bearer secrets are written to project files.
The runner never starts on Editor reload. Stop during a turn marks
its outcome uncertain rather than replaying it.

**Verified:** Python syntax and CLI help, local MCP registration/polling
and credential cleanup, and Codex Direct three-turn reliability.

**Not yet verified:** full managed MCP claim -> native Codex/Claude CLI
inference -> complete -> authoritative Task Journal on a real Task.
Do not use this pilot for destructive/production tasks. Read-only CLI
flags do not constitute an OS-enforced sandbox. No remote/public
endpoint is created.
