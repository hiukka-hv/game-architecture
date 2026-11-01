# Unity AI Workspace

**Recovery safety:** Task now supports explicitly reviewing and acknowledging an unresolved mutation outcome with a saved note and readback evidence. This is not a verified write, rollback or automatic retry. Native Write/Apply remains unavailable. See `Documentation/EXECUTION_PLATFORM_PLAN.md`.

**Separate mutation reviews:** Prepared text proposals can now be converted into a distinct immutable Task plan with an action-level pending approval, after revalidating the original receipt and source hashes. This is review-only; no write-capable Agent Tool or Apply action exists. See `Documentation/EXECUTION_PLATFORM_PLAN.md`.

**Text change proposals:** The Agent can prepare bounded file-change suggestions outside Unity `Assets`, show diffs in Task and perform read-only preflight. This is not file editing; project writes remain disabled pending a separately reviewed commit transaction. See `Documentation/EXECUTION_PLATFORM_PLAN.md`.

**Execution Platform v2:** Capability Registry and scoped mutation preview/preflight contracts are implemented, but project writes remain disabled until journaled approval, backup and commit verification are wired. Implementation status: `Documentation/EXECUTION_PLATFORM_PLAN.md`.

## Implementation refactor status (2026-10-31)

- GUID-preserving relocation: **completed**, 80 files validated.
- Editor namespace normalization: **completed**, 81 C# source files normalized.
- Persistence paths and session IDs: preserved.
- External source audit: 2,090 C# files checked; zero direct legacy namespace/old Editor path references.
- Unity compilation: idle, no newly captured C# errors after the migrations.
- Remaining: functional Chat/Task verification, finer API responsibility extraction, Unity Skills integration, Tool Gateway expansion and optional assembly boundaries. Do not confuse source organization with verified execution capability.

See `Documentation/IMPLEMENTATION_REFACTOR.md` and `Documentation/STRUCTURE_AND_PATHS.md`.

Unity Editor extension with **one workspace window** and reusable module UI.

Open: **Tools > Unity AI Workspace > Open**.

**UI design system:** `UI_DESIGN_SYSTEM.md` is the shared specification for Tasks, Chat, Agent and future modules. It documents reusable dark popups (`WorkspacePopupMenu`), Task-style search with long-ID clipping, status colors, model/effort override UX, responsive bounds and acceptance tests. Review it before adding or changing any Workspace UI.

## Navigation and task workspace

- **Primary tabs:** Overview, Tasks, Chat, Test, Project Knowledge, Skills, Agent. The header shows real Agent, Planning Host and MCP status. Narrow Editor windows scroll the tab strip and reduce secondary status labels.
- **Overview:** current Unity project, Codex status, partial asset-index coverage, Shared Skill counts and saved Task Store history.
- **Tasks:** Task Workbench with `@Tester` / `@Designer` / `@Developer` Role selection, direct Tasks Model/Effort overrides, explicit read-only permissions and a journal-backed Activity panel. The runnable executor is currently **Test read-only planning only**, and selected Model/Effort is passed to that Codex planning turn. Designer/Developer executors, automatic multi-role resolver, Auto-edit and Task follow-up threads **are not yet available**. Focus in Unity can ping a validated Project context asset without changing or loading a Scene. The history, verification and full journal remain accessible. See `TASK_WORKBENCH_DESIGN.md`.
- **Chat:** dedicated UI Toolkit read-only project research. Sidebar conversations show real `Chat: New / Pending / Running / Completed / Interrupted / Blocked` status under each title; right-click and overflow open the **same dark UI Toolkit popup** for Rename/Archive/Delete. Search follows Task List's single-line ID-safe field. Composer provides one **dark Workspace popup** for model/effort below the input; selecting a custom value implicitly overrides Agent defaults. When model discovery is unavailable, the menu offers an explicit Agent connection path instead of fake choices. Independent storage and bounded Unity project evidence remain unchanged. It uses the **isolated read-only Codex transport** for inquiry turns; it creates no Tasks and never calls the legacy Playtest MCP sender. The host is shared with Task Planning (so simultaneous turns are not supported), while Chat conversation IDs/history and prompts are separate. This is an initial read-only research implementation, not a full interactive tool-using coding agent.
- **Test:** provides the module's Runs and Connections pages. Its former Chat page moved to the Workspace Chat tab. Only Test is registered today (stable ID `playtest`).
- **Project Knowledge:** approved UI Toolkit page with Overview, Explorer, Understanding and Changes. A complete persisted asset inventory tracks GUID/path/dependency hash and incremental changes; the separate source-structure index remains bounded and is refreshed before Test Planning. Auto Sync is on by default; Sync Now and Analyze Structure are available. Explorer also supports opt-in Codex **Analyze with AI** for a selected asset; interpretations are persisted by GUID/hash as unverified hypotheses and become stale when the source changes. Gameplay correctness still requires runtime evidence. See `PROJECT_KNOWLEDGE_DESIGN.md`.
- **Skills:** shared/module bindings and installed/catalog Skill management; one Skill may be assigned to multiple permitted modules.
- **Agent:** One Codex Provider UI Toolkit page with isolated Read-only Chat / Task Planning and a separate Legacy Test MCP connection; each capability displays actual readiness. Task/Goal controls stay in Tasks; smoke tests stay under Diagnostics.
- Optimization, Design, Level Design and Prefab must not appear as working modules until implemented. Module entry points should navigate to the common Task workspace, not fork its lifecycle.

