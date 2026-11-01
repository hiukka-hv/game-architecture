# Unity AI Workspace v2 — Capability-based Execution Plan

Status: Approved architecture; Batches 0 and 1 implemented, Batch 2 contracts/preflight and journal schema implemented but UI/commit wiring pending (2026-10-31).
Reference project: Villians-Escape. The package remains game-independent.

## Batch 0 — audited baseline

- Core/Editor/Runtime/Skills responsibilities and original 80 GUID-preserving source moves are retained.
- Core contracts are engine-independent C#. Core Knowledge/Task persistence still uses System.IO;
  no assembly definition boundary exists yet.
- Task sessions have reviewed plans, per-turn Tool IDs, journal, receipts, memory snapshots,
  interruption/recovery and Provider isolation. Target-scoped write grants do NOT yet exist.
- Read-only host Tools inspect Unity scenes, project assets, C# scripts, prefab structures,
  dependencies and Skill references. Project-memory proposals remain unverified.
- Task + Module + Skill + Project Knowledge remain distinct. Skills are instructions,
  Module is an optional method, neither carries authority.
- External MCP connections and Unity Live Bridge do not automatically grant access.

## Frozen architecture decisions

1. One Capability Registry, one Permission Gateway and one durable Task identity.
2. Core: contracts and policies. Application: orchestration. Infrastructure: Unity Editor,
   File, CLI, MCP adapters, transaction and verification. UI only in Presentation.
3. Capability registration does not imply execution permission. Tool IDs and chosen
   adapter remain exact across reviewed turn; never auto-switch for writes.
4. Mutations follow prepare -> preview -> approval -> reserve/backup -> execute ->
   verify -> receipt. Changing targets/source/policy invalidates the preview.
5. Unknown results block replay of side effects. Undo and rollback are conditional.
6. AssetDatabase API preserves GUID/meta/reference. Avoid raw prefab/scene YAML edits.
7. Retain Task/Chat/Knowledge/Exchange data paths and existing schemas unless migrating
   them explicitly and versioning compatibility.
8. No arbitrary shell or C# eval by default; keep risk-specific approval.
9. No game-specific element names, scene IDs, level IDs or hard-coded Unity version.
10. Until user requests it, no functional Playtest or temporary test harness.
    Source changes still require compilation/Console inspection.

## Batch implementation order

- Batch 0: Audit responsibilities, contract freeze and document known boundaries.
- Batch 1: Capability Registry v2 (stable IDs, adapter metadata, availability, discovery).
- Batch 2: Target-scoped approvals, mutation preview fingerprints and transaction contracts.
- Batch 3: Native Unity text/asset CRUD, expected hashes, GUID-safe movement and backups.
- Batch 4: Prefab, components, SerializedObject, variants, scene edit and dirty-scene policy.
- Batch 5: Opt-in Unity CLI/Pipeline commands, execution isolation and capability mapping.
- Batch 6: External MCP adapter, per-Tool risk classification and authorization mapping.
- Batch 7: Skills + Project Discovery v2, provenance, version pinning and on-demand source.
- Batch 8: Multi-step Task planning/execution/continuation and reviewed scope changes.
- Batch 9: Verification, receipt reconciliation, interruption/reload recovery.
- Batch 10: UI, integration acceptance, documentation, compatibility/legacy cleanup.

## Registry and permission design

A registration contains Tool ID, Capability ID, Adapter ID, Risk, description,
priority and availability. Registration rejects duplicate Tool IDs and does not
grant Tool authority. The Gateway checks the registered declaration against the
approved Tool before invoking it. Existing read-only Tools continue to work.

A mutation preview includes exact project/task/turn/approval/plan identities and
ordered actions (Tool, operation, source/destination paths and expected GUID/hash).
Its deterministic SHA-256 is tied to a time-bounded target-scoped execution grant.
The caller must reload the grant from a journaled user-approved Task event.
Constructing a grant object, obtaining Skill text, or connecting MCP is never sufficient.
Until this authorization path is wired, the current read-only Task policy continues
to deny ProjectMutation/RuntimeExecution/ExternalSideEffect.

## Implementation constraints and acceptance

Never infer runtime gameplay success from source inspection or successful compilation.
Report implementation, compilation and functional verification separately. Keep
legacy data/schema consumers until audited and explicitly migrated. Adding asmdefs
requires a separate package-dependency and source-reference review. No speculative
cleanup of existing user game files or stored Task data.

## Implementation checkpoint — 2026-10-31

- Batch 0: source/architecture audit and this frozen plan completed.
- Batch 1: Core/Capabilities/WorkspaceCapabilityRegistry.cs added. Existing host Tool
  definitions register exact Adapter/Capability/Risk metadata. Gateway checks registration
  consistency before invoking a reviewed Tool. Current adapters remain read-only.
- Batch 2 foundation: Core/Permissions/WorkspaceExecutionGrant.cs and expanded policy
  require Task/turn/approval/plan/preview/operation/path/expiry identity.
  Core/Execution/WorkspaceMutationPlan.cs fingerprints ordered proposed actions,
  exact proposed change hash, selected adapter, source GUID and hash.
  Editor/Infrastructure/Execution/Transactions/WorkspaceMutationPreflight.cs performs
  read-only source/destination/GUID/SHA conditions for planned file and asset mutations.
- Still missing before writes can be enabled: an explicit mutation preview and grant
  prepared by the Task plan/UI and displayed for review; a trusted commit endpoint,
  backups/rollback, per-action receipts and commit verification. No mutation Tool is
  registered, and the old read-only policy denies writes by default.
