# Isolated Codex Planning Host — E2 implementation (2026-10-28)

**State:** implemented inside Unity AI Workspace and compiled in Unity 6000.3.10f1 / Villians-Escape. **15/15 synthetic checks PASS**. **User-triggered live Codex Planning PASS on 2026-10-28:** task `127325a2f85747fc98f2ca7cc51dd887` completed after the earlier blocked attempt `3637bbcd021c4232bd95c227408911fa`. No claim of full sandbox/tool isolation.

## Purpose

The original `EmbeddedCodexSession` launches Codex with the `ai_playtester` MCP server to support legacy Test Chat. E2 planning must not be routed through that MCP-capable process. The new `WorkspaceCodexPlanningHost` is an independent process whose only intended task is producing planning text for `IWorkspaceAgentProvider`.

```text
Workspace > Agent
    +-- Legacy Test Chat -> EmbeddedCodexSession -> ai_playtester MCP (unchanged)
    +-- E2 Planning      -> WorkspaceCodexPlanningHost
                             -> private CODEX_HOME + separate login
                             -> scratch cwd (outside Unity project)
                             -> per-thread MCP inventory preflight
                             -> Codex text response correlated to Task ID
                             -> Coordinator -> authorized E1 Test read-only inspection
```

`WorkspaceAgentProviderHost` now uses the new Planning Host for Codex task-scoped turns. `EmbeddedCodexSession.Submit` refuses a new legacy Test Chat turn while Planning Host has an active/uncertain turn; the Planning Host refuses new turns while legacy Test Chat is busy.

## User workflow

1. Open **Tools > Unity AI Workspace > Open**, go to **Workspace > Agent**.
2. In **Isolated Planning Host**, choose **Connect Planning**. The tool resolves the existing Codex binary, or installs the managed runtime through the existing setup route.
3. Choose **Sign in** if needed, and complete the browser sign-in for the **separate** CODEX_HOME profile. Do not automatically copy legacy Codex credentials.
4. Check Planning Host account/status. It must be initialized, signed in and idle.
5. With a saved Unity scene and existing Test ledger, choose **Tools > Unity AI Workspace > Diagnostics > Run Codex Test Planning Task**. This is an opt-in Codex model turn, may consume account usage, and does not execute gameplay. It checks effective MCP state before turn/start.
6. Use the existing cancel/review task commands for task lifecycle. If a dispatched turn has unknown result, **Disconnect Planning** and explicitly reconnect; the task is not replayed automatically.

Planning Host never auto-connects after Editor reload; any interrupted task is reviewed separately in Task Store. The legacy Test ledger and conversation history are not migrated.

## Configuration / boundaries

- New CODEX_HOME: under `Environment.SpecialFolder.LocalApplicationData/UnityAIWorkspace/Planning/<project-hash>/CodexHome`, outside Assets/project. Credential data stays local to the OS user. **Do not include it in export, source control, CI artifacts or diagnostics.**
- Scratch working directory: `.../Planning/<project-hash>/ReadOnlyWork`. No Unity project directory is passed as Codex cwd.
- First connection creates a dedicated `config.toml`: `sandbox_mode = "read-only"`, `approval_policy = "never"`, `mcp_servers = {}`, `web_search = "disabled"`, `features.shell_tool = false`, `features.remote_plugin = false`, `apps._default.enabled = false`.
- On later connections, if `config.toml` changes the host **refuses to start** rather than silently modifying settings. Inspect the private profile before changing it.
- The Host removes known API-key/base-URL and Test MCP token environment variables before starting its child process. It never copies auth files from the legacy profile.
- `mcpServerStatus/list` with `threadId` must return a verified empty list with no pagination before `turn/start`; otherwise planning is blocked. Unexpected app-server tool/approval server requests are rejected. Unexpected tool items are treated as uncertain; after a dispatched turn with unknown result the Host is quarantined until disconnect.
- The independent process does NOT grant mutation permission. Actual Unity tool calls remain the responsibility of `WorkspaceAuthorizedToolGateway` with trusted host approvals.

**Limitations:** static configuration + zero MCP inventory do not prove every built-in Codex capability or OS sandbox behavior is absent. One live signed-in read-only planning turn and its task correlation **have been tested successfully**; behavior under tool requests, timeout/interrupt, other models and full OS/tool sandbox isolation have NOT been live-tested. The planning process runs under the current OS user and is not a hardware or OS sandbox boundary by itself. Do not enable project mutations or external side effects based only on the diagnostics.

## Diagnostics and acceptance

`Tools > Unity AI Workspace > Diagnostics > Verify Isolated Planning Host`: **15/15 synthetic/static checks PASS**. Confirms strict config, user-data directory outside the project, scratch directory separate, verified empty-MCP response handling, and disconnected default state.

