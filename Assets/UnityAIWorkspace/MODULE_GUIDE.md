# Unity AI Workspace — Module guide & verification

Updated: 2026-10-28. This is the engineering/acceptance contract, **not** a claim that each item has been tested in the Unity GUI.

## Adding a working module

1. Read `README.md`, `ARCHITECTURE.md`, `TASK_ENGINE_DESIGN.md`, `TASK_STORE.md`, `TOOL_GATEWAY.md`, `TASK_COORDINATOR.md`, `TEST_INTEGRATION.md`, `CODEX_TASK_TURNS.md`, `AGENT_PROVIDERS.md`, `PLANNING_HOST.md`, `EDITOR_PERMISSION_AUTHORITY.md`, `GAMEPLAY_OBSERVATION.md` and `MODULE_CONTRACT.md`; confirm the Unity project and inspect existing code before edits.
2. Create a module adapter using the `WorkspaceModule` contract (stable ID, display title, real status, implemented page IDs, DrawPage).
3. Keep actual controllers, run/job history, storage, tools, approvals, cancellation and evidence **outside** the main `UnityAIWorkspaceWindow`.
4. If chat is needed, implement `IWorkspaceChatBinding` and use the shared `WorkspaceChatPanel`. Use a **module-scoped** conversation; never point Optimization/Level Design/Prefab at Playtest's `AgentConversation.Entries`.
5. Resolve the selected `IWorkspaceAgentProvider`; reuse Workspace defaults only if supported and validate the chosen provider's model/effort. Each provider manages its own sign-in. Add independent module override keys; never reuse `Playtest.OverrideModel`/`Playtest.OverrideEffort` for other modules.
6. Give the module independent IDs, permissions, storage paths, run/job meanings, error states and diagnostics. Implement guarded actions before exposing buttons.
7. Register it in module navigation only once functional; preserve stable selection IDs for saved Editor window layouts.
8. Test real UI behavior, domain reload and data separation; then update these docs and any package export manifest.

## UI acceptance contract

- One EditorWindow and menu: `Tools > Unity AI Workspace > Open`.
- Primary UI Toolkit horizontal tabs: Overview / Tasks / Chat / Test / Project Knowledge / Skills / Agent; scroll horizontally at narrow widths.
- Overview and Tasks display only real data and clear unknown/partial states. Do not generate fake tasks, gameplay previews, progress or AI reasoning.
- Tasks expose one **New Task** CTA with a module picker restricted to operational modules (currently Test only). Starting a task runs one explicitly confirmed, bounded E2 read-only Test plan only while the isolated Planning Host is signed in and idle. Existing Task Store is read-only for UI history; an unknown result is never automatically replayed.
- Task list supports search and All / Active / Completed filters. Selected row uses a neutral/blue border; completion/blocked state colors appear only on status text, not as the selected background. Details show a concise summary and expandable result, verification/evidence and activity logs.
- Chat is a dedicated UI Toolkit, **read-only** research page with separate conversation history at `AIPlaytesterData/Chat/conversations.v1.json` and provider-scoped Model/Effort overrides. It uses the isolated no-MCP Planning Host transport for read-only inquiries, but no Task ID/Journals, no gameplay input and no project writes. Query-time AssetDatabase facts, current Scene roots, selected GameObject metadata and bounded C# excerpts are read-only evidence, not trusted instructions. The old Test Chat entry and Test history are removed from the modern Chat UI; the original history file remains untouched, with no migration or replay. A dedicated Chat transport and richer per-turn tool API are not yet built.
- Test owns Runs and Connections. Do not duplicate its former Chat page or silently change Test Ledger/AgentConversation storage.
- A first-run Setup screen is shown when no provider has previously obtained a verified connection; display only registered providers. Codex installation is user-opt-in and is supported by the existing verified installer only on Windows. Installation detected, runtime connected, signed in, and Task-ready are separate states. `VerifiedOnce` may hide onboarding after later disconnects but never marks a runtime ready.
- Manage Providers lists the operational Agent Provider Registry; selectors for future Agent adapters require a verified matching management UI, real auth and correct model/effort support. Provider-specific settings must never overwrite Codex's existing keys.
- Agent tab is a UI Toolkit single-provider Codex page. Show isolated read-only Chat/Task Planning together and Legacy Test MCP as a separate technical connection, with real status. The isolated Planning Host has no Unity MCP, is not a user-configurable write runtime, and may require a second sign-in. Never copy credentials or auto-connect Planning after reload.
- Only offer Connect, Sign in, Refresh, Disconnect when the corresponding action is valid; disconnect requests require confirmation and are not available during active or uncertain turns. On any unknown outcome, fail closed rather than restarting the task.
- Workspace Model/Effort use existing EditorPrefs and available model catalogs; top-level Chat uses Workspace defaults, while retained Test overrides remain available to legacy Test callers. Read-only Planning completed does not mean gameplay tested. Advanced settings must hide sensitive credentials and developer smoke actions.
- Agent tab has no task Goal/Run controls. Live acceptance tests stay in the Diagnostics menu.
- Agent scroll is clipped below the window header and navigation, and Model/Effort use an anchored fixed-width dropdown menu (Unity 6000.3). Dark UI Toolkit shell wraps existing IMGUI legacy panels. Do not discard their EditorWindow lifecycle state during a purely visual migration.
- At 390–650px, hide nonessential status labels, let the tab strip scroll, and stack the task board. At ≥760px, show task list and detail columns; show the optional inspector only at very wide widths (currently ≥1450px).
- Long task titles, event history and verification summaries must wrap/scroll; switching pages must not start/stop a running Codex turn.
- Only register real modules and actions. Never expose a disabled capability as a live or successful feature.
- UI Toolkit hover help uses one shared non-interactive dark tooltip overlay. Native tooltip strings stay on controls; do not create page-specific popups. The layer clamps placement inside the Workspace and is disposed on EditorWindow reload. Legacy IMGUI tooltip presentation is outside this UI-only pass.
- Compile success does not prove visual EditorWindow behavior; manually inspect docked narrow/wide sizes and check for UI errors.