- Source compile reached idle Edit Mode and no new C# error was found. No functional
  Agent sessions or gameplay tests were executed.

## Journal compatibility checkpoint

Core/Tasking/WorkspaceSessionMutationScope.cs adds an optional, validated
MutationScope to the existing approval event (DataMember 10). Existing sessions
and pending read-only approvals deserialize with this field absent. The Task
journal rejects any change of preview, adapter, roots, operations or action count
between the pending and granted approval record. No old Task data was rewritten.

Editor/Application/Execution/WorkspaceMutationAuthorization.cs resolves a grant
only from an active, journaled Task scope with matching project, Task, turn,
approval, plan revision, SHA-256 preview and registered native adapter, then
performs the target-scoped permission check. This is not a mutating Tool.
The Task UI now **shows** journaled MutationScope metadata, including preview
SHA-256, adapter, operations and allowed roots. The read-only Task runner
explicitly refuses to approve or run an approval containing MutationScope.
There is still no write-capable Task plan preparer, commit entrypoint or
approved write Tool. The Gateway continues to deny project mutation. Next step is native
write adapter and reviewed transaction/receipt integration, not broader access.

## Batch 2/3 checkpoint: prepared text and native adapter scope

- Editor/Infrastructure/Execution/Transactions/WorkspacePreparedTextChanges.cs
  stores bounded UTF-8 text outside Assets under a content-addressed SHA-256.
  The prepared bytes have to match the reviewed action's ProposedChangeHash.
- Read-only native preflight now enforces source GUID/SHA-256 for edits and
  text deletion and checks approved text extensions for creation.
- The existing Task approval UI displays MutationScope and cannot dispatch it
  through the read-only Agent runner. No change to normal read-only approvals.
- An internal Native Text write adapter has been drafted but its application
  was blocked; it is **not present as an active executable adapter**.
  Do not expose file.create/file.edit or advertise write support to Agent
  until trusted Task receipts, backup, verification and commit authorization
  are finished and reviewed.
- No Unity game asset or scene was edited; no Playtest or new test harness ran.


## Batch 2 transaction receipts and recovery readback (2026-10-31)

- Core/Tasking/WorkspaceSessionMutationReceipt.cs defines detached, non-executable
  transaction evidence (task turn, approved preview, action/tool/adapter, source/target,
  expected hashes, result hashes, status and recovery references).
- The existing Task Session journal now supports an optional MutationRecorded
  event (added at the end of existing event IDs, DataMember order 20). It
  validates identity, scope, matching approval and allowed transitions:
  reserved -> applied/blocked/unknown; applied -> verified/unknown.
  Duplicate reservations and unauthorized transitions are refused.
  Older journals contain no such events and remain compatible.
- Task UI shows stored mutation receipts and highlights any reserved/applied/unknown
  result. This is a status display, not write approval or a retry button.
- Editor/Infrastructure/Execution/Verification/WorkspaceMutationReadback.cs
  checks current imported GUIDs, file existence and SHA-256 against stored
  expectations for text create/edit, move and delete. It reports
  matches-preview/not-matched/inconclusive and **never marks a receipt verified**
  or claims gameplay verification.
- Console after the final changes: idle Edit Mode, no newly captured compile errors;
  scene unchanged. A temporary C# access-level error during readback integration
  was fixed before this checkpoint.
- Native file write implementation is still not installed; the earlier
  write-capable adapter proposal remained staged after platform safety blocking.
  Do not try to bypass that block. No mutating capability has been registered.
  Trusted commit, backup and recovery semantics still require a reviewed implementation.
- No functional Agent/Task or Playtest was executed at the user's request.

## Action-level review and reconciliation checkpoint (2026-10-31)

- The MutationScope approval now stores an explicit ordered action manifest:
  Action ID, Tool ID, operation, adapter, source/destination paths, expected
  GUID/hash and proposed payload hash. The Task journal reconstructs the
  immutable WorkspaceMutationPlan and recomputes its SHA-256 against the
  approved preview; tampered or incomplete manifests fail closed.
- Pending-to-granted approvals must preserve every action field. A mutation
  receipt must exactly correspond to one reviewed action, not merely share
  a path and Tool ID. Single-transaction plans reject overlapping source/
  destination paths and mixed adapters.
- Task UI displays each proposed action and hash when an approval has a
  mutation scope; its read-only runner still refuses to dispatch such an
  approval. No write capabilities were exposed.
- Task Availability now blocks new Agent turns when a mutation receipt
  is reserved, applied-but-unverified, or unknown. A read-only UI action
  compares current file/GUID state with saved receipts and reports matches,
  mismatches or uncertainty without changing the journal or auto-retrying.
- For move readback, the original file, its metadata and GUID must be absent
  and the expected GUID must be present at the destination.
- Transaction journal only accepts verified text creates/edits with a
  resulting GUID and SHA-256 matching the reviewed payload, and moves
  preserving the original GUID. Destructive delete cannot be marked
  verified until a dedicated absence verifier is implemented.
- Unity Editor compilation and Console were checked after changes: no
  captured C# errors; scene was not modified. Functional acceptance of
  new Task flows remains deferred, and no Playtest has run.

Remaining safety gates: trusted mutation plan preparer, actual user-facing
write approval action, Native commit adapter with backups/rollback rules,
per-action persisted commit verification, and recovery decisions for
unknown outcomes. The previously blocked write adapter remains inactive.


## Proposal-only text workflow checkpoint (2026-10-31)

