# Unity AI Workspace — Extensible Agent Providers (2026-10-29)

## Architecture contract

One Task model, one Task Coordinator, one authoritative Task Journal, one
Tool Gateway and approval pipeline. The selected provider only runs an
Agent turn; it must not create an alternative Task record or grant tools.

Task -> Module/Role/Knowledge -> WorkspaceTaskCoordinator -> IWorkspaceAgentProvider
-> provider protocol adapter -> WorkspaceAgentTurnResult -> original Task Coordinator
-> read-only inspection / verification -> Task Journal.

## Core separation

- **Agent provider**: actual reasoning Agent (Codex, an ACP-compatible CLI,
  a vendor SDK/API, an external MCP-hosted Agent). A registered adapter must
  implement IWorkspaceAgentProvider and a declared capabilities descriptor.
- **Agent transport**: Codex app-server/CLI, ACP over stdio, an SDK/API, A2A,
  or an MCP inbound turn handoff. Transport does not own Tasks.
- **MCP server**: gives outside agents limited tools and Workspace context.
  MCP alone is NOT an AI Agent or an automatic Agent-prompt protocol.
- **Module**: owns task domain, tool declarations and verification rules.
  A Role/Skill supplies context, never permissions.
- **Task Coordinator**: owns state, cancellation, project-revision checks,
  idempotency, approvals, evidence and verification, regardless of provider.
- **Tool Gateway**: requires explicit capability and permission checks. Agent
  output cannot authorize project mutation.

## Provider interface

IWorkspaceAgentProvider: ProviderId, DisplayName, CanStartTurn, Status,
RunTurnAsync(request, CancellationToken) -> WorkspaceAgentTurnResult.

IWorkspaceAgentProviderFeatures: Transport, SupportsModelSelection,
SupportsEffortSelection, SupportsInteractiveChat, SupportsTaskTurns,
RequiresClientPoll.

New provider adapters are registered centrally only when implemented.
Hide unsupported capabilities instead of showing misleading controls.
Model and effort are provider-specific optional settings; never apply a
Codex catalog to another provider.

## Initial adapters

- **Codex**: existing operational isolated app-server integration. Retain
  all existing account, model and Task Journal behavior.
- **External Agent (MCP)**: Unity publishes exactly one pending Agent turn,
  which a trusted external MCP client must poll and explicitly claim.
  Return requires one-time claim ID, Task ID, Module ID, and Turn ID.
  No extra Task is created. Timeouts and disconnects are UNKNOWN, not
  Completed. External clients are not launched automatically.
  The external Agent chooses its own model and effort.
- **ACP** (future): implement ACP initialize, session/new,
  session/prompt, cancellation and notifications in a transport adapter.
  The same provider contract, Task Coordinator and Tool Gateway apply.
- **API / SDK** (future): vendor-specific authentication, streaming and
  tool-response handling remain inside adapters.
- **A2A** (future): agent discovery, task id mapping, long-running status
  and event subscriptions belong to transport adapter, not the Workspace
  Task Journal.

## MCP compatibility and limits

Existing Test gameplay MCP tools remain available for compatibility,
but legacy workspace_task_* handoff tools are not part of the new
provider-neutral workflow. The new workspace_agent_turn_* tools form
the External MCP provider turn transport.

MCP is currently localhost HTTP with bearer-token authentication.
Remote/cloud Agents need a separately secured transport. Multiple remote
clients with the same token are not distinct trusted identities.

The external MCP provider now supports both Task turns and read-only
Chat turns through the same IWorkspaceAgentProvider and bounded turn
broker. Chat remains separate from Task Journal: conversations use the
existing Chat History store and shared Project Knowledge preflight.
Codex Chat retains its isolated RunInquiryAsync path behind
WorkspaceChatProviderGateway. Each assistant message stores optional
providerId metadata without migrating v1 Chat History files.

"Ready" for an external MCP provider means its localhost server can accept
a turn, not that a remote Agent is online. An external MCP host must poll,
claim and complete each turn. If no client is polling, the turn times out
and the result is unknown; it is never silently sent to Codex.

The local Connections > Check connection diagnostics validate authentication,
tool catalogue and a synthetic provider turn (claim, invalid/duplicate
claims, result correlation and duplicate completion). This test does NOT
create a user Task or verify behavior of a real external Agent.

## Verified on 2026-10-29 — Villians-Escape

- Unity 6000.3.10f1 finished compilation without new errors.
- Local HTTP MCP diagnostic: PASS, 21 checks (auth, origin, catalogue,
  claim, duplicate/wrong claim, correlated response and duplicate submit).
- Isolated broker cancellation and transport disconnect: PASS; both
  produced OutcomeUnknown without automatic retry.
- An Assets/UnityAIWorkspace source reference scan found no remaining
  use of WorkspaceExternalTaskQueue. The obsolete source was deleted via
  Unity AssetDatabase; legacy data files were not deleted.
- The temporary one-shot verification hook was removed after testing.
  The reusable Connections > Check connection diagnostic remains.
- NOT verified: an external ChatGPT/Codex/ACP client polling Unity from
  outside the Editor; actual Chat/Task content from a real Agent; a
  300-second timeout under wall-clock conditions; restart continuity
  through an active in-flight Task. Do not claim these as passed.

## External MCP client presence preflight (2026-10-29)

- The external MCP Provider now requires an authenticated external client
  to call workspace_agent_client_register (declaring supportsTurnPolling)
  and workspace_agent_turn_list before it can start a Chat/Task turn.
- Listener open != Agent connected. The UI reports **recent polling
  activity**, never guaranteed continuous availability or actual AI identity.
- The previous local diagnostic remains independent: it exercises the
  synthetic turn broker without registering a fake external client.
- Post-change loopback HTTP preflight: **PASS 21 checks**; the synthetic
  diagnostic did not mark the provider as externally ready.
- The temporary self-test file was deleted from Unity Assets and subsequent
  compile returned no new errors.
- **Not verified**: actual ChatGPT or other external reasoning Agent
  delivering one Chat/Task turn through this Workspace MCP endpoint.
  Wonder Match Connect is a separate bridge and cannot stand in for
  Workspace MCP without an explicit proxy/connector.

## External Agent connectivity (next test)

Workspace MCP currently listens only on local 127.0.0.1 with bearer auth.
Wonder Match Connect is a separate ChatGPT bridge and does not by itself
expose Workspace's workspace_agent_turn_* tools.