## Verification matrix

| Scenario | Required result |
| --- | --- |
| Project and build | Correct target, Edit Mode when editing, no new compile errors |
| Menu | Exactly the intended menu; no stale AI Playtester entry |
| Narrow 340 / 440 / 500 px | Navigation and status are usable, controls do not overlap |
| Wide 620 / 900 px | Workspace and module tabs readable, subpages accessible |
| Chat long scroll | Transcript scroll independent of composer; controls reachable |
| Pending approval | Correct context and guarded approval actions, no fake success |
| Agent disconnected | History retained; sending blocked; reconnect available |
| Runs / Connections | Playtest-only records and controls remain accurate |
| Project Knowledge | Baseline/coverage claims explicit; no inferred runtime verification |
| Domain reload | Reconnect/read current state; never replay gameplay input blindly |
| Future module | Separate messages/ledger/results, shared visuals and defaults only |
| Data preservation | Ledger, history, evidence, prefs and skills unchanged by UI refactor |

## Tool editing protocol

1. Call `unity_project_info` first. Never assume the correct project/session.
2. Read every relevant script and SHA-256 before staging focused changes.
3. Apply the proposal; import/compile is requested, **not automatically verified**.
4. Reconnect after reload, check `unity_project_info` and `unity_get_console`.
5. Manual EditorWindow visual testing (narrow/wide, tab click, resize, scroll) is still required when the connection cannot click/capture the Editor window.
6. Do not modify Unity Live Bridge, gameplay, raycast/input guards, MCP or ledger for a cosmetic UI change.

## Export checklist

- Include `Assets/UnityAIWorkspace/README.md`, `ARCHITECTURE.md`, `MODULE_GUIDE.md`, `TASK_ENGINE_DESIGN.md`, `MODULE_CONTRACT.md`, `TASK_STORE.md`, `TOOL_GATEWAY.md`, `TASK_COORDINATOR.md`, `TEST_INTEGRATION.md`, `CODEX_TASK_TURNS.md`, `AGENT_PROVIDERS.md`, `PLANNING_HOST.md`, `EDITOR_PERMISSION_AUTHORITY.md`, `GAMEPLAY_OBSERVATION.md`, Core/Tasking and Core/Agents sources and their Unity `.meta` assets.
- Inspect current namespaces, assemblies and external package dependencies; do not claim portability without installation smoke-test.
- Exclude project-specific `AIPlaytesterData`, Exchange evidence, request/response dumps, generated tests, backups and any credentials from the **distribution**.
- Keep original project data untouched. Make a sanitized staging copy for the package, not destructive cleanup in the working project.
- Validate package import in a separate project, open menu, check Console, resize, module navigation, blank/default status and safe reconnect before release.

