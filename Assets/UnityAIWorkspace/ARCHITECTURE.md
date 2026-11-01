# Unity AI Workspace — current architecture

Updated: 2026-10-31. Reference project: Villians-Escape, Unity 6000.3.10f1.

This document describes the current implementation after the 2026-10-31 structure and namespace migrations. All 80 relocated file GUIDs were verified, and no new compile errors were captured. This does not establish functional or gameplay verification.

## Product surface

One EditorWindow: Tools > Unity AI Workspace > Open.

Pages: Overview, Chat, Tasks, Modules, Project Knowledge, Skills, Agent, MCP Connections.

- Overview summarizes current project, Provider and Task sessions.
- Chat is a separate read-only conversation through the selected Provider.
- Tasks use the continuous session UI and journal. There is no Legacy journals or Runs view.
- Modules edit reusable methods. A Task may use no Module, one guiding method or additional method invocations.
- Project Knowledge combines the existing structural inventory with one project-wide Knowledge/Experience store, evidence provenance and query-time freshness checks.
- Skills manages bundled and installed guidance. Guidance does not grant execution rights.
- Agent selects one discoverable Provider, its model/effort defaults and provider-owned setup.
- MCP Connections administers local listener, authorized clients and remote adapters independently of Agent selection.

## Boundaries

Core is engine-independent C#. It owns Agent contracts, Module definitions/snapshots, session records, persistence, Knowledge and Skill metadata.

Editor owns Unity APIs, UI Toolkit, Provider transports, explicit permissions, registered Tools, installation and Editor lifecycle.

The active Task path is:

Task Session UI -> Session Service / Runner -> selected Provider adapter -> shared session Tool Gateway -> registered Unity observation -> durable receipts and checkpoint.

Provider responses do not directly modify project files or mark a Task complete.

## Continuous Tasks

Files:
- Core/Tasking/WorkspaceTaskSessionContracts.cs
- Core/Tasking/WorkspaceTaskSessionStore.cs
- Editor/Application/Tasks/WorkspaceTaskSessionService.cs
- Editor/Application/Tasks/WorkspaceTaskSessionRunner.cs
- Editor/Presentation/Pages/Tasks/WorkspaceTaskSessionView.cs

Identity is ProjectId + TaskId, independent of Module. A bounded journal records messages, Agent turns, plan revisions, work items, Module invocations, Skill source snapshots, approvals, Tool receipts and checkpoints.

A turn ending does not close its session. User requests can be saved during execution and remain pending until separately reviewed. There is no automatic queue drain or automatic replay on reload.

Persistence uses scoped file locks, expected revisions, a hash chain and atomic replacement with backup. These provide integrity and conflict detection, not authorization by themselves.

The Runner prepares an exact asset read-only scope for pending request IDs, current project-memory references and optional unverified learning proposals. Approve & run records a host-issued decision bound to the plan, local turn, Tool IDs, context revision and expiry. Decline dispatches nothing. Changed scope requires a new review.

The initial supported execution path uses Codex native thread start/resume and client-executed dynamic Tools. Its experimental protocol must be checked against the installed runtime. Workspace does not implement a prompt-to-Tool Agent loop.

The registered observation Tool reads bounded Editor/loaded-scene metadata in idle Edit Mode. It performs no source edits, scene changes, gameplay input or commands. The shared gateway reserves calls before dispatch, persists result/provenance and rejects uncertain replay. The current budget is eight total Tool calls per approved turn, including optional memory proposals.

Provider conversation/turn IDs are journaled when bound. Responses, work verdict and checkpoint are committed together. A verified structural observation is not gameplay verification or proof of full goal completion.

Stop is a durable best-effort request that pauses new host Tool dispatch. Disconnect, timeout, reload and receipt failures require review. Explicitly abandoning tracking preserves the unverified outcome and never resends the old requests.

## Adaptive Modules

Core/Modules/WorkspaceModuleDefinition.cs defines purpose, discovery, adaptation, workflow, Skill selection guidance, capability requirements, learning/memory guidance, verification and recovery.