An authenticated real client must call workspace_agent_client_register
with clientName and supportsTurnPolling=true, then call
workspace_agent_turn_list. The Provider is available only after an
observed recent poll; this is a liveness hint, not proof of the client's
AI identity or continued polling. The client must then claim and complete
a real Chat/Task turn. The shared Chat History / Task Journal decides
whether the result actually arrived, and independent verification rules
still apply. A remote client needs a separately configured secure HTTPS
relay; do not publish raw bearer credentials in configuration examples
or logs. The local synthetic diagnostic does NOT register a client or
set Provider ready.

The currently implemented module Task executor is Test read-only
planning. Register future module executors independently of provider
availability. No synthetic "AI finished" state counts as gameplay pass.

## Failure policies

- Claim may happen once; never automatically reissue after lost reply.
- Complete requires all correlation identifiers and one-time claim ID.
- Reject unknown/unclaimed/duplicate results and oversized responses.
- Preserve the original Task's evidence-based verification.
- If Unity reloads while an Agent is working, the Task must be reviewed;
  a transport reconnection must not automatically replay it.
- Future multi-Agent concurrency requires per-project mutation leases and
  explicit capability-level locks before it is enabled.

## Official references (reviewed 2026-10-29)

- MCP architecture: https://modelcontextprotocol.io/docs/learn/architecture
- MCP spec and supported transports: https://github.com/modelcontextprotocol/modelcontextprotocol
- ACP Gemini CLI mode: https://geminicli.com/docs/cli/acp-mode/
- Codex app-server: https://learn.chatgpt.com/docs/app-server
- A2A: https://a2a-protocol.org/v1.0.0/specification
- GitHub Copilot SDK session lifecycle:
  https://docs.github.com/en/copilot/how-tos/copilot-sdk/features/agent-loop

## Provider-specific setup UI

Provider setup belongs under the shared Agent tab, never as a new top-level
Workspace tab. The provider selector is always shared. Registered operational
providers expose a Setup / Manage action whose implementation is registered
per Provider ID. Codex retains its existing account/runtime setup view; MCP
embeds the existing WorkspaceConnectionsPage inside the Agent scroller.

Legacy navigation to `connections` redirects to `agent/mcp/setup`.
The Test Runtime links to generic Agent Settings and does not own MCP
transport configuration. Adding an ACP, SDK or A2A Provider needs its own
setup view and registration, not a new Workspace tab or Task flow.

## Connection presentation (Phase 1 / Batch 2)

- `IWorkspaceAgentConnectionState` is an optional Editor/UI status adapter.
  Providers own their connection semantics; shared Agent, Chat and Task UI
  use `WorkspaceAgentConnectionStatus.From(provider)` for display only.
- Display phases are Disconnected, Connecting, Ready, Busy and Error.
  These labels do not replace `CanStartTurn`, authentication, authorization,
  Task Coordinator state or evidence-based verification.
- External MCP distinguishes listener Listening from recent authenticated
  client polling. A recent poll permits a turn to be offered but does not
  establish external Agent identity, ongoing availability or task success.
- MCP Setup updates Start/Stop, port availability, endpoint, client presence
  and diagnostics without rebuilding focused fields on every UI refresh.
- After a failed listener start, display `LastError` separately; local
  diagnostics are not a real external Agent round trip.
- Phase 1 Batch 2 was source-reviewed and compiled without new errors after
  its final patch on 2026-10-29. Actual EditorWindow pointer/keyboard testing
  and external Agent turn testing are still pending.

## Agent UI responsiveness (Phase 1 / Batch 3)

- A single Agent vertical scroller owns both Provider setups. Embedded MCP
  no longer adds a second page gutter or nested vertical scroll.
- Agent cards and Model/Effort fields stretch to their parent in compact
  column mode instead of combining 100% width with horizontal margins.
- Narrow docks allow long Provider/status labels and setup buttons to wrap.
  The Workspace header shortens its title below 460 px; the full project
  label remains visible on wider docks.
- On 2026-10-29, a temporary Unity UI Toolkit smoke harness opened a
  separate EditorWindow and measured actual visible cards/buttons at
  360, 600, 800 and 1200 px for Agent Overview, Codex Setup and MCP Setup.
  Console: `Responsive smoke PASS: measured=12/12; overflow=0`.
- That test checked element bounds, not glyph appearance or manual pointer
  interactions. The temporary harness was removed after execution and the
  host source was verified byte-for-byte identical to its pre-test version.
- Still required before Phase 1 sign-off: inspect real glyph rendering,
  click Provider selection/Setup/Back, test focus/popup behavior,
  and verify narrow dock input interactions manually.

## Legacy UI audit (Phase 1 / Batch 4)

- Audited all 102 C# scripts under `Assets/UnityAIWorkspace/Editor`
  for references to the previous standalone Connections window, IMGUI fallback,
  Codex controller and Test chat UI. This is an Editor-folder scope audit,
  not a verified whole-project reflection or serialized-reference scan.
- `WorkspaceAgentWindow` remains the UI Toolkit Codex setup/controller;
  `WorkspaceIMGUIFallback` is still referenced by `UnityAIWorkspaceWindow`;
  `WorkspaceChatPanel` and `WorkspacePlaytestChatBinding` still support
  the legacy Test interaction. These components must not be deleted.
- No additional C# reference to `WorkspaceConnectionsWindow` was found inside
  the audited Editor scripts. Retain its public type for compatibility until
  external integrations and possible serialized callers are assessed. It now
  clearly directs the user to Agent > External Agent (MCP) > Setup.
- `UnityAIWorkspaceWindow.CreateGUI` explicitly disables IMGUI compatibility
  mode in the current UI flow; the fallback is preserved but is not proof of
  a functioning supported fallback switch. Any reactivation requires GUI QA.
- IMGUI fallback status now follows the selected Provider and its own
  connection state, the legacy navigation uses the Modules route, and Test
  planning prompts no longer assume Codex is the selected provider.
- The source changes compiled without new errors after the October 29, 2026
  domain reload. Manual pointer/UI inspection and real MCP Agent turns
  remain final-acceptance tasks rather than assumed passes.

## Phase 1 final Agent UI QA (Batch 5)

- 2026-10-29: Registered Codex and External MCP adapters; Agent UI can
  open/close each Provider-specific Setup independently of selection.
  A temporary Editor QA harness verified 12/12 isolated checks:
  registry completeness, Agent page build, selection unchanged by build,
  Codex Setup/Back, MCP Setup/Back, explicit Codex/MCP selection,
  rejection of unsupported Provider IDs, Chat gateway readiness routing,
  and connection status availability.