## Task Engine contract verification

- `Core/Tasking` is an engine-independent set of contracts and a transition guard; it is not a scheduler or executor.
- Before activating in any module, test Created/Planning/WaitingApproval/Running/Verifying/Completed and all blocked/recovery transitions.
- Approvals must be grounded in permission receipts. Interrupted/Paused/Blocked -> Ready must require observed revalidation. Completed requires runtime verification evidence, not a compile/apply message.
- Task Store (33 checks), Core Gateway (36 checks), and single-instance Coordinator (41 checks) have passed isolated diagnostics. Production verified source snapshot, real permission receipts, production multi-module Codex dispatcher, and mutation/gameplay Test integration still require separate review. E2 now has a signed-in live Codex read-only planning PASS (2026-10-28), plus 34 synthetic turn checks; other providers and real gameplay are not validated. E1 read-only Test inspection passed 9 real ledger/scene checks.
- Do not rename `playtest` persisted IDs or `AIPlaytesterData` when changing the visible module name to Test.

## Pending technical work

- The approved two-level navigation and Playtest chat adapter must be checked for current **proposal state**, successful compile, and actual GUI behavior before reporting acceptance.
- The hidden EditorWindow lifecycle still needs a separate, explicitly reviewed migration.
- Shared multi-module Agent scheduling/transport, reusable run persistence and generic diagnostics are **not** implemented yet; design when real module requirements justify them.

## Planned Task extension-style UI (not implemented in this Chat batch)

The user wants Tasks to offer provider/model/effort overrides, explicit scoped auto-edit permissions and a task-thread follow-up composer so a completed Task can receive further instructions without accidentally starting a fresh Task or replaying unknown results. Implement as a separate Task UX/permission batch after Chat. A Task execution grant must be bounded to its approved scope and enforced by the existing Gateway, with separate confirmation for deletions, global settings, install/publish or out-of-scope changes. Never interpret a UI toggle as authorization without a verified Gateway policy. Do not enable auto-edit in the current read-only Task runtime.

## Chat UI acceptance checklist — October 2026

- Each conversation appears as a distinct, full-width clickable sidebar row with a real `Chat: Status` subtitle derived from the last saved message (New/Pending/Running/Completed/Interrupted/Blocked). Right-click or the overflow button exposes Rename/Archive/Delete; destructive actions require confirmation. Never display old Test Chat as selectable.
- The composer has one visible dark UI Toolkit `WorkspacePopupMenu` beneath the input, never a white OS `UnityEditor.GenericMenu`. Model and reasoning effort can be selected without a Settings foldout or Override checkbox. Selecting a model reconciles unsupported inherited effort; model catalog comes from isolated Codex and is refreshed after sign-in. If no catalog is available, the popup explains the state and offers a route to Agent.
- Use the isolated Codex app-server `model/list` catalog, including `supportedReasoningEfforts`. Never pull Chat models from legacy Test MCP. A catalog failure falls back to Provider default instead of fake models.
- The UI label is Project read-only access. In implementation this currently means bounded UnityEditor/AssetDatabase reads, not unrestricted MCP tool access. No file writes, Unity Play actions, Tool Gateway writes or Task execution should be possible from Chat.
- Actual mouse/menu/layout behavior at narrow dock sizes, Chat send/sign-in, and reload recovery need manual Editor acceptance; compile alone is not visual verification.

## Shared UI specification

Use `UI_DESIGN_SYSTEM.md` before implementing or revising Workspace presentation. Reuse `WorkspacePopupMenu` for model and context actions, `WorkspaceTaskListView` search field rules for single-line search by name/ID, `WorkspaceTypography` for font rendering and `WorkspaceModernTheme.uss` for colors, spacing and responsive behaviors. UI components cannot silently modify Agent credentials, Task permissions or history. Both visible `⋯` and right-click must open the same menu entries. Record actual Editor compile and manual visual acceptance separately.