WorkspaceModuleSnapshot captures a detached definition and canonical hash. Module invocations persist that snapshot and their own goal. Later definition edits do not change a saved invocation.

WorkspaceModuleTemplateStore reads/writes only current schema 2 at:
UnityAIWorkspaceData/Modules/templates.v2.json

There is no Role registry, old module registry, per-Module executor registry or automatic old-template migration.

The Editor provides Basic / Advanced views and method preview. Learning/Memory policies guide proposal and reuse behavior. They do not create a separate Module memory store or authorize Tools. Definitions are currently stored in the project; cross-project catalog/import-export support is still pending.

## Skills and Knowledge

WorkspaceSharedSkillCatalog discovers bundled and current installed Skills. Selection filters enabled and compatible definitions, ranks relevance and hash-checks source when explicitly loaded. No Role/module-binding compatibility file is read.

Installed copies:
UnityAIWorkspaceData/Skills/Installed

Bundled sources:
Assets/UnityAIWorkspace/Skills/Shared

General context and Module-guided context use the same Knowledge and Skill foundations. Task review now selects compatible Skill metadata, loads only the selected sources and captures detached Skill source snapshots.

## Providers

IWorkspaceAgentProvider is the shared turn contract. Optional interfaces advertise model catalogs, operational capabilities, read-only Chat and Task Tool sessions.

WorkspaceAgentPluginRegistry discovers attributed adapters. Provider-owned setup configures only that adapter and does not implicitly switch the active Agent.

Codex:
- One isolated App Server runtime for Chat and approved Task sessions.
- WorkspaceCodexRuntimeController owns explicit executable selection, installation, connection and sign-in.
- No second interactive compatibility runtime, saved-session auto-reconnect or managed MCP CLI runner.
- Current model/effort preferences are scoped uniformly by Provider.
- Restricted native configuration and denied unregistered requests are separate from permissions for Workspace Unity Tools. OS-level isolation has not been certified.

Claude:
- Native CLI authentication and restricted text turns.
- No inherited Codex privileges; the Task Tool adapter is not implemented.

External MCP:
- Authorized executor/client polling and Provider response transport.
- No current Task Tool adapter; polling is not model verification.
- MCP transport and remote access are independent of selecting a Provider.

## MCP and shared helpers

WorkspaceMcpService uses the active local listener in PlaytesterConnection.cs. PlaytesterJson.cs is the current JSON helper. Historical helper names and the Editor namespace are not alternate execution paths.

Current MCP Tools expose status, method definitions, Knowledge summaries and external response transport. They do not imply general Unity editing or gameplay control.

Remote adapters include ngrok, Cloudflare Quick Tunnel and Cloudflare Named Tunnel. Preserve their explicit authorization/revocation and transport controls.

## Current storage

All project data is under UnityAIWorkspaceData:
- Tasks/Sessions: current authoritative session journals.
- Chat/conversations.v1.json: current Chat history only, no migration from older folders.
- ProjectKnowledge: structural inventory/details and memory.v1.json for shared semantic records.
- Modules/templates.v2.json: current method definitions.
- Skills/Installed and Skills/Sources: current installed copies and source cache.
- MCP: current client/access state as owned by the connection services.

No old Test history, Role registry, module binding file or previous runtime selection is imported.

The one-use legacy cleanup command has been removed after use. It is not part of the current product surface.

## Implementation status

Batches 1–7 have source implementations: adaptive methods, continuous sessions, reviewed Codex/Unity observation, shared project memory, execution-time Skill guidance, durable controls/recovery and the revised Task UI.

Legacy UI/execution/Role and compatibility paths have been removed from active code. Old diagnostics and synthetic model-challenge harnesses are retired.

Remaining work includes visual/functional UI acceptance, cross-project Module portability, optional live steering/on-demand navigation and integration testing.

No new tests, diagnostics or harnesses are created or executed in this cleanup. The user's functional testing remains pending. Compilation and captured Console observations are reported separately.


## Shared project Knowledge and Experience