- Console evidence: `[Workspace Phase 1 QA] PASS: checks=12/12`.
  No Task, Chat model turn, gameplay command, or scene change was executed.
- The temporary QA harness was removed; `WorkspaceAgentPage.cs`
  SHA-256 after cleanup matched its pre-test source exactly.
  Final Unity import completed without new compiler errors.
- QA found a stale Chat connection indicator: `WorkspaceChatPage.Tick`
  previously refreshed only on chat/knowledge changes. It now also
  observes the selected Provider's connection phase, label, detail,
  and ability to start a turn, updating MCP client polling status live.
- Earlier Batch 3 measured 12/12 visible UI layouts at widths 360,
  600, 800 and 1200 px. This is a geometric UITK smoke test, not a
  visual glyph rendering, keyboard focus, or pointer-click certification.
- Verified only with local Editor diagnostics: Provider setup transitions,
  selector persistence within one Editor domain and routing/readiness
  contracts. Cross-domain persistence after intentionally changing
  user settings, real keyboard/pointer operations, and real external MCP
  Agent turn completion were NOT tested. Do not claim those as PASS.
- Phase 1 implementation and automated smoke verification are complete.
  Human visual/interaction acceptance and Phase 2 real MCP Agent
  end-to-end verification remain separate release gates. Preserve
  existing Provider configuration, project knowledge, task histories
  and the shared Task Coordinator throughout these later checks.

## Phase 2 — External MCP client verification

- 2026-10-30: Confirmed a real local HTTP listener passed 21/21
  bounded MCP protocol checks (bearer rejection, tool discovery, pending
  turn/list/claim, one-time claim, invalid claim rejection, response
  correlation and duplicate completion rejection). This was a synthetic
  local loopback client, NOT a separate AI Agent. The temporary test
  was deleted and `PlaytesterConnectionChecks.cs` restored to its exact
  original SHA-256.
- Fixed Overview Agent card and Task Inspector to follow the active
  `IWorkspaceAgentProvider` status instead of always reporting Codex.
  For external MCP the model/account belongs to the external client.
- Added `WorkspaceExternalClientVerification`, an opt-in session-only
  live handoff check accessible in Agent > External Agent (MCP) > Setup.
  It requires a running listener and a recently registered, polling
  external client, obtains confirmation before sending a read-only
  challenge, and checks the provider/turn IDs and returned challenge.
  It does NOT create a Workspace Task, mutate gameplay or grant
  additional Unity permissions. Cancellation or disconnection is
  treated as uncertain; there is no automatic replay.
- A matching live reply verifies only a client handoff and response,
  not the identity of an AI model or proof of model inference. The
  external agent must be independently configured; a Unity local
  loopback self-test is not an AI integration test.
- Separate acceptance gate: connect a real external MCP client,
  register it with `workspace_agent_client_register`, poll via
  `workspace_agent_turn_list`, complete the opt-in challenge, and
  then verify one Chat/Task response and its existing journal/evidence
  without changing the shared Task Coordinator. This gate was NOT
  passed by the local synthetic test.

## MCP separation roadmap — approved / Phase A

- 2026-10-30: Phase A implements a provider-independent `WorkspaceMcpService`
  boundary with a `WorkspaceLoopbackMcpTransport` adapter around the
  existing `PlaytesterConnection`. The listener retains its current saved
  port, bearer token, acceptance preference, reload behavior and MCP
  endpoint; no migration or duplicate listener was introduced.
- The Agent page now displays a Shared Integrations > MCP Server card
  regardless of the active AI Provider. MCP Setup opens from this shared
  card without changing the selected Provider. The legacy
  `external-mcp` provider selection and `agent/mcp/setup` navigation
  remain compatible, but they no longer own server lifecycle/UI state.
- MCP Setup explicitly describes a shared local service and distinguishes
  access for Unity tools from selecting an external Agent as a Task
  executor. Only loopback is supported in this batch: a public endpoint
  is not created and server availability is not proof of a live Agent.
- The new UI/service compiled with no new Console errors. Temporary
  verification source was removed and `WorkspaceAgentPage.cs` restored
  to its exact post-implementation SHA-256. Automated UI test logs
  could not be recovered reliably from this Editor session, so manual
  visual/click acceptance remains open; do not claim a smoke PASS.
- Phase B pending: authenticated multi-client identity, client-specific
  capabilities/permissions, targeted one-time claim/turn delivery and
  safe revocation. The existing bearer token is shared across clients,
  `WorkspaceExternalAgentClientPresence` records one self-reported
  identity, and `WorkspaceExternalAgentTurnBroker` supports only one
  pending turn. Do not expose multiple client selectors or claim
  concurrency until those constraints are resolved and tested.
- Phase C pending: remote-access adapter registry and verified managed
  ngrok/Cloudflare/custom HTTPS implementations. Separate local listener
  and remote access lifecycle, credential handling and health checks.
  Remote deployment requires hardened authentication, origin checks,
  scope enforcement, revocation and authorization tests before enabling
  a public endpoint. Remote adapters must not be tied to one AI vendor.
- The shared Task Coordinator, Journal, Project Knowledge and Skills
  are unchanged in Phase A. Direct Codex continues operating without
  starting MCP. New Claude adapters will appear only after operational
  setup and task execution are verified.

## Batch B1 verification — local MCP multi-client

- Verified in Unity Editor (Villians-Escape, Unity 6000.3.10f1):
  `Assets/UnityAIWorkspace/BATCH_B_SECURITY_QA.md` reports **PASS 24/24**
  on actual loopback HTTP/MCP requests. This was synthetic client traffic;
  no AI model, remote tunnel, user Chat, Workspace Task or gameplay was run.
- Covered distinct per-client bearer credentials, unauthorized HTTP 401,
  scoped `tools/list` and read-only restrictions, client-specific presence
  and executor targeting, one-time claim/complete, cross-client rejection,
  invalid/replayed claim rejection, revocation at HTTP auth, and uncertain
  outcomes for revoked in-flight turns.
- Test credentials were revoked and forgotten and the prior executor was
  restored by the QA harness. The temporary QA harness was then removed
  completely. `PlaytesterConnectionChecks.cs` was verified against its
  pre-test SHA-256 `48ce9e15b7c08becf730d8dcb55b185dc6fa696e7e5f7159507c4fab7418545b`.
  Unity recompiled without new Console errors and the active scene stayed clean.