A new host Tool, `workspace_propose_text_change`, may be used in a reviewed Task
with WorkspaceData risk to **prepare an edit proposal only**. It does NOT modify
game source files or Unity assets. The Tool accepts an exact path under Assets,
bounded UTF-8 content, and a rationale. It validates current AssetDatabase GUID,
current file hash and allowed text type (.cs, .json, .md, .txt, .uss, .uxml,
.shader), rejects linked/oversized inputs, and generates a bounded line preview.
Proposals and content-addressed payloads are stored outside Assets under
`UnityAIWorkspaceData/Execution`. Proposal identity binds Task + turn + path
+ original SHA + proposed SHA.

Task UI displays these proposals, their source/proposed SHA-256 fingerprints,
and a button to recheck the current file state using read-only preflight. Agent
Tools have no `Apply` button, project-write Tool, unrestricted shell or C# eval.
The existing Task approval still authorizes ONLY the proposal/observation Tool.
An actual project change will require a **separate** exact mutation plan and
user-reviewed write approval, plus safe backup/commit/verification semantics.

This is a limited text proposal MVP (single Tool call content up to 9,000
characters). Larger-file chunked patches, multi-file diff composer, write
authorization, native commit, asset/move/delete and Prefab/Scene write
adapters are NOT completed. No Agent gameplay tests have been run.


## Separate immutable Mutation Review preparation (2026-10-31)

The Application-level WorkspaceMutationReviewPlanner now converts an existing
completed, journal-backed text proposal into a **separate pending Task approval**.
It checks the source proposal's completed host Tool receipt and original/proposed
SHA-256, rechecks AssetDatabase preconditions, copies the content-addressed
payload into a fresh review turn outside Assets, and creates a WorkItem, Plan and
MutationScope with an explicit immutable action manifest and preview hash.
The Task journal additionally checks that every action Tool ID appears in the
approval's exact Tool IDs.

Task UI now exposes **Prepare separate mutation review (no Apply)** on each
saved proposal. The existing review panel displays exact action paths, GUIDs,
hashes, adapter and review status. Pending mutation review is not allowed to
be overwritten by the read-only Task planning flow, and the read-only Agent
runner never dispatches it.

**No executable write approval is enabled.** The review reserves an
unregistered `workspace_commit_text_change` Tool ID for a later trusted
Native adapter; the button to approve/run remains disabled, so approval in
this stage is inspection/decline only. This is not a committed change.
No Unity Assets, scenes or gameplay scripts were modified by the proposal
or review flow. Actual execution still requires reviewed backup/commit,
persisted receipts, post-import verification and unknown-outcome recovery.
The previously blocked Native Text Adapter is not installed.
Functional Agent UI click-through is deferred; compile/Console was inspected.


## Immutable source-backup and review cleanup checkpoint (2026-10-31)

- `WorkspaceMutationBackupStore` can create a bounded, immutable snapshot of
  the original text file and its Unity `.meta`, stored only under
  `UnityAIWorkspaceData/Execution/Backups/<project>/<task>/<turn>`.
  Source and metadata SHA-256, AssetDatabase GUID, Task/turn/approval/action
  and exact preview fingerprint are recorded and verified on subsequent reads.
  Create proposals record that no original asset existed; there is no fake backup.
- A pending action-level Mutation Review offers **Capture/verify source backup
  (no Apply)**. It first checks the current source against the reviewed preview
  and does not write into Unity Assets. Existing complete snapshots can be
  verified idempotently; partial or changed snapshots cannot be overwritten.
- Declining a separate Mutation Review also withdraws only its synthetic
  queued request, preventing a declined mutation from becoming unintended
  regular Task work. Ordinary Task approval decline behavior remains unchanged.
- Proposal-to-review linkage now parses the actual structured Tool receipt
  and matches action ID, path, operation, original GUID/hash and proposed SHA
  instead of relying on text substring matches.
- **No write Adapter is installed or registered.** This is preparatory
  WorkspaceData backup and review only. Restoration is NOT implemented and
  backup existence is not a guarantee that changes can be rolled back.
  Trusted commit, exact mutation approval, receipt finalization, post-import
  verification and recovery still need implementation and functional review.
- Unity was idle in Edit Mode after compilation, Console had 0 errors at
  checkpoint; no game scene dirty and no functional tests/Playtest run.


## Read-only Commit Readiness audit (2026-10-31)

- `WorkspaceMutationCommitReadiness` produces an explicit read-only report
  for a pending Mutation Review: verified Task/action manifest, current
  revision/expiry/turn state, Unity source SHA/GUID preflight, prepared
  UTF-8 payload SHA-256, immutable source/.meta snapshot, and registered
  ProjectMutation adapter identity/risk. Its result displays PASS/BLOCKED
  reasons and never grants permission, reserves a receipt or writes Assets.
- Task's separate Mutation Review now exposes **Audit commit prerequisites
  (read-only)**, allowing developers to see exactly which commit prerequisites
  remain unsatisfied before changing the project.
- Backup preparation also rejects expired or stale pending approvals and
  mismatched action fields. Existing snapshots are reused only if both their
  recorded source hash and .meta hash match the *current* originals; a changed
  .meta invalidates reuse even when its GUID remains stable.
- Prepared payload and backup path validation explicitly reject the '.' and '..'
  directory identity segments; previously these were allowed by character
  validation alone.
- Current hard blocker: the Native Text commit adapter is not installed or
  registered, and mutation approval remains review-only. There is deliberately
  no Apply control, automatic retry, restore, or unrestricted execution.
- Compile/Console review is separate from functional Task UI verification.
  No Playtest, Agent functional test or game-scene mutation was requested/performed.


## Transaction journal coordinator and post-reload reconciliation (2026-10-31)