Core/Knowledge/WorkspaceProjectMemoryStore.cs owns engine-independent records and bounded, project-identified, optimistic-revision persistence with a file lock, atomic replacement and backup. No old semantic cache is migrated.

Editor/Application/Knowledge/WorkspaceProjectMemoryService.cs owns Unity provenance, retrieval, completed learning proposals and explicit user review. WorkspaceProjectMemoryView.cs supplies the Knowledge & Experience tab.

There is one semantic store per ProjectId, not one per Module:
- Knowledge and hypotheses describe project structure, responsibilities, relationships and findings.
- Strategies and experiences record a concrete method, applicability conditions, reported outcome and reason.
- RelatedModuleIds are optional ranking hints. They never partition storage or exclude General Tasks.
- SupportingTaskIds and source/receipt references connect a record to its provenance. Transcript text is not imported as learning.
- Module definitions remain reusable guidance; project experience never automatically rewrites a Module or becomes a global rule.

Trust (Hypothesis / Observed / Verified), computed freshness (Current / NeedsRevalidation / Unknown) and applicability are separate. Required capabilities filter retrieval against the calling surface. Textual applicability is never automatically declared satisfied.

Existing structural inventory/details remain authoritative for bounded serialized observations. Explicit AI source analysis now saves a hypothesis in the shared semantic store, not a second semantic cache. It never promotes source interpretation to gameplay verification.

The optional workspace_propose_project_memory host Tool validates bounded structured candidates against current source identities/hashes and/or actual observation receipts in the active turn. It journals the candidate as a Tool result. It performs no semantic store write during dispatch. Its receipt does not count as Unity observation evidence.

Only completed turns import candidates into project memory, always as hypotheses. Reported success/failure is an Agent report, not a host-verified result. Imports use a project/task/receipt-derived identity; retrying import cannot duplicate or overwrite an independently reviewed record. If import is interrupted after the turn has committed, the explicit recovery action scans the current Task listing (up to 200 sessions) and imports missing completed proposals without executing an Agent or Tool.

Retrieval ranks the goal against titles, statements, conditions and source paths, then applies optional Module hints, capability filtering and provenance checks. It is bounded to six semantic records with a prompt character budget. General Tasks and Chat can retrieve relevant entries without a Module. A second use can reuse matching source-current knowledge rather than rerunning whole-project analysis; missing coverage is stated.

Source GUID/path/dependency hashes are checked only for relevant candidates. Asset import/move/delete signals invalidate the view stamp even with inventory Auto Sync off; query-time dependency hashes also detect changed dependencies. Changed-source records remain visible as NeedsRevalidation, retain their historical trust, and are excluded from current context. Hash refresh never silently re-verifies an old statement. Missing/invalid receipts or incomplete supporting turns fail provenance checks.

Receipt-only entries remain historical observations needing revalidation, because a receipt does not prove the current scene/runtime state. Source-current records still require applicability checks. A user can record an explicit verification scope and note only when source provenance is current. This is labeled user review, never automated runtime verification. Changed-source findings require fresh analysis/evidence; there is no button that merely stamps them current.

Task review persists the exact bounded memory plus structural references in an immutable session checkpoint, includes its hash/content in the reviewed plan, and checks the same retrieval again before dispatch. A relevant change requires a new review. The resulting prompt labels memory as untrusted reference data, not instructions or permission. Older context in a resumed native thread is historical only.

Current observation support is Editor structure only. Automated semantic verifiers, runtime state conditions, gameplay input and proven game-solving outcomes are not supplied by this batch. Those require real future Tools/verifiers; no outcome is simulated.

A changed registered Task Tool set starts a fresh native conversation with saved session history. Workspace does not assume the Provider can update dynamic Tool registrations on an existing thread.


## Execution-time Skills (Batch 5)

The Task path is: current requests + goal + captured Module methods + relevant shared memory -> Skill discovery -> enabled/Module/Tool compatibility -> relevance ranking -> selected source/hash validation -> Task snapshots -> reviewed selection manifest -> native Agent prompt.