- Local multi-client credentials are persisted as token hashes; the legacy
  shared bearer credential remains enabled for backward compatibility and
  retains existing permissions. An MCP server that accepts this credential
  **must not be exposed to an untrusted network**. Token revocation or
  rotation does not replace module authorization and audit logging.
- B1 provides one selected external executor at a time, backed by the
  existing single-turn broker. Multi-client presence does not mean parallel
  Task execution. It is not proof of an AI model's identity.
- Before enabling remote access (Batch C), gate access on audited per-client
  scopes (including legacy credential restrictions), explicit remote auth,
  HTTPS and trusted proxy assumptions, origin and host validation, replay
  and cross-client security checks, and administrative revocation. Managed
  tunnels must not auto-start after reconnect unless explicitly configured
  and the safety checks pass.

## Batch C foundation — provider-neutral remote access

- 2026-10-30: Added `WorkspaceMcpRemoteAccess` and
  `IWorkspaceMcpRemoteAdapter` as a provider-independent registration and
  lifecycle boundary. A remote adapter transports an existing local MCP
  endpoint; it does not own the selected AI Provider, MCP tools, Task
  Coordinator, permissions or model account.
- No ngrok/Cloudflare/custom HTTPS adapter is registered in this batch.
  The registry exposes only actual implementations, never pretend
  connections. Local MCP continues operating without a public URL.
- Publication intentionally fails closed until a verified authenticated
  HTTPS gateway with revocation and audited remote authorization is
  implemented. `WorkspaceMcpRemoteAccess.Start` will not invoke an
  adapter while these prerequisites remain unmet. No tunnel or cloud
  endpoint has been started.
- Added an opt-in `WorkspaceMcpClientRegistry.SetLegacyEnabled` control.
  Existing installations keep their legacy shared token enabled by
  default. Disabling it requires a different selected executor and no
  active external Agent turn. Disabled legacy credentials are rejected
  by both HTTP authentication and tool authorization. The MCP Setup UI
  shows the current legacy state and the fact that Remote Access is not
  yet installed.
- Local security test `Assets/UnityAIWorkspace/REMOTE_GUARD_QA.md`
  reports **PASS 10/10**: no automatic remote publication, explicit
  token migration, deny disabled legacy credentials, preserve dedicated
  credentials and fail closed before calling a remote adapter.
  Test restored original selected executor/legacy setting and removed its
  test credential. Temporary harness removed and production
  `WorkspaceMcpRemoteAccess.cs` verified against SHA-256
  `bd3a0456b114089e54173b259dc3cf70b9e022842bede8afffccdd51148cf601`.
  Unity Editor compiled without new Console errors; scene was not modified.
- Remaining: a real Codex/Claude (or other supported runner) executing an
  inbound MCP turn has **not** been verified. The active server does not
  implement remote OAuth 2.1 resource metadata, authorization-server
  discovery, or the latest protocol-era compatibility requirements.
  Before enabling public ngrok/Cloudflare/custom HTTPS adapters, implement
  and test authorization, scopes, host/origin proxy validation, TLS,
  ownership/revocation, and reconnect/stop safety on the actual chosen
  tunnel implementation. Do not infer remote readiness from local tests.

## Batch B2 — shared Agent turn runner and Codex verification

- A provider-neutral `WorkspaceAgentTurnRunner` now handles one
  user-requested Chat/Task planning turn at a time, without creating
  another Task Engine, starting a second Codex service or re-running
  failed/uncertain turns. It checks provider readiness and exact
  Provider/Task/Module result correlation; provider switching and
  Chat/Task submission are blocked while a turn is active.
- `WorkspaceChatProviderGateway` preserves the existing isolated
  Codex read-only inquiry path inside the shared turn guard; all
  other providers use their existing `RunTurnAsync`. The Test planning
  module now enters the same guard, while Task Coordinator, Store and
  Journal remain unchanged.
- The Agent UI has a user-confirmed **Verify Codex live turn** action.
  It is available only when the Codex isolated Planning Host is
  connected and signed in, no Chat/Task is busy and Codex is selected.
  The check sends one bounded read-only challenge with no Unity tools,
  creates no Workspace Task and never auto-retries. Model usage
  could consume quota or incur charges.
- Synthetic QA recorded in `Assets/UnityAIWorkspace/BATCH_B2_RUNNER_QA.md`:
  13 mock-behavior checks passed (single owner, concurrent-dispatch
  rejection, non-replay, result correlation, readiness, cancellation
  and cleanup). Its fourteenth line records readiness only, not an
  additional live inference: isolated Codex Planning Host was **not
  connected or signed in**, so no model request was sent.
- The temporary QA harness was removed; production
  `WorkspaceAgentTurnRunner.cs` was restored to SHA-256
  `4c62666367f1c1e154fa9d79ecc034fdf7fa6d3f83980cc165aa16d5477985e0`.
  Unity Editor compiled with no new Console errors and the active
  scene remained clean.
- The existing Agent Provider diagnostics were updated to expect
  both Codex and External MCP adapters instead of hardcoding exactly
  one registered provider.
- Remaining to complete B2: user sign-in to the isolated Codex
  Planning Host and a user-confirmed **real model round-trip**,
  followed by inspection of the result; adding Claude Direct
  requires its own verified runtime adapter rather than reusing
  MCP as an AI model. MCP client polling remains external/client-side,
  and Remote Access is still disabled until independent authorization
  gates pass.

## Batch B2 live Codex verification — observed result

- On 2026-10-30 at 03:57:19 UTC, the Unity Console recorded:
  `[Unity AI Workspace] Codex live turn verification: PASS: Codex returned
  the exact challenge. Real read-only model handoff verified (not Task/gameplay).`
  This confirms a user-initiated **real Codex turn** completed and matched
  its challenge through the shared Workspace Agent Turn Runner.
- This is not an end-to-end Workspace Task or gameplay verification.
  The earlier `BATCH_B2_RUNNER_QA.md` mock report predates sign-in
  and remains a separate synthetic result.
- At 03:58:06 UTC the Console recorded an **unexpected Planning Host exit**
  with exit code `0x00000000`, phase `turn/start`, and captured
  `authentication` diagnostic category. The recent protocol trail also
  includes `turn/completed`, but that trail by itself does not prove
  the affected turn was processed or what caused the process to exit.
  Do not interpret exit code zero as proof of healthy availability.