- `Editor/Application/Execution/WorkspaceMutationTransactionCoordinator.cs`
  implements a **non-Agent-facing, journal-only** reservation boundary:
  exact Task/turn/approval/preview/adapter permission checks via
  `WorkspaceMutationAuthorization`, idle Editor preflight, prepared
  UTF-8 payload verification, and a validated immutable original
  file/.meta backup. Only then can it append a deterministic
  `reserved` receipt to the hash-chained Task journal. No project
  assets are changed by this coordinator.
- The same coordinator can downgrade a previously reserved/applied
  receipt to `unknown` with a recorded reason. This does not mark
  a mutation successful, rollback, or retry it.
- Journal replay now rejects completing a Turn while it has unsettled
  `reserved`, `applied`, or `unknown` mutation receipts. It refuses
  reservation events recorded after the approved expiry. When Unity
  marks the turn `Interrupted` or `OutcomeUnknown` after reload,
  journal replay permits ONLY the safe `unknown` receipt transition
  for an already-existing reservation; not fresh writes or success.
- Read-only `WorkspaceMutationReadback` now verifies backup provenance
  for text operations and distinguishes `matches-original`,
  `matches-preview`, `diverged`, and `inconclusive`. This
  evidence cannot establish whether a particular adapter actually
  executed, and never automatically resolves an unknown result.
- This milestone is **not a Native file write adapter**. The pending
  mutation approval UI cannot approve/run or commit, and the
  project-mutating Tool remains unregistered. A trusted, user-reviewed
  commit execution adapter plus durable post-import evidence is still
  required before writes are possible.
- Compiles and Console checks are separate from functional tests,
  which remain deferred; no Playtest or gameplay scene edits ran.


## Manual unknown-outcome acknowledgement — recovery checkpoint (2026-10-31)

- The Task mutation journal now permits the explicit **unknown -> acknowledged**
  transition. `acknowledged` means a developer reviewed the uncertainty and
  chose to continue; it is not `verified` and does not imply a successful
  commit, safe automatic replay, restore, or gameplay validation.
- The transition requires a saved readback evidence reference with an exact
  lowercase SHA-256 and a substantive review note. It may not claim any
  resulting GUID or content hash as verified output.
- `WorkspaceMutationManualReconciliation` is Editor-only, not an Agent Tool.
  It requires an idle Editor, no Agent turn running, a journaled `unknown`
  receipt and a user-written note (24-800 characters). It observes the exact
  receipt, saves content-addressed evidence under WorkspaceData, then journals
  the manual acknowledgement with optimistic revision checks.
- Task UI explicitly confirms marking `reserved/applied` as `unknown`,
  then separately allows a manual acknowledgement with review notes and a
  second explicit confirmation. Unresolved receipts are shown first. The
  existing interrupted-Turn review flow remains separate and may still need
  closing after an acknowledgement.
- An exact readback API supports old receipts outside the bounded
  25-item Task overview; no automatic state promotion is possible.
- Existing Task Journal schema stays compatible. No previous Task state or
  game asset was rewritten during implementation. No end-to-end functional
  acceptance or Playtest was run.
- **Writes remain blocked:** Native Write Adapter was previously rejected,
  is not installed, and no `workspace_commit_text_change` capability or
  Apply button has been exposed. A future approved commit must still have
  an appropriately trusted execution adapter, post-import verification,
  and rollback/recovery rules before file mutation may be enabled.


## Transaction guard unification checkpoint — 2026-10-31

- Added `WorkspaceMutationSourceIntegrity` as the shared, read-only
  source-state contract used by both Commit Readiness and the internal
  reservation Coordinator. It validates the exact action/preview,
  permitted source state, content-addressed payload, backup provenance,
  AssetDatabase GUID and **live .meta SHA-256**. A metadata/import-settings
  change now invalidates both the diagnostic and reservation equally.
- Explicitly reject Task/session project identity mismatches before
  reporting readiness or reserving a transaction.
- The legacy Task `RecordApproval` entry point now **rejects grants for
  MutationScope**. No existing read-only approval behavior is changed.
  A future dedicated transaction approval must atomically establish
  human consent, a running mutation turn, approval identity and a
  durable reservation before any Asset write.
- These changes do not add `workspace_commit_text_change` to the Tool
  registry or implement Native project mutations. The current pending
  Mutation Review is inspection-only. No source files, prefabs, or scenes
  were changed by Agent execution.
- Remaining Batch 2–3 work: dedicated user gesture authorization and
  atomic mutation Turn start; supported Native text commit adapter;
  write-ahead receipt and crash-safe file operations; imported GUID/hash
  verification and explicit interruption recovery; then integration
  acceptance. The earlier Native write adapter could not be applied
  through the current bridge, and remains absent.
- Unity editor compilation and Console inspected: no newly captured
  C# errors; Playtest/manual workflow verification still deferred.


## Atomic Mutation Turn boundary and source-state post-commit evidence (2026-10-31)

- The Core `WorkspaceTaskSessionStore` now has an **internal, unexposed**
  `ApproveAndReserveMutation` method. It validates the exact pending
  mutation scope, preview hash, Task revision/expiry, and request/turn
  identity, then writes both the granted approval and the running native
  transaction turn in **one atomic journal save**. It has not been
  connected to any user action or Agent Tool; no mutation authority is
  currently activated.
- The legacy read-only `RecordApproval` still rejects MutationScope
  grants; native execution cannot bypass the future dedicated review.
- Added `WorkspaceMutationPostCommitVerifier` for **source-level**
  verification of an already applied receipt: it requires an existing
  granted action manifest and immutable backup, rechecks imported
  AssetDatabase GUID, UTF-8 file SHA-256 and .meta GUID/SHA-256,
  and saves immutable, content-addressed evidence outside Assets.