General Tasks select without a Module. Module-guided Tasks rank against immutable method definitions saved in that session, including additional invocations; later catalog edits cannot silently alter the Task method. Module preferences affect ranking only, and no Skill grants a Tool.

WorkspaceModuleSkillSelector shares the same metadata filtering/ranking for method previews and Task context. The initial ranking is deterministic lexical matching over metadata and relevant context, not a semantic model-based selector. At most five sources are selected. No entire catalog of SKILL.md bodies is attached to a Task prompt.

Catalog discovery reads bounded local files to obtain frontmatter and content hashes. Explicit source loading checks enabled state, version, the catalog hash and the hash of the exact returned text. The initial field grammar is flat, top-level frontmatter; complex YAML remains unsupported. The four useful bundled Skills were inspected and retained unchanged; no external installed Skill data was deleted.

WorkspaceSessionSkillSnapshot.SelectionKey groups a reviewed selection. It is independent of InvocationId, which remains a real optional Module invocation reference. The field is omitted when absent, preserving prior journal serialization. Snapshot replay validates group identity, content hash and actual invocation references.

Sources are bounded to 12,000 characters each and 24,000 characters per selection. Oversize content blocks preparation without silent truncation. Full selected source bodies live in Skill snapshot records and the Agent prompt; the memory checkpoint/plan contains only the selection manifest (ID, version, hash and warnings). This preserves the separate 16,000-character checkpoint, 32,000-character plan and 55,000-character prompt budgets.

Before dispatch, fresh discovery/ranking must produce the same reviewed manifest. Changes to selected source content/version, enabled state or compatibility require another review. Native thread history is historical context; only the current selection is active guidance. Task details expose captured source, version, hash and selection grouping.

This batch adds no model call, Agent loop, filesystem permission, Tool grant or verification authority for Skills. Bounded on-demand reads of selected Skill references/ Markdown/text files are now available through a session-bound Tool; model-driven catalog navigation and execution of Skill scripts are not implemented. Functional execution and UI testing remain pending; no test/harness was created or run.


## Continuous control and recovery (Batch 6)

WorkspaceSessionMessage.RequestKind distinguishes work, question and scope-change requests. Missing kind on earlier current journals means ordinary work. This field and the new optional Control event payload are omitted when absent, preserving older event serialization.

Queue belongs to Workspace, not the Provider. Requests remain in the same ProjectId + TaskId session, preserve arrival order and require an explicit new plan review. There is no automatic queue drain or background execution after a turn ends. Queuing while the Provider runs does not mutate that turn's approved inputs.

Unconsumed requests can be withdrawn by a durable control event. Their original text stays in history, they leave PendingMessages and they cannot later become turn inputs. Dispatched/consumed requests cannot be withdrawn or re-queued under the same IDs. A changed queue invalidates a pending approval by revision.

Questions can queue without interrupting work. The Recorded progress action adds a host-authored snapshot of recorded turn/plan/receipt/queue state with real observation references. It makes no Agent call and reports no unseen runtime state. Arbitrary live question answering is not supported by the current adapter.

Live steering is currently unavailable. The explicit fallback is to queue a scope change or choose Save scope change & request stop. The latter commits the new request and stop intent atomically, then signals the actual running Provider. It does not send unapproved text into an active native turn.

WorkspaceSessionControl records stop-requested and withdraw-request intent, identity, timestamp and note. Replay validates target state and rejects new Tool reservations after stop. The host Tool Gateway also checks the persisted stop flag before dispatch. An already reserved Tool may settle its receipt; stop is not rollback, and ambiguous results are never retried automatically.

IWorkspaceAgentTaskControlCapabilities optionally advertises native stop requests and a provider-owned explanation. Codex opts into best-effort native interruption through its existing cancellation/turn-interrupt path; its broader SupportsCancellation flag remains false because end-to-end cancellation is not certified. Other adapters inherit no Codex behavior. Without an advertised native stop path, host Tools pause while the Provider is allowed to settle or time out. Provider selection changes during execution do not change the running adapter.