**Task research Tools (2026-10-31):** A reviewed Task may now discover assets, read bounded C# excerpts, search source, inspect dependencies/prefabs and read selected Skill references. These operations are read-only, journaled and scope-controlled; no Unity asset mutation is granted. See `ARCHITECTURE.md`.

**Chat / Task isolation:** Workspace Chat and Task Planning use the same **restricted transport**, but separate Chat history and Task journals, separate inquiry/task prompts, and separate UI configuration; no Chat turn creates a Task record. Legacy Test MCP remains a different process and different saved history. Chat uses read-only Unity Editor APIs to collect bounded AssetDatabase metadata, current Scene roots, selected GameObject components and relevant script excerpts. The isolated Codex transport has no Test MCP and no project-write tool. The model cannot invoke arbitrary Unity tools in a follow-up turn. This does not prove an OS-level sandbox. Chat does not yet have a dedicated provider-neutral transport, arbitrary read-only tool execution, or live streaming UI. It displays completed replies and running state. Old `AIPlaytesterData/conversation.json` is unchanged as a compatibility backup but is **not accessible from the modern Chat UI**. New Chat records live in `AIPlaytesterData/Chat/conversations.v1.json` with backup and no automatic replay of uncertain turns.

**Hover details:** All UI Toolkit controls with `VisualElement.tooltip` use one dark `WorkspaceTooltipLayer` mounted in the Workspace root. The layer intercepts `TooltipEvent` before Unity's native OS popup, waits briefly, positions within the EditorWindow bounds, and never captures pointer input. Continue declaring concise tooltips on controls rather than spawning tooltip windows per module. Legacy IMGUI content has a separate native tooltip renderer and is not restyled by the UI Toolkit overlay.

**Agent UI architecture:** `WorkspaceAgentPage` is a presenter/view using `WorkspaceAgentWindow` as the existing runtime-action controller; it does not own Codex authentication, Task Store, chat history or permissions. Provider status distinguishes Tasks and Test readiness. Connect/Sign-in/check/disconnect are contextual, and potentially destructive disconnects require confirmation and are disabled while busy. The Codex planning and Test Chat profiles retain separate credentials and connection lifecycles; login is NOT unified. Model/effort defaults preserve old EditorPrefs and are selectable only from available Codex catalog (or an explicit previously saved value). Modules continue to override defaults in their own settings. No new Agent Provider is registered. This UI-only change must not be interpreted as Task Execution or gameplay test support.

**Provider setup and future agent selection (UI):** `WorkspaceAgentProviderManager` reads operational entries from `WorkspaceAgentProviderHost.Available`. Today it lists **Codex only**; no fake Claude Code or Gemini options are shown. The Agent page offers a first-time `WorkspaceAgentSetupView` until a verified sign-in has been observed. Its local per-provider `VerifiedOnce` flag only decides whether to show onboarding again, **never** whether the runtime is currently Ready. Setup checks for an existing executable; if missing on Windows, the user must explicitly approve the existing official checksum-verified Codex installation. Chat and read-only Task Planning currently share one isolated Codex sign-in and cannot run simultaneously; neither starts a Task merely by connecting. `WorkspaceAgentSettings` keeps Codex's legacy Model/Effort keys, while future providers get independent keys. A second provider must implement and verify its own management/setup UI and transport before it becomes selectable. No credentials, tasks, gameplay or Skills are modified by this UI change.