- Follow-up: inspect host/process exit during a fresh, explicitly
  authorized read-only Task; preserve uncertain outcomes and do not
  auto-replay or silently restart a previously dispatched turn.
  No further AI request was sent during this verification review.

## Batch B2 — verified read-only Codex Task and Planning Host exit handling

- Observed a Codex Planning Host exit on 2026-10-30 03:58:06 UTC
  with exit code 0 and a trailing `turn/completed` protocol frame.
  Existing `WorkspaceCodexPlanningHost.Pump` checked `process.HasExited`
  **before** handling queued stdout frames. This could discard a valid
  terminal event and misclassify an outcome. The order is now reversed:
  already-received protocol frames undergo normal correlation, status,
  and tool-policy checks before classifying an exited process. An
  incompletely correlated turn remains **unknown**, never replayed.
  Successful exit of the Codex process still leaves it disconnected
  and does not trigger silent restart.
- Following that change, a single explicitly approved live Codex Test
  planning Task was run using the existing `WorkspaceTestCodexTaskRunner`,
  shared Agent Turn Runner, Task Coordinator and read-only inspection
  gateway. No gameplay or Unity scene modification was requested.
  No previous Task was replayed.
- Test Task ID: `a2ce1378286f4dff8f3304f584de1fc4`.
  At 2026-10-30 04:05:23 UTC the Codex turn status was `completed`.
  `BATCH_B2_TASK_E2E_QA.md` reports **PASS**, Task state
  `Completed`, with a persisted verification event and nine journal
  events. The previously recorded Task was also `Completed`.
- `BATCH_B2_JOURNAL_QA.md` independently re-read the journal through
  `WorkspaceTaskStore.Read` (hash-chain checked), and confirms:
  **PASS**, revision 9, 9 events, exactly one verification record
  with `Passed` and 4 evidence references, 1 executed read-only
  tool resolution, and visibility in `WorkspaceTaskHistory`.
- Temporary one-shot QA and journal recheck code were removed.
  `WorkspaceAgentProviderDiagnostics.cs` was restored to the
  exact pre-test SHA-256
  `b013b9c60df7be5bcb2b277b2df471417c93463d534989c09508b52eaeef39b0`.
  Unity 6000.3.10f1 compiled with no new Console errors; scene
  `Assets/_Root/Game/Precent/present.unity` stayed clean.
- Acceptance: **B2 read-only Codex end-to-end Task confirmed**.
  Remaining reliability work: prolonged/multiple-turn resilience and
  explaining why the earlier Codex process exited after a completed
  response; the stdout ordering fix addresses misclassification,
  not necessarily the external process's root exit cause. MCP external
  Agent automation and public Remote Access remain separate, unverified
  features with their existing authorization gates.

## Managed External MCP Agent Runner — local pilot

- 2026-10-30: Added standalone, provider-neutral local MCP client source
  `Assets/UnityAIWorkspace/ExternalRunner/workspace_mcp_runner.py.txt`.
  It is a text asset because the Unity bridge does not permit direct
  `.py` writes. A runnable copy is created in local OS temp storage
  **only on explicit Start**. Requires Python 3.10+ and an installed
  native Agent CLI. The MCP transport handles initialize/list/register,
  poll, one-time claim and complete; model execution is separated into
  Codex and Claude CLI adapters. No Task Engine, Journal or server
  duplication is introduced.
- `WorkspaceManagedMcpAgentRunner` provides explicit Start/Stop in
  Agent > Shared MCP Server > Setup. Local-only loopback; no tunnel.
  Start requires the External Agent (MCP) provider to be selected and
  the server to be running. A dedicated, short-lived client token is
  transmitted only through process environment, not command arguments
  or project source. Stop/reload revokes its token, clears the client
  and restores prior executor selection. No automatic startup/retries.
  Existing Codex CLI selection can be reused; Codex and Claude paths
  are independent. If the CLI is not signed in, Agent inference will
  fail without changing the Workspace Task Journal to success.
- Found and fixed a real MCP HTTP 500 issue: listener worker-thread
  authentication previously accessed `EditorPrefs.GetBool`.
  `WorkspaceMcpClientRegistry.Initialize` now caches legacy-token
  permission on the Unity main thread and synchronizes changes.
  Worker threads read only the cached value. Safe error classification
  records phase/type, never bearer tokens or request contents.
- `BATCH_B2_MULTITURN_QA.md`: **PASS 3/3** consecutive real Codex
  read-only model turns. Planning Host remained connected/signed in.
- `BATCH_C_MANAGED_RUNNER_QA.md`: **PASS** Python syntax and CLI
  `--help` smoke test (no model or network).
- `BATCH_C_MANAGED_POLL_QA.md`: **PASS** managed local client registration
  and polling over actual HTTP/MCP, scoped credential cleanup and
  restoration of previous Provider/settings. No Agent model turn
  or gameplay was sent in this test.
- Do not mark the managed external runner as fully production-ready:
  an actual Codex/Claude CLI invocation through the MCP claim/complete
  path, multiple-turn resilience, subprocess termination on abnormal
  shutdown, and OS-level sandbox constraints still require separate
  verification. The read-only CLI flags are defense-in-depth, not
  a complete filesystem isolation guarantee. Remote adapters remain
  unregistered and public HTTPS remains explicitly disabled.

## Batch B2 continuation — external handoff guard and sequential QA

- `WorkspaceExternalClientVerification` now uses the same
  `WorkspaceAgentTurnRunner` as Workspace Chat, Codex Task planning,
  and other provider calls. The live external MCP handshake no longer
  bypasses the shared single-turn guard. The probe also refuses to
  start while a Codex verification, Workspace Chat or other Agent turn
  is active. This change does not start any MCP client on its own.
- A one-time, explicitly approved two-turn Codex stability probe was
  attempted on 2026-10-30. It **SKIPPED** before dispatch because
  the currently selected Provider was not Codex and its isolated
  Planning Host was disconnected. User Provider selection was
  preserved; no AI request, Workspace Task, Journal write or gameplay
  was executed. See `BATCH_B2_SEQUENTIAL_QA.md`.
- Temporary QA code was removed and
  `WorkspaceAgentProviderDiagnostics.cs` restored to SHA-256
  `b013b9c60df7be5bcb2b277b2df471417c93463d534989c09508b52eaeef39b0`.
  Unity compiled with no new Console errors and the active scene
  remained clean.