A correlated terminal response remains authoritative even if it races with the cancellation token. The shared Agent runner no longer discards it solely because Stop was requested. Interrupted, failed, completed and unknown outcomes remain distinct; none imply a global Task completion or rollback guarantee.

Work items enter InProgress before Provider dispatch. Terminal result, work verdict and checkpoint commit together. Unknown/disconnected/reloaded outcomes save a Blocked work item and receipt references with the turn when possible. If persistence fails, the previous Running reservation remains a recovery blocker; no turn is silently restarted.

Recovery requires an explicit review note. Closing interrupted tracking records Abandoned, keeps the outcome unverified and commits the blocked work/checkpoint atomically for runner-owned work. Original request IDs remain consumed. Pending new requests stay in the Task and can be reviewed after Provider readiness is restored. Continuation after an abandoned/interrupted/unknown turn uses a fresh native conversation with historical session context; it never silently resumes uncertain execution.

The Task UI exposes request types, queue withdrawal, saved progress, scope-change stop fallback, Provider control limits, control history, checkpoints and receipts. This is functional wiring ahead of the full UI pass. Runtime question injection, native live steering, certified cancellation, automatic side-effect reconciliation and functional E2E acceptance remain unimplemented or unverified.

No new tests, diagnostics or harnesses are created or executed. Source inspection, compile/reload and captured Console checks are reported separately.


## Continuous Task presentation (Batch 7)

WorkspaceTaskSessionView owns selection, responsive pane mounting, persistent draft controls and explicit user actions. WorkspaceTaskSessionPresentation contains the reference-only timeline/details presenters and shared scoped UI primitives. Backend Task ownership and Provider execution are unchanged.

The wide layout (at least 1,180 content pixels) has independent session, conversation and context panes. Medium windows keep the session list and switch the central body between conversation and context. Narrow windows (below 720 pixels) expose a Sessions switch and show one primary surface at a time. The request composer remains mounted below the selected Task body; compact-height styling reduces header/input footprint. All new USS rules are scoped to ua-session classes.

The timeline projects actual journal events: messages, current state of a correlated Agent turn, Tool intent/result receipts, plan/approval events, control events, Module invocations and execution checkpoints. A Tool card is anchored at its request event and explicitly shows the latest saved disposition. No animated/synthetic Agent stream, runtime result, diff or verification is produced by presentation.

The initial timeline contains the latest 80 display events, with Show earlier activity to reveal more. Jump to latest is explicit; background updates preserve the reader's scroll offset. Full messages, exact Tool results, plan context and raw identifiers remain expandable/copyable rather than silently shortened.

The context pane separates plan/work progress, guiding/additional methods, Skills captured for the latest plan, historical captures, reviewed Project Knowledge, verification/results, captured-diff availability and session/control/checkpoint metadata. A Skill capture is not labeled as proof of execution. Recent history sections use bounded previews (30 per type) with explicit notices; durable records are preserved.

Approval and recovery cards remain in the conversation surface. Exact plan/context is expandable; approval state, journal revision and expiry are checked for presentation, while the Runner remains authoritative. Stop-requested state takes precedence over transient activity only for a locally owned turn; interrupted sessions after reload display Review required.

The composer is mounted once per selected Task/archive state. Polling updates the header, timeline, details and control availability without replacing its input or request-type selector. Drafts and request kinds use SessionState. Ctrl/Cmd+Enter saves to the queue; Enter inserts a newline. Save-and-stop appears for an active scope-change request only.

Search controls are not rebuilt on storage updates. Session entries expose title/goal/ID search, state/time and explicit rename/archive/restore actions. Rename settings and recovery notes retain draft values; timeline/details redraw is deferred while a text field in those regions has focus. Foldout state is saved independently, and scroll restoration is guarded against stale callbacks after another render.

Only selected-source/recorded-context data is displayed. The Task UI creates no automatic Agent calls, no new Tool rights, no forced Module/Role choice and no Runs tab. Unavailable live steering and captured asset diffs are stated explicitly.