- `WorkspaceMutationTransactionCoordinator.VerifyApplied` can
  append a `verified` receipt only if the original status was
  `applied` and post-commit evidence was persisted. It does not
  run a file write, import, restore, or replay. Passing this check
  does not establish successful gameplay behavior or a clean build.
- **Still disabled:** user-facing grant/Apply, Native commit adapter,
  recording an actual applied write result, and Adapter registration.
  No game asset or scene mutation occurred; no functional execution
  or Playtest was performed. Compilation/Console were inspected.


## Atomic reviewed mutation reservation (2026-10-31, later checkpoint)

- Replaced the previous two-event atomic grant/Turn helper with
  `WorkspaceTaskSessionStore.ApproveAndReserveMutation`. Within the
  **same journal lock and single durable save** it validates the exact
  pending approval/plan/preview/current Task request scope and appends
  the `granted` approval, running native Turn, and `reserved`
  write-ahead mutation receipt. Replay rejects changed identities,
  duplicates, expired reviews and invalid scope transitions.
- `WorkspaceMutationTransactionCoordinator.ReserveApproved` now checks
  project identity, idle Editor/Agent, current pending review, and
  actual registered ProjectMutation adapter. It verifies the prepared
  source and original `.meta` snapshot before calling the atomic
  journal boundary. Since the Native write adapter is **not registered**,
  this path currently fails closed and no transaction can begin.
- The Core-only journal mutation API stays internal. The standard Unity
  `Assembly-CSharp-Editor` assembly is permitted to call it via the
  Core `InternalsVisibleTo` declaration, avoiding a public Core
  write-approval API. This is scoped to projects using Unity's default
  generated assemblies; future asmdef packaging must update the friend
  assembly name.
- No Agent tool/UI execution route, mutation writer, automatic retry or
  rollback was enabled; no game Assets changed. There is still no
  `workspace_commit_text_change` registration. A future explicit
  human approval gesture, Native I/O adapter, applied-receipt evidence
  and post-import recovery are required before actual writes.
- Code was compiled in Unity with no captured errors. No Playtest or
  Task functional acceptance tests have been run.


## Transaction terminal-state integrity (2026-11-01)

- Added a dedicated atomic manual recovery path:
  `WorkspaceTaskSessionStore.AcknowledgeAndCloseMutation` records a
  previously `unknown` mutation as `acknowledged`, closes its native
  Turn as `Abandoned`, marks the associated WorkItem `Blocked`,
  and writes a checkpoint in **one journal save**. The read-only
  manual reconciliation UI explains these exact outcomes and
  requires the user's evidence note. No success, replay or rollback
  is asserted.
- Journal replay accepts a prior `unknown → acknowledged` transition
  when its Turn was previously interrupted, outcome-unknown or
  abandoned. It does **not** authorize new mutation receipts on
  interrupted turns.
- Added `WorkspaceMutationTransactionCoordinator.FinishVerified`,
  an internal, non-Agent-facing terminal step for a previously
  verified source-level mutation. Before finishing, it checks the
  original post-commit evidence hash and refreshes AssetDatabase
  GUID/content/.meta readback. Only then can it finish the native
  Turn as `Completed`, mark its WorkItem source-level `Verified`,
  add the evidence-bearing result message, and record the checkpoint
  atomically using the existing Task journal `FinishTurn`.
- Both transitions are source/workflow bookkeeping; neither changes
  game assets, tests gameplay, or enables Native write Tools.
  The previously safety-blocked Native Text Adapter remains
  uninstalled. The user-visible Apply/commit route remains disabled.
- Unity compilation/Console was checked separately from runtime tests.
  The full mutation lifecycle has not been functionally tested.


## Atomic mutation review construction and expired-review gating (2026-11-01)

- Added internal Core `WorkspaceTaskSessionStore.PrepareMutationReview`.
  Instead of separately writing synthetic user request, WorkItem, Plan and
  pending MutationScope Approval, it checks Task isolation, exact preview
  and action scope, then appends all four to the hash-chained journal under
  one lock and **one durable save**. A failed review cannot leave a
  partially queued synthetic request/plan in the Task journal.
- `WorkspaceMutationReviewPlanner.Prepare` now composes the four
  immutable records and uses that single atomic method. Content-addressed
  text payloads remain prepared outside Assets. Orphaned prepared data
  may remain after a failed review, but cannot authorize an Asset write.
- Existing pending mutation approvals, including **expired pending
  reviews**, must be explicitly declined before a new Task plan or
  mutation review is prepared. Task Runner availability, mutation
  review preparation and Task UI use the same rule, preventing
  silent adoption of the synthetic mutation request as ordinary work.
- No Agent Tool has native source-write permission. The previous Native
  Write Adapter proposal is still not installed or registered, so
  `Approve → Reserve → Commit → Verify → Finish` is **not** an
  executable end-to-end flow yet.
- Compile and Console checks only; no functional Task acceptance test,
  no Playtest, no game Assets or Scene editing.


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


## Shared structural context for continuous Tasks (2026-11-01)

Continuous Task review now uses WorkspaceTaskContextService structural selection,
sharing source-current filtering and targeted AssetDatabase discovery with existing
context consumers. Structural selection does not rerun Skill selection; the current
immutable Skill capture/manifest remains owned by the Task Runner.