Other existing E2 tests: Codex turn correlation **34/34 PASS**; MCP preflight **8/8 PASS**. All diagnostics are **manual only** after finalization and do not send a live model request.

Remaining acceptance for production: manual authenticated Codex planning turn with real thread/turn IDs; verify project/ledger hash unchanged; verify no unexpected MCP/app/shell/tool interactions; cancellation/timeout and Editor reload tests; measured account/model compatibility; then production permission UI for later E3 gameplay actions.

## Manual signed-in live acceptance command

After Connect Planning/Sign in, use `Tools > Unity AI Workspace > Diagnostics > Verify Live Codex Planning` for a **single, explicit live request**. The command verifies a bounded read-only Test snapshot hash before and after and requires persisted provider, conversation, turn and E1 observation evidence. If blocked or interrupted, it logs **NOT VERIFIED** and never retries. A live request may count against Codex usage. The Unity bridge currently exposes no allowed menu execution entry, the user invoked it locally. A subsequent local Unity Console entry reported **LIVE CODEX PLANNING PASS** on 2026-10-28.

## Profile v2 hardening / verified migration (2026-10-28)

The isolated config now disables `features.apps`, `hooks`, `goals`, `multi_agent`, `shell_snapshot` and `unified_exec`, in addition to the previous shell/remote plugin/MCP/app restrictions. This follows the documented Codex feature-flag configuration model, but **is not an operating-system sandbox**. If an existing private profile equals the exact previous tool-generated version, the next user-initiated Connect upgrades it via an atomic file replacement and keeps `config.toml.pre-v2.bak`. Any user-edited or unknown profile is refused rather than overwritten. The separate login files are not migrated or copied.

Temporary-directory diagnostics: **29/29 PASS**, including creation, deterministic re-read, exact legacy migration with backup and refusal to overwrite altered configuration. The one-time self-test hook was removed after verification; the Diagnostics menu is manual only. No Codex process was started by these tests. The Workspace > Agent tab additionally offers a **Verify live planning (read-only)** button, enabled only after explicit Planning Host connection and sign-in; it asks for confirmation before sending a real turn. The user must click it locally. Results also appear in Unity Console. **The first live attempt was blocked; the second user-triggered attempt PASSED after the protocol filter fix.**

## First live result and protocol item fix (2026-10-28)

A user started **Verify live planning (read-only)**. The app-server returned real conversation and turn IDs, but the task ended **Blocked / outcome unknown** with `Planning attempted an unexpected tool item`. The exact item kind was **not recorded**, so this result cannot conclusively establish whether the event was a tool invocation. The first attempt had no PASS; its Task ID was not replayed. A new task later PASSED.

Per Codex app-server protocol, `item/started` can announce a `userMessage` (the initiating input) as well as `agentMessage`, `reasoning`, `plan` and tool items. The original filter mistakenly rejected every kind except `agentMessage` and `reasoning`. The corrected `WorkspaceCodexPlanningItemPolicy` permits only passive `userMessage`, `agentMessage`, `reasoning`, `plan` and `contextCompaction`. Actual execution kinds such as `commandExecution`, `fileChange`, `mcpToolCall`, `webSearch`, `dynamicToolCall` remain blocked. Unexpected items produce a sanitized type identifier, request a best-effort interruption and quarantine the session. Unknown terminal statuses are not treated as successful completion.

Synthetic policy checks: **42/42 PASS**, without starting a model. To run them manually: `Tools > Unity AI Workspace > Diagnostics > Verify Codex Planning Item Policy`. The script does not auto-run on Editor reload.

This follow-up was performed manually. The new task PASS is recorded below; the old task remains Blocked. Future failures still require explicit review and no automatic replay.

## Verified live acceptance — 2026-10-28

Unity Console recorded `LIVE CODEX PLANNING PASS` at **2026-10-28T13:42:32.6064157Z** for Task `127325a2f85747fc98f2ca7cc51dd887`, Codex Conversation `01a182bf-6d1c-7bc0-8128-1d51d74e44ef`, Turn `01a182bf-6df1-7d32-b063-a254cf386c8c`, `status completed`. The application reported separate planning turn attribution, authorized bounded E1 Test ledger/scene read-only inspection and an unchanged ledger/saved-scene fingerprint. Editor `compiling=false` and no new Console compilation errors were observed after this run.

**Accepted scope:** a single signed-in Codex read-only planning round trip + Coordinator/Task Store correlation + scoped E1 inspection. This is **not** a gameplay test, a project-wide hash, verified prevention of every native/OS tool, timeout/cancel crash-injection proof, permission authorization for writes, or verification of other Agent Providers. E3 remains disabled until its own explicit approval and regression tests.