Compilation and captured Console checks do not verify actual text measurement, glyphs, pointer/keyboard focus or narrow docked layouts. This connection has no EditorWindow screenshot/UI inspection capability. Visual acceptance, native Agent interaction and regressions remain for the user's later testing. No test or harness is introduced.


## Approved read-only Tool Gateway expansion (2026-10-31)

Workspace Tasks now register host-controlled research Tools through the session-scoped Gateway:

- `workspace_unity_editor_snapshot`: bounded scene/Editor observation.
- `workspace_find_assets`: bounded game asset lookup (paths and GUIDs).
- `workspace_read_source`: limited line-numbered C# excerpts.
- `workspace_search_source`: sampled literal source search with explicit coverage.
- `workspace_inspect_dependencies`: serialized asset dependencies and hashes.
- `workspace_inspect_prefab`: bounded prefab tree, component types and variant parent.
- `workspace_read_skill_reference`: Markdown/text under references/ for selected, enabled, snapshot-pinned Skills.
- `workspace_propose_project_memory`: unverified knowledge proposals, not project writes.

The isolated Codex runtime retains disabled native filesystem writes, commands and MCP.
The tools use the same reviewed-turn authorization, expiry, receipt/idempotency and 12-call budget.
Read-only tool failures are blocked, not ambiguous external side effects. Source observations
do not prove gameplay correctness. Tool results and Skill references are untrusted data, not authority.

This adds autonomous **read-only Task discovery**, not file mutation, Prefab editing,
Unity CLI execution, live gameplay actions, or gameplay verification. Chat remains a distinct
read-only inquiry pathway without Task dynamic Tools. Compilation showed no new C# errors,
but no live Agent or functional UI test was run.

Next: scoped write permissions and diffs, execution adapters, Task question continuation,
fuller Skill navigation and optional Unity CLI integration.


## Capability-based Execution Platform — migration progress (2026-10-31)

Execution architecture baseline is documented at Documentation/EXECUTION_PLATFORM_PLAN.md.
Batch 1 added the immutable Core Capability Registry and registered current host Tools
with exact Tool ID, Capability ID, Adapter ID, availability and risk. The host Gateway
validates declarations before dispatch, preserving existing Task authorization and receipts.

Batch 2's initial Core and Editor preflight contracts now support Task/turn/approval-bound,
short-lived asset scopes and SHA-256 fingerprints of an ordered mutation preview,
including selected adapter, expected source GUID/hash and proposed change hash.
Read-only preflight checks target paths and existing asset state; it does not change files.

**Writes are NOT enabled.** The existing Task journal records only reviewed Tool IDs and
does not yet persist a trusted target-scoped mutation grant. No project-mutating
Tool is available to Agent providers. The v2 policy overload is intentionally not
connected as a bypass around the current fail-closed policy. Task journal compatibility and a trusted grant resolver are now implemented. The current Task review UI still only prepares read-only scopes; mutation previews, durable commit transactions, backup and Native Unity commit adapters are next.

Code compilation and Console checks are not equivalent to functional verification.

## Native execution boundary — current checkpoint

Batch 2 additionally has a content-addressed prepared text store outside Assets.
Mutation-scoped approvals, if present in a Task journal, are visible in the Task
review UI; the ordinary read-only Approve & run button is disabled for them.
The read-only runner also rejects such approvals independently of the UI.
This avoids treating a reviewed Tool list as authorization to write.

A native file write adapter has **not** been installed or exposed. Existing Agent
Tools remain read-only, and the approval, transaction, backup and commit pipeline
needs further integration before mutation may be enabled.


## Mutation Journal and read-only reconciliation (2026-10-31)

The existing Task event chain can now record a mutation receipt with a matching
journal-approved action/adapter/preview. Replay enforces the finite state
transition, linked Task approval, scope and stable action identity; older journals
remain compatible. Task UI shows stored statuses and unresolved mutation warnings.