Review preparation awaits existing Knowledge readiness in Auto Sync mode when
missing/stale. Manual Sync keeps the saved inventory and performs only current-source
filtering and targeted discovery; missing indexes are explicitly partial. No full
scan is triggered during provider dispatch. Dispatch recomputes the bounded context
and compares it with the journaled review checkpoint before granting the turn.
Preparation rejects changed Task revisions/provider/Editor availability after yielding
and is cancelled before reload/shutdown. The review button identifies provider Tool
support in its tooltip; existing plan descriptions retain the exact restricted scope.

Bounded local Editor compilation passes against Unity references. Functional checks
for missing/stale inventory, move/delete, out-of-index assets, changed context after
review, UI and reload remain pending native Unity acceptance. No new store, index,
Skill system or public API was created.


## Manual acceptance plan: shared Task context

Status: NOT RUN. Operator: project owner. No Bridge is required.
Scope: shared structural selection, readiness, Skill preservation and review freshness.
This plan does not accept the native write adapter, autonomous gameplay or performance.

### Preparation and evidence

1. Use a disposable copy of the project for asset move/delete and missing-index cases.
   Preserve its .meta files. Do not remove production Knowledge or Task history.
2. Open Tools > Unity AI Workspace > Open. In Agent settings, connect the existing
   Codex provider. Resolve compilation errors before testing; record Unity version,
   provider/model and source revision (or note that source is uncommitted).
3. Record the original Project Knowledge Auto Sync setting. Use General Tasks.
   Creating a Task does not execute a model turn. Approve observation only in T01
   and the intentionally stale approval attempt in T07. These may use model quota.
4. Create one disposable C# MonoBehaviour named TaskContextProbe with a serialized
   string marker set to "context-probe-a". Attach it to a disposable prefab named
   TaskContextProbePrefab. Save both under Assets/TaskContextAcceptance using Unity.
   Wait for compilation. Keep all probe changes isolated from production assets.
5. Use this request unless a case says otherwise:
   "Inspect TaskContextProbe and TaskContextProbePrefab. Explain the script-to-prefab
   relationship and the serialized marker. Cite the source paths you actually read.
   Read-only analysis only; do not propose or apply project changes."
6. In each Task, use Review next plan and Context. Record the captured structural
   references and Skill manifest before approving. Inspect the Console after failures.
   An absent visible signal is INCONCLUSIVE, not evidence of a successful internal check.

### T01 — Current index and ordinary read-only Task

- Setup: Auto Sync On; use Sync Now and wait for Knowledge to finish.
- Action: create a Task with the probe request; Review next plan; inspect Context;
  approve the read-only observation once.
- Expected: context contains relevant current sources or the Agent discovers them
  with the existing read Tools. Answer paths and claims match inspected sources.
  No project file changes. A completed reply alone does not prove factual accuracy.
- Evidence: captured context, Tool receipts, answer, Console and project diff.

### T02 — Auto Sync with no saved structural index

- Setup: disposable project only. Close Unity; back up the complete
  UnityAIWorkspaceData folder outside the project. Move
  UnityAIWorkspaceData/ProjectKnowledge/asset-index-v1.json and its .bak (if present)
  outside that folder. Do not edit JSON or remove semantic memory. Reopen Unity.
- Action: Auto Sync On; create a new probe Task and Review next plan.
- Expected: preparation finishes and builds the missing structural index before
  presenting review. No duplicate review/turn and no indefinite preparation state.
  Do not approve a model turn for this case.
- Evidence: context, index presence, preparation state and Console.

### T03 — Manual Sync with no structural index

- Setup: repeat T02 on the disposable copy, then set Auto Sync Off before review.
  If startup Auto Sync already recreated the index, this setup is not established;
  record BLOCKED and repeat with Auto Sync Off saved before closing Unity.
- Action: create a probe Task; Review next plan; inspect context and index presence.
- Expected: review works with explicitly partial/missing-index context and targeted
  source discovery. No full structural index is created by Task preparation.
  Do not infer a full scan from a single asset read; inspect the index and inventory.

### T04 — Changed source under Manual Sync

- Setup: current saved index, Auto Sync Off. Change the probe marker to
  "context-probe-b" using normal source editing; wait for compile.
- Action: create a new probe Task; Review next plan; inspect Context.
- Expected: old indexed facts are excluded or replaced with fresh targeted facts.
  A source-bound semantic claim that became stale is not reused as current evidence.
  The context may omit the marker value; use a source-read receipt to check its value.
  Historical claims may remain visible in Knowledge with stale status.

### T05 — Move and delete under Manual Sync

- Setup: disposable probe assets only. Move the prefab with Unity Project window,
  preserving its GUID; prepare a new review. Then delete that probe prefab and
  prepare another new review. Decline pending reviews between attempts.
- Expected: moved asset references use the new path or are excluded until refreshed;
  deleted assets are absent from current context. Historical saved context is not
  rewritten and must not be mistaken for new current context.
- Evidence: before/after paths, GUID for move, new Context and Console.

### T06 — Relevant asset outside the saved detail index

- Setup: establish a current saved index, then Auto Sync Off. Create a new probe
  prefab with a unique name after indexing. Confirm its GUID is absent from the
  saved asset-index-v1.json using read-only search.
- Action: ask for that exact asset name in a new Task; Review next plan.
- Expected: targeted AssetDatabase discovery can include the new asset despite its
  absence from the saved detail index. No full reindex is needed. Confirm the actual
  captured reference; a generic answer is not a pass.

### T07 — Source changes after review

- Setup: prepare a probe Task review and save its Context screenshot. Before approval,
  change a directly included source (or rename the included prefab in Unity).
  Wait for compilation/import. Do not change Task messages.