- Next: an opt-in, multi-turn stability run with the Codex Provider
  actively selected and its isolated Planning Host signed in.
  For external MCP, real agent automation still needs a provider-side
  runner implementing register/poll/claim/complete; server readiness
  alone is not a running AI agent. Do not report a live external model
  check or public Remote Access as completed.

## Managed MCP Runner — verified live local Codex handoff and Task

- On 2026-10-30 05:27:19 UTC a user-approved one-shot verification
  started the local MCP listener and Managed MCP Runner, registered a
  dedicated Codex runner credential, observed polling, and received
  an exact challenge reply through `workspace_agent_turn_claim` /
  `workspace_agent_turn_complete`. The client-side runner invoked
  its configured Codex CLI backend. `BATCH_C_MANAGED_LIVE_QA.md`
  reports **PASS**. Client transport/correlation were verified;
  cryptographic model identity attestation was not provided.
- On 2026-10-30 05:30:39 UTC a second one-shot authorized read-only
  **Workspace Test Task** successfully completed through the same
  External Agent (MCP) Provider and Managed Codex runner:
  `6ffd090743bd4a5e9ae4a23811f25e5d`.
  `BATCH_C_MANAGED_TASK_E2E_QA.md` reports **PASS** with the
  canonical `WorkspaceTaskStore.Read` hash-chain validation,
  `Completed` Task state, 9 journal events, one passed verification,
  4 evidence references, and External MCP Provider correlation.
  The Task appears in the existing Task History. No gameplay occurred.
- The QA-created listener and managed process were stopped after
  reporting. The temporary client credential was subject to the
  existing managed-runner revocation/cleanup. Neither QA opened
  Remote Access or replayed any turn. Both checks reported no
  outstanding local claim marker before cleanup.
- Temporary QA classes were removed. The diagnostics file returned to
  SHA-256 `b013b9c60df7be5bcb2b277b2df471417c93463d534989c09508b52eaeef39b0`.
  Unity 6000.3.10f1 compiled without new Console errors, and
  `Assets/_Root/Game/Precent/present.unity` remained clean.
- Previously completed: `BATCH_C_RUNNER_RECOVERY_QA.md` reports
  **PASS 6/6** for syntax, startup help and manual crash-marker recovery;
  `BATCH_C_MANAGED_POLL_QA.md` confirms registered/polling client
  transport. Production runner stores a durable claim-attempt marker
  before claiming, blocks restart on uncertain work, and requires an
  explicit operator acknowledgement after reviewing the Task.
- Remaining: independently verify the Claude CLI adapter; add
  resilience tests across process crashes and Unity domain reloads;
  review Codex/Claude CLI option compatibility for installed versions.
  Local MCP proof is NOT public tunnel readiness. Do not enable ngrok,
  Cloudflare Tunnel or custom HTTPS without a verified remote
  authentication and authorization gateway and security gates.

## Batch C1 continuation — shared local Agent CLI settings (2026-10-30)

- Agent > Manage Providers now includes a **Local Agent CLI Configuration** area. Codex continues using its original runtime setup, and the Claude native CLI has a single executable selection, native-path autodetection, and a no-model preflight from the Agent UI.
- Claude CLI is an available **backend for External Agent (MCP)**, not a registered Claude Direct Provider. The Provider selector, shared Turn Runner, Task Coordinator, Journal, knowledge and MCP security remain unchanged.
- MCP Setup keeps the Agent CLI backend selection and the Python MCP runner configuration plus Start/Stop/recovery. It displays the effective native CLI executable as read-only and links to the Agent CLI setup rather than maintaining a second editable CLI path.
- `WorkspaceAgentCliProfiles` centralizes runtime CLI path lookup. It preserves existing saved Claude runner executable preferences as a fallback and honors the existing Codex Setup executable without overwriting it. A manual Claude selection is stored in the Agent CLI profile; resetting to automatic discovery also clears the old runner override. No automatic installs, auth flows, model calls, task execution or remote publication are triggered by viewing the settings.
- Unity Editor source smoke: `[Batch C1 Shared CLI QA] PASS` on shared CLI lookup, effective runner binding, Manager UI construction, and unchanged Provider/MCP state; no AI turn. It is not a human pointer/keyboard test or live Claude verification.
- The temporary read-only QA harness was removed. The production `WorkspaceAgentCliProfiles.cs` was restored byte-for-byte to its pre-QA source. Unity 6000.3.10f1 recompiled, scene `present.unity` remained clean.
- Existing local Claude CLI preflight is **NOT PASS** because no native `claude` executable was found through the saved path, inherited PATH or default per-user native launcher. Actual Claude CLI version/authentication remain unverified; Batch C2 must not proceed until the preflight passes.

## Agent UI Phase 1 — human-facing selection cleanup (2026-10-30)

- Reorganized the Agent landing page around **Current Agent**, **Available Agents**, and an independent **Shared MCP Server** integration; preserved Codex's historical Planning Host, legacy interactive controls, model/effort UI, and diagnostics inside a collapsed **Advanced Codex runtimes & troubleshooting** section.
- Human-facing choices are **Codex Direct**, **Claude CLI (via MCP)**, and **External MCP Client**. These are UI selection profiles, not three backend `IWorkspaceAgentProvider` registrations. Only `codex` and `external-mcp` remain registered. Selecting Claude sets the existing managed CLI backend to `claude` and the provider to `external-mcp`; it does **not** start MCP, poll, infer, submit a Task, or grant permissions.
- `WorkspaceAgentSettings.UiAgentChoice` is persisted separately from `ProviderId`. Existing installations fall back to Codex or External MCP display based on their current Provider. Claude display requires an explicitly saved Claude UI choice plus matching managed CLI backend. Provider/Task/Journal and client credentials are not migrated.
- **Setup/Diagnostics** follow the selected choice: Codex's original Setup or collapsed advanced diagnostics; Claude's shared CLI path/preflight under Agent Manage; External client setup under MCP. The MCP Server remains usable regardless of selected Agent.
- Provider selection is blocked during active turns and the Managed MCP Runner/preflight. Existing unknown-outcome and no-auto-replay policies remain unchanged.
- Read-only Editor UI smoke: `[Agent UI Phase 1 QA] PASS` for all three choice cards, Claude setup/preflight visibility, and unchanged Provider/MCP on opening UI. No model or Task turn occurred.
- Temporary UI QA hook was removed. After compilation, Unity 6000.3.10f1 reported `compiling=false` and scene `Assets/_Root/Game/Precent/present.unity` clean; captured Console shows no new C# errors since Phase 1 edits.
- Remaining acceptance: real EditorWindow mouse/keyboard/navigation testing, narrow-width visual and glyph inspection, and any full provider-switch scenario QA. A source/UI smoke PASS is not a human interaction certification.