A read-only verifier can compare file SHA-256, AssetDatabase GUID and expected
destination/existence using those receipts. This is only static source-state
evidence and cannot independently certify gameplay or resolve an uncertain commit.
There is no Agent-facing write Tool, automatic retry or unconditional rollback.
The previous Native Text Adapter remained unapplied after an external safety block.

## Action-manifest integrity and recovery safeguards

An approved mutation now includes its exact, ordered action manifest, not just
a summary string or claimed hash. Journal replay recomputes the preview hash
from action identities and proposed content fingerprints and rejects mismatched
receipts or changed action lists across approval transitions. Approval UI
displays the actual paths, operations, adapter and hashes.

Unresolved mutation receipts prevent additional Agent turns. The Task UI can
perform a read-only GUID/file-state reconciliation, without treating a matching
file as proof of gameplay correctness, restoring privileges, or retrying a write.
Verified receipts require valid GUIDs and matching text content hashes; deletion
still requires separate verification. No project write Tool is registered.


## Host-side text proposals (not execution)

The Task Gateway now offers `workspace_propose_text_change`, a
WorkspaceData-scoped Tool for preparing limited text changes under
`UnityAIWorkspaceData/Execution/Proposals` and
`Execution/Prepared`, never under game Assets. It returns a rationale,
current GUID/hash, proposed content hash and bounded diff preview. A
read-only Task UI action revalidates the proposed payload and source
preconditions against the live Unity Editor. This does not grant or
perform a project write.

The actual execution path remains disabled: approval of a proposal must
not be interpreted as approval to commit. Any future Native file adapter
must use a separately reviewed immutable mutation plan and trusted
receipt/transaction path before editing Assets.


## Separate proposal-to-review lifecycle

A proposal is not a mutation command. Application/Execution/
WorkspaceMutationReviewPlanner.cs verifies the completed host receipt, prepared
UTF-8 digest and current game Asset state, then creates a separate, pending
journaled WorkItem/Plan/Approval with an immutable action manifest and exact
SHA-256 preview. It does not grant Tool authority or modify Unity Assets.

Task UI has a preparation action and displays the resulting action-level review;
ordinary read-only Task execution cannot grant it. The future native commit
Tool is intentionally not registered. Backup, authorization, commit and result
verification have not been wired, so this remains review-only.


## Backup snapshot preparation (not project mutation)

`WorkspaceMutationBackupStore` captures exact before-bytes and the Unity
`.meta` file only into `UnityAIWorkspaceData/Execution/Backups`, preserving
the approved asset GUID and SHA-256 hashes. It verifies a prior snapshot
rather than silently overwriting it, and refuses incomplete, altered or stale
data. The pending Mutation Review UI exposes a backup-capture/verify action.
This does not change Unity assets or execute the proposed edit.

Declining mutation review removes its synthetic pending request. The planner
now matches structured Tool receipt fields exactly (not text substrings).
Native commit/restore remains intentionally disconnected pending approved
write authorization, durable receipts and reliable result verification.


## Transaction readiness and stale-backup protection

`WorkspaceMutationCommitReadiness` reports read-only PASS/BLOCKED
preconditions for the exact journaled Task review, proposal payload,
source GUID/hash, original file/.meta backup and registered adapter. The
Task UI can display this report without applying or approving a mutation.

Backup reuse requires current original file and .meta content to match
the immutable snapshot, not merely a consistent backup from an older
state. Expired/stale Task reviews cannot prepare snapshots. Workspace
transaction storage rejects path identities consisting of '.' or '..'.
The Native commit adapter and trusted apply/recovery pipeline remain
disabled; the report does not claim execution capability.


## Journal reservation and read-only recovery

`WorkspaceMutationTransactionCoordinator` is the internal, non-Agent
reservation boundary for future approved operations: it validates the
live journaled permission, exact action manifest, source, payload and
immutable backup, then writes a deterministic reservation receipt to
the Task journal **before** any future asset adapter is allowed to
attempt mutation. Currently no mutation adapter is registered.
The coordinator can record only a safe unknown-outcome downgrade,
not an unverified success assertion.