**UI scope:** `UnityAIWorkspaceWindow` is a UI Toolkit shell. `WorkspaceTaskDashboard` hosts Overview and Tasks, `WorkspaceTaskListView` owns search/filter/selection, `WorkspaceTaskComposer` owns the common New Task form, `WorkspaceTaskDetailsView` shows the read-only journal summary and expandable evidence, `WorkspaceTaskHistory` validates stored journals, and `WorkspaceModernTheme.uss` styles the shell. Existing IMGUI module panels are hosted via `IMGUIContainer` until independently migrated. Task display titles are local EditorPrefs metadata; Task Store remains the authoritative lifecycle journal.

## Read before changing the tool

- [ARCHITECTURE.md](ARCHITECTURE.md): shared/module boundaries, data ownership, compatibility and migration rules.
- [MODULE_GUIDE.md](MODULE_GUIDE.md): adding a new module, UI requirements, test checklist and export checklist.
- [TASK_ENGINE_DESIGN.md](TASK_ENGINE_DESIGN.md): shared Task Engine workflow, states, permissions, recovery and implementation batches.
- [MODULE_CONTRACT.md](MODULE_CONTRACT.md): domain vs UI module contracts, how Test/Design/Dev should integrate.
- [TASK_STORE.md](TASK_STORE.md): Batch B storage schema, CAS, receipts, recovery limits and diagnostics.
- [TOOL_GATEWAY.md](TOOL_GATEWAY.md): Batch C registry, scoped permission gateway, diagnostics and known security boundaries.
- [TASK_COORDINATOR.md](TASK_COORDINATOR.md): Batch D shared queue/lifecycle, Editor adapters, recovery and verified limits.
- [TEST_INTEGRATION.md](TEST_INTEGRATION.md): Batch E1 first real read-only Test task, evidence, scope and limitations.
- [CODEX_TASK_TURNS.md](CODEX_TASK_TURNS.md): E2 Codex task-scoped thread/turn tracking, opt-in planning, cancellation and verification limits.
- [AGENT_PROVIDERS.md](AGENT_PROVIDERS.md): provider-neutral contracts, Codex adapter, future Agent onboarding and test criteria.

The legacy documentation referring to `Assets/AIPlaytester` and `Tools > AI Playtester` is obsolete.

## Data compatibility

The current Playtest implementation stores its **canonical** ledger in `AIPlaytesterData/ledger.json` at the project root (alongside `Assets`), and its conversation in `AIPlaytesterData/conversation.json`. The installed skill registry is also under `AIPlaytesterData/Skills`.

`Assets/UnityAIWorkspace/Exchange/state.json` is a published copy, not the ledger source of truth. Exchange may contain run output, user data and evidence. Do not delete or bundle those records indiscriminately.

The old `AIPlaytester` namespaces, EditorPrefs keys, and data directory names currently remain for compatibility. Do not rename them as a UI-only task.

## Status and export warning

The reusable module and chat visual contracts are integrated into the current Test UI. Core Tasking contracts, transition policy and an isolated Task Store v1 have been implemented and tested (33 diagnostic checks). **Batch C Core Gateway/Registry (36 mock checks) and Batch D Task Coordinator (41 mock checks) are implemented as isolated components. Editor has fail-closed context/Agent availability adapters, but a complete verified project baseline, mutation approval authority and production multi-module Agent dispatcher are still missing. E2 adds an opt-in task-scoped Codex planning adapter (26 turn-correlation checks) and a provider-neutral Core registry (14 mock provider checks). Unknown remote outcomes require reconnect rather than allowing overlapping turns. **One signed-in Codex planning turn passed read-only live verification on 2026-10-28; other providers and gameplay remain unverified.** Batch E1 adds one real **read-only** Test ledger/saved-scene task (9 integration checks PASS), not gameplay or AI execution.** The actual GUI must still be manually checked in the Unity Editor at multiple window sizes. An applied proposal or successful compile is not proof of working UI.

Docs inside this folder are intended to ship with the exported tool. **Project-specific AIPlaytesterData and Exchange evidence must be reviewed and excluded from a clean distributable package**; don't remove the working project's originals during cleanup.

Do not modify gameplay, input/raycast guards, Codex/MCP behavior, approval history or Unity Live Bridge as part of UI restructuring.