## Guided Agent Setup consistency (2026-10-30)

- Codex's existing `WorkspaceAgentSetupView` remains the visual benchmark: header/back, provider identity, installation, 4-step setup progress, connection actions and status, using `ua-agent-onboarding`, `ua-agent-onboarding-card`, `ua-agent-setup-actions`, and related typography.
- The new `WorkspaceExternalAgentSetupView` renders the same layout for **Claude CLI** and **External MCP Client**. Claude shows its native executable selection/auto-detection, official installation guide, explicit read-only preflight, MCP and runner state, and confirmed start/stop actions. External shows MCP client prerequisites, the existing server/client registration location and observed poll/executor state.
- `WorkspaceAgentPage` routes all Provider Setup buttons to one guided flow; the external setup screen is separate from the technical MCP Setup. The shared MCP Server remains an independent integration and is not renamed or duplicated.
- `WorkspaceAgentProviderManager` no longer renders an inline Claude setup foldout. The Agent choice list is only a selector and entry into the uniform guided Setup views.
- Setup opening must not switch the selected provider, start a runner, authenticate, issue AI turns, change Task history or publish Remote Access. The exact Codex controller and original settings remain untouched.
- Read-only Unity UI smoke: `[Agent Setup Unified QA] PASS: Claude guided=True, External guided=True, settings/MCP unchanged=True; no model or Workspace Task.`
- After removing the temporary smoke hook, project state shows Unity 6000.3.10f1 in Edit Mode, not compiling, with the active scene clean; captured Console contains no new C# errors or warnings from this batch.
- Still pending human verification: exact visual spacing, dock widths, keyboard focus, buttons/dialogs and actual runner/sign-in integration. The prior Claude native executable preflight remains unverified/NOT PASS until a supported binary is configured and the user initiates it.

## Batch 1–2 — Shared Active Agent + MCP connections UI (2026-10-30)

- Scope: one Active Agent per Workspace; **no module-level Provider override**. UI choices: local Codex, local Claude CLI, and external MCP Agent. The backend registry still only has `codex` and `external-mcp`; the Claude display choice maps to the existing Managed Runner and external-MCP adapter. No new model/provider has been registered.
- `WorkspaceAgentUiState` provides a read-only presentation snapshot with Agent name, Local/External mode, transport, and truthful connection state. In particular an external client poll is reported as **polling · model unverified**, not proof of live model success.
- Agent picker now groups LOCAL AGENTS and EXTERNAL AGENTS. The Current Agent card and Chat/Task status surfaces use the same UI snapshot. Chat preparation and Task confirmation compare the full UI Agent selection as well as backend provider identity, since Claude and generic External MCP share `external-mcp`.
- `WorkspaceConnectionsPage` presents MCP Server, authorized clients, Tools & Permissions and Remote Access status in its primary surface. Existing port, credentials, legacy compatibility, synthetic diagnostics, managed transport recovery, remote adapters and tool inventory remain in collapsed Advanced. No previously saved MCP credentials or settings were changed.
- MCP Server is tool access, not an AI. Tool clients need allowed Unity tools; Agent Executor clients additionally require turn permission, explicit executor selection, registration and polling. The existing `workspace_agent_turn_*` tools are a Workspace-specific executor protocol carried over MCP, not a guarantee that all MCP hosts can independently service Workspace-originated tasks.
- Removed the duplicate CLI **backend selection dropdown** from MCP Setup. Native AI CLI configuration remains in Agent Setup. MCP Advanced keeps Python transport configuration and explicitly-confirmed compatibility/recovery controls, retaining historical runner operation.
- No changes to Core provider contract, Task Coordinator, Journal, tool authorizations, server wire protocol, version support, bearer secrets, remote adapters or the ability to stop/revoke/recover an existing runner. Remote remains disabled.
- Read-only UI smoke: `[Active Agent MCP UI QA] PASS` for Local/External grouping, MCP sections, advanced controls, no duplicate CLI dropdown, valid current Agent snapshot and unchanged Provider/backend/executor/MCP listener. No model, Task or server action was performed. One-shot QA was rolled back to the original production source.
- Unity 6000.3.10f1 returned to Edit Mode and not compiling. Captured Console has no newly introduced C# errors/warnings since the Batch 1–2 changes.
- Important limits: native EditorWindow pointer/visual QA and real Agent-switch E2E were not exercised. Claude's earlier native CLI preflight remains unverified/NOT PASS. MCP protocol is still the project's prior 2025 implementation; 2026 compatibility, remote OAuth/security gateway and cross-provider live E2E belong to later approved batches.

## Batch 3 continuation — Local Claude preflight safety (2026-10-30)

- Kept the existing Codex Direct App Server, Agent Provider registry, shared Task Coordinator/Journal, MCP protocol and all preference keys unchanged.
- Claude preflight PASS is now valid **only for the same effective Claude executable and Python transport configuration that was checked**. `WorkspaceManagedMcpAgentRunner.ClaudePreflightPassed` is the single readiness property used by the Claude Setup and guarded local runner start. Changing executable/Python invalidates the old PASS until a new no-model preflight. If configuration changes during the check, the final result is explicitly rejected.
- Claude runner start additionally requires **Claude** to be the selected UI Active Agent. The legacy Managed Codex runner path remains available via Advanced compatibility.
- Python executable can now be configured in **Agent > Claude > Setup** (delayed save) rather than requiring navigation into MCP Advanced. Changes are blocked while a local runner or its preflight is active; previous EditorPrefs values are reused.
- One-shot, no-model reflection QA produced `[Batch 3 preflight QA] PASS: matching config=True, stale PASS rejected=True, original state/preferences restored=True, Claude native CLI detected=False; no AI turn, no Task, no credential changes.` Simulated PASS was restored to the original in-memory preflight state; it was **not** a real Claude CLI authentication/model verification.
- Temporary QA file was rolled back/removed; the Unity Editor remains Edit Mode, `compiling=false`, scene clean and the captured Console has no new compiler errors/warnings from this batch.
- Blocking issue: Unity Editor process does not currently detect a native `claude` executable; user must install or select it and run the local preflight. Do **not** mark Claude as verified or attempt a live model/Workspace Task until explicit approval. Native Codex live Chat/Task has prior documented tests but was not re-run in this batch.
- Remaining: human EditorWindow visual/click QA, installed Claude preflight and opt-in real read-only Chat/Task integration; automated recovery of uncertain turns is intentionally unsupported.