Task replay prevents a turn from completing with outstanding mutation
receipts and permits recording a prior reservation as unknown after
Unity interruption/reload, without authorizing new execution. Read-only
reconciliation distinguishes backed-up original state, proposed state,
divergence and inconclusive evidence; none is an auto-restore or Apply.


## Explicit manual close-out of unresolved mutation receipts

A reserved/applied mutation can be downgraded to unknown through an
explicit Editor confirmation, never silently replayed. Once a user has
read the current on-disk state, a separate manual acknowledgement
requires an explanatory note, a second confirmation, and a durable
content-addressed readback evidence file outside Assets. Task replay
accepts only unknown -> acknowledged; acknowledged outcomes are never
verified successes and cannot carry verified result GUID/hashes.
This allows Task continuation after a deliberate review while retaining
the uncertainty and prohibiting automatic retries.

The exact-receipt readback supports long-running Task journals.
No Native write execution adapter or project-writing capability exists.


## Native transaction integrity gate

`WorkspaceMutationSourceIntegrity` is now shared by readiness diagnostics
and journal reservation, including fresh .meta SHA-256/GUID checks and
project-bound session identity. The legacy read-only `RecordApproval` API
refuses to grant MutationScope. This closes a potential privilege escalation
path before the dedicated native commit authorization exists.

The actual write adapter remains absent, no ProjectMutation Tool is
registered, and only the later explicit user-approved transaction endpoint
may ever permit Native Asset writes. Compilation does not establish runtime
transaction correctness.


## Mutation Turn atomicity and post-commit readback

The Core Task journal now provides an internal dedicated
`ApproveAndReserveMutation` entry point (currently uncalled) that
atomically persists a reviewed mutation grant and running native turn.
The old read-only approval API cannot create such grants. The future
visible user action must verify a real Native adapter is registered
before calling this internal entry point; a missing adapter means
review-only, not an executable transaction.

A separate source-level verifier compares a previously applied
receipt with the reviewed action, original immutable snapshot, imported
GUID, source SHA-256, and Unity .meta. A persisted evidence digest
precedes any verified receipt transition. It does not claim gameplay,
full compile verification, or permit hidden Agent file edits.


## Atomic mutation grant + Turn + write-ahead receipt

The Core Task store now exposes an internal, single-save
`ApproveAndReserveMutation` operation. It atomically records the exact
pending approval being granted, a running native Turn, and a reserved
receipt under the session journal lock. The Editor-only coordinator
independently checks the current source/.meta and verifies that an
actual native ProjectMutation adapter is registered **before**
entering that operation. With no Native write adapter present, the
operation remains uncalled and fails closed.

Internal Core access is limited to the standard
`Assembly-CSharp-Editor` friend assembly (not a public API).
The user-facing Task review remains preview-only and does not approve
or invoke this method. A real commit still requires a separate,
explicit user action and adapter with import verification and
interruption-safe result recording. Compilation does not prove the
transaction workflow works in runtime.


## Native transaction completion and manual close-out

A journaled `verified` file-write receipt can be finalized by an
internal `FinishVerified` coordinator that revalidates the persisted
evidence hash and current imported Unity file/GUID/.meta before
atomically completing its Turn, WorkItem and checkpoint. This
verification is **source-state-only**, not gameplay acceptance.

A previously `unknown` result can instead be manually acknowledged
after inspection. The Core journal atomically records the
`acknowledged` receipt, abandoned native Turn, blocked WorkItem
and evidence checkpoint; this never claims a successful operation
or retries or restores a file. These APIs are not exposed to Agents.
Actual Native project-write execution remains disabled.


## Atomic pending Mutation Review

A prepared text proposal becomes a separate pending Task review using
a single Core journal transaction: synthetic user message, WorkItem,
revisioned Plan and exact MutationScope approval are persisted together.
The operation does not grant write permission. Any earlier pending
review must be explicitly declined, even after it expires, to prevent
its synthetic message from entering ordinary Task planning.
The Native commit adapter remains uninstalled; Unity compilation
does not establish operational acceptance of the review workflow.