## Experimental Agent planning safety

The E2 Codex planning command is currently guarded by a strict MCP inventory preflight. E2 planning now uses **WorkspaceCodexPlanningHost**, a separate Codex process with its own CODEX_HOME, user sign-in, scratch working folder and restricted configuration (no MCP, shell command tool disabled, remote plugins/apps disabled). It still refuses to dispatch if the effective thread MCP inventory is not verified empty. The legacy Test Codex/MCP conversation remains separate. **A signed-in Codex Planning Host turn has since passed read-only live acceptance on 2026-10-28.** Manual-only diagnostics: `Verify Codex Planning Isolation` (8 checks), `Verify Codex Task Turn Tracking` (34 checks). See `CODEX_TASK_TURNS.md`.

## Separate Codex Planning Host (E2)

Open `Workspace > Agent`, click **Connect Planning**, then **Sign in** for this independent profile if needed. Planning Host data and sign-in are stored in the local user's app-data folder, not under Assets or the Unity project. It is **not** automatically launched at Editor startup. See `PLANNING_HOST.md` and manual `Verify Isolated Planning Host` (29 checks). Do not export credentials or this profile with the tool.

## Live planning and one-time action approval (manual acceptance)

`Tools > Unity AI Workspace > Diagnostics > Verify Live Codex Planning` is an **opt-in live model smoke test**, available only after you connect/sign in to the isolated Planning Host. It compares the real Test ledger/saved scene fingerprint before/after, checks the provider/conversation/turn IDs and authorized E1 read-only evidence, and refuses automatic replay. **The user ran this in Unity and the Console reported a read-only live PASS on 2026-10-28.**

`WorkspaceEditorActionApprovalPolicy` adds a trusted Editor main-thread, one-time approval dialog tied to project/task/step/tool/target/revision and exact bounded arguments. `Preview One-time Permission` displays the real dialog against a mock, non-existing target, **without executing a tool**. Diagnostic `Verify Editor Permission Authority` passed **18/18 simulated decisions**. No write-capable executor is registered, and E3 gameplay remains disabled. See `EDITOR_PERMISSION_AUTHORITY.md`.

Planning Host v2 disables Apps/hooks/goals/subagents/unified exec in addition to shell/remote plugin/MCP. Exact older private profiles are safely upgraded with backup on manual connection; modified profiles are never overwritten. Diagnostics: **29/29 checks PASS** in a temporary directory. After signing into Planning Host, use the explicit **Verify live planning (read-only)** button in Workspace > Agent to run one confirmed Codex turn. **The first attempt was Blocked; after correcting the passive event classifier (42/42 synthetic PASS), the second user-triggered live run PASSED.**

## First live Codex planning result

Task `3637bbcd021c4232bd95c227408911fa` received real Codex conversation/turn IDs, but was Blocked because the old event filter marked an unexpected item as a tool. No item-kind telemetry was recorded, so the exact cause is not yet proven. `WorkspaceCodexPlanningItemPolicy` now allows passive `userMessage` / `plan` events and denies actual execution kinds. Manual Diagnostics: `Verify Codex Planning Item Policy` (42/42 synthetic PASS). The subsequent new task `127325a2f85747fc98f2ca7cc51dd887` PASSED. Never replay old turns automatically; E3 gameplay remains disabled.

## Batch E3 — Read-only Gameplay Observation (2026-10-28)

The approved E3 **first phase** now includes a Play Mode observation tool and isolated Test task pipeline: `Editor/WorkspaceGameplayObservation.cs`, `WorkspaceGameplayObservationTask.cs`, plus manual `WorkspaceGameplayObservationDiagnostics.cs`. The tool reads bounded scene hierarchy/UI candidates (maximum 1500 objects, 72 UI candidates), generates a snapshot outside Assets under `UnityAIWorkspaceData/Observations` and records a SHA-256 receipt in the separate Task Store. It never dispatches tap/drag/gameplay commands. Menu in Play Mode: `Tools > Unity AI Workspace > Diagnostics > Capture Gameplay Observation`. Manual disposable regression: `Verify Gameplay Observation`.

**Status:** code applied and Unity compiles. Live game scenes (`services`, `menu`) were visible through the Unity bridge. **The E3 menu task has not yet produced a verifiable PASS via bridge**, whose menu allowlist is empty; run the manual diagnostic in Play Mode. Do not interpret the observed UI candidate list as verified clickable targets or game success. Read `GAMEPLAY_OBSERVATION.md` before enabling E3 actions.