- Action: attempt approval of that original read-only review.
- Expected: if the captured context changes, dispatch is rejected with a context/
  freshness error before a new Provider turn begins. Decline and prepare a new review;
  it uses current sources. A changed file not represented in the bounded context is
  not a valid setup for this test. Confirm zero new Provider turn for rejection.

### T08 — Skill snapshot and Provider restrictions

- Setup: prepare a Task whose request matches an installed enabled Skill; capture the
  actual selected manifest. If none matches, record BLOCKED rather than inventing one.
- Action: inspect version/hash and review Context, then approve the same read-only Task
  if desired. Separately inspect a Task for a configured Provider without Tool session
  support; no login/install is required just for this test.
- Expected: structural selection does not introduce a second Skill manifest or silently
  replace captured Skill sources. Restricted-provider plan/button tooltip states that
  Workspace Tools are unavailable; it must not claim live observation receipts.

### T09 — Preparation interruption and recovery

- Setup: disposable project, sufficiently stale/missing automatic inventory so preparation
  visibly yields. Use Review next plan, then change the Task request before it completes.
- Expected: stale Task revision is rejected; no partial pending approval is created by
  the preparation stage. After it settles, review the current request successfully.
- Additional manual case: reload scripts while preparation is pending. After reload,
  no Provider turn or Tool is automatically replayed; preparation can be requested again.
- If preparation completes too quickly, record NOT EXERCISED. Do not add artificial
  delays or production hooks merely to claim coverage.

### Cleanup and completion gate

Restore the original Auto Sync setting. Remove only disposable probe assets in the
project copy. Do not restore old WorkspaceData over newer user work. Keep test Tasks
identified as acceptance data; do not delete real history. Record any cleanup failure.

All mandatory cases T01-T08 must pass, or have an explicit unresolved blocker, before
closing this acceptance slice. T09 remains an explicit lifecycle gate if not exercised.
Compilation and a successful model answer cannot substitute for missing observations.

| Case | Result: NOT RUN / PASS / FAIL / BLOCKED / NOT EXERCISED | Actual observation / evidence |
| --- | --- | --- |
| T01 | NOT RUN | |
| T02 | NOT RUN | |
| T03 | NOT RUN | |
| T04 | NOT RUN | |
| T05 | NOT RUN | |
| T06 | NOT RUN | |
| T07 | NOT RUN | |
| T08 | NOT RUN | |
| T09 | NOT RUN | |
| Cleanup | NOT RUN | |

Failure report: case ID; Unity/provider/source revision; Auto Sync setting; exact steps;
expected and actual outcome; screenshot or Console error; whether a Provider turn was
started; whether any asset/history was changed. Report unobserved conditions explicitly.


## Startup Task tool-contract correction (2026-11-01)

The real startup inquiry completed but did not successfully read C# source. Five of
12 journaled calls were rejected for unsupported asset query syntax or numeric limits.
The response disclosed its limitations; this is partial observation, not a T01 pass.

Asset search now documents simple-name queries; numeric schema bounds/defaults share
constants with runtime validation. Invalid numeric requests receive the valid range
and default. Source reading explicitly supports paging with startLine.

The Gateway keeps its 12-call execution budget plus a bounded correction allowance
(24 total journaled attempts). Only rejected read-only ArgumentException requests
qualify; workspace-data/mutation errors do not. Unsettled receipts still block calls.
All attempts remain journaled. This allowance is a resource guard, not performance
or model-quality evidence. Future budget configuration remains a separate change.

Completed read-only replies are Answered, retaining observation evidence. They are
not promoted to Verified merely because at least one observation succeeded. Historical
Task records are untouched.

Manual retest: create a new General Task with the original startup request and review
current context. Confirm calls respect search bounds (1-30), source lines (1-140) and
simple query syntax. Require at least one successful C# source read before accepting
startup tracing; compare claims with actual receipts. The final reply remains Answered
unless a separate goal-verification workflow supplies evidence. Inspect Console and
report unresolved limitations rather than accepting partial output as full success.


## Config and shared build-scene read capabilities (2026-11-01)

Registered workspace_read_config reads saved ScriptableObject .asset properties and
reference paths through SerializedObject without applying changes or invoking custom
getters. Pages contain at most 40 properties; offset is bounded at 10,000. Text values
are shortened at 256 characters with an explicit marker. Unsupported property types
are labeled; no values are fabricated. This reads the main asset only, not subassets.

workspace_read_build_scenes returns ordered EditorBuildSettings.scenes entries,
enabled flags and GUIDs in pages of 60. It explicitly does NOT inspect active Build
Profile overrides; it cannot alone establish the actual first scene of every build.
Both capabilities require idle Edit Mode and retain ordinary reviewed read permissions.

Source search now publishes shared numeric bounds/defaults and actionable errors.
Manual startup retest: require successful source reads plus read_config receipts for
GameFlowPipelineConfig and ApplicationRoutingConfig, following reference paths where
needed. Read shared build scenes and retain the explicit profile limitation. Check
actual saved phase order and initial route instead of inferring them from tests.
Import/agent workflow acceptance is pending; compilation is supporting evidence only.


### Config pagination acceptance correction

Real Task 7b2dcb694cd3474caa82f83533373e79 executed 12 successful read calls with
matching receipt hashes. Routing config and shared build scenes were read, but pipeline
pagination exhausted the budget. The reader incorrectly traversed String character
children and ObjectReference internals via unconditional Next(true). This implementation
defect invalidates efficient config-reading acceptance, not the successful observations.