## Provider-neutral Chat/Task standardization — Codex baseline (2026-10-30)

- Scope approved: verify Codex as the reference Provider and remove unnecessary Codex dependencies from shared Chat/Task surfaces, without creating different Providers for modules. Claude live checks stay paused.
- Introduced optional Editor-bound `IWorkspaceAgentReadOnlyChat` and `IWorkspaceAgentModelCatalog` capabilities in `WorkspaceAgentProviderCapabilities.cs`. The Core `IWorkspaceAgentProvider` contract and host Registry remain unchanged; backends opt in when the semantics are supported.
- The `WorkspaceCodexAgentProvider` adapter now owns the **existing** isolated Codex read-only inquiry path and its planning-host model/effort catalog. It still owns Codex's normal Task turns.
- `WorkspaceChatProviderGateway` now routes through a provider-owned optional read-only Chat capability or the normal `IWorkspaceAgentProvider.RunTurnAsync` path, both guarded by the existing shared `WorkspaceAgentTurnRunner`. One normal result/correlation check remains enforced; no retry and no separate Chat engine.
- `WorkspaceChatController`, `WorkspaceTaskComposer` and `WorkspaceTaskDashboard` now use advertised Provider features/catalog for model and reasoning controls/validation instead of calling Codex model lists directly. External MCP models remain owned by their external runtime.
- Unity Console smoke: `[Multi Provider regression QA] PASS (11 checks)` with two mock Agents (direct optional inquiry + normal inbound Agent turn), including catalog, invalid model/effort, cancellation, correlation, shared turn guard and unchanged Provider/backend/executor/listener state. All test turns were synthetic and did not call a model.
- The temporary `WorkspaceMultiProviderRegressionTemporaryQA.cs` hook was rolled back and removed. Unity 6000.3.10f1 returned to `compiling=false`, `playing=false`, scene clean; no new compiler errors/warnings seen.
- The optional real Codex live challenge was **not initiated**: the current user choice was `claude` and the Codex Planning Host reported `Ready=False`, `SignedIn=False`. Do not automatically change Active Agent or initiate sign-in. Previous persisted Codex E2E Task proofs remain historical, not current-session validation.
- Next: select Codex in Agent and connect/sign in the isolated Planning Host if live Codex validation is desired. Then run a single explicitly authorized read-only challenge and review Task Journal separately. Claude native CLI verification remains on hold.

## MCP 2026 + local transport security completion (2026-10-30)

- `PlaytesterConnection` remains a loopback-only shared MCP server on `127.0.0.1` with its existing per-client token registry and the 2025 handshake implementations preserved. Added modern `2026-07-28` stateless request support on the same `/mcp` POST endpoint. `WorkspaceMcpProtocol2026` validates required per-request protocol metadata and matching `Mcp-Method`/`Mcp-Name` HTTP headers, returning HTTP 400 on header mismatch. Modern `server/discover` advertises 2026 capabilities, modern responses include `resultType=complete` and server metadata. Tool lists are per-client and non-cacheable across authorization contexts.
- Origin validation now precedes token authentication. Unsupported MCP protocol version returns a supported-version error. Earlier clients still use `initialize`; no registered client tokens or credentials were reset.
- `WorkspaceMcpClientRegistry` permits an explicit **no executor selected** state; disabling the legacy credential or revoking the selected executor leaves Agent turns unavailable rather than silently activating the broad legacy executor. Tool-only clients do not gain Agent-turn permission. `WorkspaceExternalAgentTurnBroker.Begin` rechecks selected/authorized/recently polling executor at handoff; no task is assigned solely because the MCP server listens.
- MCP connection diagnostics now test both eras through local HTTP and no longer create a fake Agent turn during connection checks. Distinct `WorkspaceExternalClientVerification` remains the opt-in real Agent-executor round-trip. MCP connection success is **not proof of AI model identity**.
- UI `MCP Connections` reports supported versions, server/clients/permissions, explicit selected executor with a clear selection action, technical settings in Advanced, and Remote Access blocked until a verified authenticated gateway is installed. Responsive style for narrow window and long text is scoped to `ua-mcp-page`.
- QA: `[MCP dual-era QA] PASS 8 checks` using synthetic protocol requests (modern valid/mismatched headers, 2025 initialize, unchanged runtime preferences). `[MCP HTTP QA] PASS · checks=19; local listener restored=True` using real local HTTP calls and read-only tools. `[MCP final UI QA] PASS` verifying main sections, clear-executor action and no permission changes. Temporary QA scripts were rolled back; Unity editor was Edit Mode, scene clean, and no new C# errors after the last fix. The transient missing `System.Linq` import in MCP UI was corrected.
- **Not complete:** production Remote MCP access remains unavailable. No OAuth 2.1 resource-server gateway, public HTTPS URL or cross-provider end-to-end remote client has been deployed or verified. Existing `WorkspaceMcpRemoteAccess.CanStart` intentionally denies start. Do not treat a tunnel alone as sufficient authorization. Claude live model and Codex Chat regression are separate, still paused/known issues.

## Current MCP implementation — modern-only reset (2026-10-30, supersedes dual-era section above)

This section is the current source of truth, replacing the earlier 2025+2026 compatibility notes:
- Legacy token migration and fallback, 2025 initialize handshake and `playtester_*` MCP commands are retired.
- Local-only MCP 2026-07-28 uses per-client v2 credentials and a provider-independent set of Workspace info/Agent Executor tools.
- The MCP tab no longer configures Claude's native runtime or a Managed Runner. Claude is still implemented as an Agent choice whose *internal* local runner currently uses MCP; replacing this with a provider-native adapter is separate, **not yet done**.
- Local 2026 HTTP smoke: 10 checks PASS. Test restored original listener and client count; no Task/model turns were sent.
- Python runner client source now uses `server/discover`, `Mcp-Method`/`Mcp-Name`, and per-request client metadata. No live provider E2E verification.
- See `MCP_2026_LOCAL_QA.md` for current scope, limitations and acceptance evidence.