## Autonomous Game Learning / E3 test strategy

Read [E3_PLAYTEST_STRATEGY.md](E3_PLAYTEST_STRATEGY.md) for the planned project-understanding → runtime-observation → hypothesis → authorized-action → state-diff → learned-evidence cycle, testing modes and E3 acceptance gates. Learning currently means evidence-based inference and memory, **not model weight training**. E3 Observation still awaits its manual Play Mode PASS before any input tool is enabled.

## Shared Skills / Project Intelligence / Context (A–C)

Core now provides independent Shared Skill definitions + module bindings, structural Knowledge facts and bounded task-context routing. Editor adapters read legacy Skills without modification, persist separate per-module bindings, create a GUID/dependency-hash Prefab/Scene/Script index outside Assets and search AssetDatabase for task-specific assets beyond the cache. **30/30 diagnostics PASS** on Villians-Escape; sample index **220/7,172 candidates, partial=true**. The Test ledger and Codex conversation were not modified. All diagnostics are manual-only after verification. **Not yet** a live Codex Skill-selection/injection flow or functioning Design module. See `SHARED_FOUNDATION.md`.

## D/E: Shared Skills UI and contextual Agent planning (2026-10-28)

Workspace > Skills now has Shared & Module Skills and the preserved Installed / Catalog view. Four optional bundled methods are included: project-understanding, prefab-understanding, gameplay-rules, evidence-verification. Users explicitly assign them to Test Planning; existing Test Chat settings are unchanged. Workspace > Project Knowledge > Shared Assets searches current metadata with GUID/dependency evidence, separate from the historical Test ledger. Workspace > Agent has a Goal input and a user-confirmed Run read-only Test plan button. The existing isolated Codex Planning Host uses bounded task-relevant Skill methods and asset facts without new tool authority or an enforced AI workflow.

D/E diagnostics: 14/14 contextual integration checks PASS, 13/13 bundled Skill sharing/integrity checks PASS. A/B/C 30/30 PASS. Live Codex with the new selected Skill context and real GUI click-through are NOT yet verified. See SHARED_UI_AGENT_INTEGRATION.md.

## Storage and shared Knowledge in Chat

New Workspace data paths are centralized in
`Editor/Infrastructure/Persistence/WorkspaceStoragePaths.cs`. Legacy Chat history is copied
non-destructively on first read into `UnityAIWorkspaceData/Chat`; the
original remains as fallback. Legacy Test ledger and protocol-visible
Assets Exchange paths are preserved pending a separate verified migration.
Historical path-derived project identity is not changed without migrating
saved journal identities.

Chat now prepares/reuses the same Project Knowledge as supported Tasks
before sending a read-only Codex inquiry, and combines source-checked
structural facts, recent live Scene/Selection and fresh *unverified* AI
interpretations. Chat's header indicates Project Knowledge status.
It never treats semantic hypotheses as verified gameplay or silently
spends a separate analysis turn. See `PROJECT_KNOWLEDGE_DESIGN.md`.


## Reviewed single-file text edit (2026-11-01)

The Task review now offers explicit human Apply for one existing text file only.
Capture/verify the immutable source backup first. Apply checks the displayed preview,
reserves the transaction durably, revalidates the source and metadata, replaces the
text atomically, records applied and requests Unity import. The adapter is registered
for authorization but is excluded from Agent tool discovery. Create/delete/move and
multi-file writes remain unsupported by this execution path.

After import, use Verify source and finish on the receipt. Compilation/reload may
interrupt the operation; inspect unresolved receipts and never replay automatically.
Backup is retained; automatic restore is not implemented. Source verification does
not establish compilation or gameplay success. This implementation supersedes earlier
statements that no native adapter exists; functional acceptance remains pending.

Validation for this slice: separate local Roslyn compilation of Workspace Core/Runtime
and Editor source against Unity 6000.3.25f1 reference assemblies passed. This is a
bounded Workspace compilation, not a full-project Unity import/Console check.
Existing Editor warnings remain. Authoring validation reports the pre-existing
filename/type mismatch and multiple types in WorkspaceSessionToolGateway.cs; no
new file naming or metadata issue was found. Native UI, crash/reload and actual
file commit acceptance have not run. Do not treat this slice as production-ready
until those workflow gates pass.