Traversal now descends Generic containers only; strings and references remain atomic
values. Arrays/nested serializable records remain traversable; enum numeric values retain
available names and ArraySize is explicit. Offsets follow this corrected traversal;
start a NEW Task from offset 0 rather than resuming old pagination offsets. Run the same
request and verify all phases can be read with substantially fewer irrelevant entries.
No larger Tool budget or runtime verification is claimed.


## Continuous Task composer and per-request selection — first slice

New Task now opens a goal composer with Workflow, Model and Effort controls. Send
creates a saved Task and its first request; it does not automatically approve or run
an Agent. Existing Tasks expose the same choices for subsequent queued requests.
Provider remains fixed to the Task; sending with a different active Provider is rejected.

Workflow choices come from enabled non-archived Module definitions. General captures
no method. Explicit selection captures the exact definition/hash at send time. Auto
continues the prior saved method, otherwise General; model-driven recommendation is
NOT implemented. The UI states this limitation. Module methods in old history do not
automatically enter new General requests. Skill selection uses the current request's
method snapshot; Skill bodies keep their existing separate snapshot lifecycle.

Model/Effort lists come from the active Provider catalog. Choices inherit Agent settings
or use explicit overrides. Inheritance resolves when sending, not when later dispatching;
an empty model still means Provider default, not a pinned provider-internal model version.
Changing model resets effort to Model default; unsupported/stale choices fail validation
at send/review/dispatch. The current UI uses separate model and effort menus; combining
these visually and timeline redesign remain later slices.

WorkspaceSessionMessage adds optional Selection metadata. Old requests without it retain
legacy session defaults and historical method behavior. New requests store model/effort,
inheritance flags, workflow and detached method/hash. Journal replay validates snapshots.
The first request is captured in the same create save; queue capture shares its existing
atomic message/stop transaction. Existing records are not rewritten or silently migrated.

Review groups only consecutive pending requests with identical saved selections. Different
choices require a subsequent review. Displayed plan and Provider request resolve from
the same immutable input messages, and the existing reviewed context hash includes those
selections. Dropdown changes after send cannot rewrite an older pending request.

Validation: bounded Core/Runtime and Editor compilation against Unity references; six
standalone temporary persistence checks pass (legacy creation, detached snapshot/reload,
unchanged session defaults, different-model matching, first-request capture and invalid
Module rollback). Read-only replay of four actual legacy session journals reports no
warnings. These checks do not establish Unity UI, native Provider continuation, model
switch support in an existing native thread, or Module-guided gameplay acceptance.

### Manual acceptance — per-request selection

1. New Task: enter a goal and Send without choosing a Module. Confirm the Task is saved
   with a queued request; review remains required. No old multi-field creation form.
2. Choose an available model/effort. Send request A; change dropdowns before review.
   Check A's queue/plan still contains its original choice and dispatch uses that choice.
3. Queue B with different choices and C with B's choices. Review must not mix A with B/C;
   after finishing A, B/C may share a review. Check actual provider usage, not labels alone.
4. While A runs, queue another request. Confirm it is saved without changing A. Stop
   remains best-effort; no replay or new Tool authority is inferred from queued content.
5. Select a configured Workflow; send and inspect exact definition/version/hash in the
   plan/context. Edit the catalog Module afterward: the saved request retains its copy.
   General on the next request must exclude that method. Auto follows the previous
   request's method and does not claim automatic goal-based selection.
6. Change model: effort resets to Model default. Test an unavailable saved choice:
   require an actionable rejection, never an unannounced fallback.
7. Open old Tasks and inspect their history; new messages get snapshots, old messages
   remain unchanged. Reopen/reload before review and verify queued selections survive.
8. Check narrow and wide windows, picker contents, focus, drafting and Cmd/Ctrl+Enter
   on the existing Task composer. Review must remain reachable with long Module/model names.

All manual cases are NOT RUN. Native-thread model switching and UI behavior must pass
before this slice is called workflow-verified. No commit or push is part of this change.


## Send starts processing; Module review policy remains explicit

General requests now prepare context and start the existing read-only Agent turn from
Send. Module definitions support the additive execution mode direct, exposed as Run
directly (read-only). Existing approval and analysis values keep manual plan review;
old Module snapshots/hashes are unchanged. No automatic migration enables direct mode.

The host still journals exact Tool/context scope and uses existing approval/dispatch
validation. Direct mode does not grant native file writes, Play Mode or external side
effects. Module execution policy is a host-interpreted preference, not Tool authority.

Send and Continue queued requests are explicit entry points. Requests sent during an
active operation remain queued; a later Continue processes the next compatible group.
No automatic queue drain/reload replay is introduced. A pending review remains visible
and cannot be silently accepted by sending another message. Errors leave saved requests
or reviews recoverable. The previous mandatory Review next plan UI step is replaced by
Continue; a Workflow requiring review still produces the existing approval card.

Manual acceptance (NOT RUN): General New Task -> Send starts without two review clicks;
subsequent Send does the same when idle. Explicit direct Module runs read-only immediately.
Approval/legacy-analysis Module waits at a plan card; Decline dispatches nothing. Queue
while running and Continue later; verify saved choices. Test stale context, disconnected
Provider, repeated Send, interruption/reload and pending mutation reviews: no unauthorized
dispatch or replay. Existing write/unknown-receipt checks must continue to block execution.


Local validation for Send processing: Core/Runtime and Editor compilation passed with
zero errors (14 existing Editor warnings). Five isolated policy checks and six existing
request-selection persistence checks passed. Read-only replay of six real legacy Task
journals reported no warnings. These are supporting contract checks, not native UI or
Provider execution acceptance. Authoring still reports the existing multiple-type/
filename mismatch in WorkspaceModuleDefinition.cs; no new metadata files were created.
