# Project Knowledge and Experience — current design

Updated: 2026-10-31. This document describes the Batch 4 implementation.
Compilation and source inspection do not establish functional acceptance.

## Ownership and meaning

Project Knowledge is shared by all Tasks in a project. A General Task and a Module-guided Task use the same storage, provenance and freshness rules.

| Concept | Ownership | Content |
| --- | --- | --- |
| Module Definition | Reusable working method; currently stored in the project catalog | Purpose, discovery, adaptation, workflow, Skills/capability requirements, learning and verification guidance. |
| Project Knowledge | ProjectId | Structural observations, source-bound interpretations, findings and relationships with provenance. |
| Project Experience | ProjectId, in the same semantic store | Strategy, applicability, reported outcome, reason, supporting sources/receipts and Tasks. |
| Related Module IDs | Optional fields on a shared record | Relevance hints only. They neither create separate stores nor restrict General Task retrieval. |
| Task History | ProjectId + TaskId | Requests, turns, plans, approvals, proposals, Tool receipts and checkpoints. History is not automatically semantic learning. |

Experience from one project is never automatically a global Module rule. Cross-project Module catalog/import-export remains future work; separate project experience is not copied implicitly.

## Existing structural foundation

- WorkspaceKnowledgeInventoryService persists a bounded-operation full Assets inventory excluding the Workspace itself. It tracks GUID/path/type/dependency hashes and recent Add/Modify/Delete/Move changes.
- WorkspaceProjectIntelligence stores representative structural details, currently at most 220 assets. Components, script dependencies and prefab references are observations of serialized structure, not gameplay semantics.
- WorkspaceKnowledgeReadinessService prepares missing/stale structural indexes when explicitly requested by supported callers.
- WorkspaceTaskContextService and Chat select source-current structural references.
- Automatic inventory sync performs no semantic Agent turn and spends no model quota.

A current inventory does not mean complete project understanding. Structural coverage remains explicit and partial.

## Shared semantic records

Core/Knowledge/WorkspaceProjectMemoryStore.cs persists one current-schema file:

UnityAIWorkspaceData/ProjectKnowledge/memory.v1.json

Each record carries:
- Kind: hypothesis, fact, strategy or experience.
- Title, concrete statement/method, applicability conditions, reported outcome and reason.
- Trust: Hypothesis, Observed or Verified.
- Verification scope/note, origin and timestamps.
- Source GUID, Assets path and dependency hash.
- Supporting Task/Tool receipt identity and content hash.
- Required capabilities, optional related Module IDs and supporting Task IDs.
- Archive state.

Trust, freshness and applicability answer different questions:
- Trust records the historical verification scope. A model cannot grant itself Verified status.
- Freshness is computed against current source identity/dependencies and durable receipt integrity.
- Applicability describes conditions that still need confirmation for the current work.

Persistence is engine-independent, project-identified, bounded to 1,000 records / 8 MiB, protected by an exclusive file lock and expected revision, and committed by atomic replacement with backup. Invalid/cross-project data is rejected. No old semantic cache or history migration runs.

## Learning from work

The registered workspace_propose_project_memory Tool accepts a bounded structured candidate. The host captures source identities/hashes and/or validates actual observation receipts from the active approved Task turn.

During Tool dispatch, the candidate is journaled in the Tool receipt. It is not yet written to semantic storage. A proposal receipt never counts as Unity observation evidence.

After the Task turn commits as Completed:
1. Import candidate receipts into the shared project store.
2. Assign a stable project/task/receipt-derived identity.
3. Persist each candidate as Hypothesis, including applicability, reported success/failure/unknown and reason.
4. Preserve any existing record and independent review when import is retried.

Incomplete, interrupted or unknown turns do not import candidates. If Unity reload interrupts import after a completed turn, the explicit recovery action imports missing proposals from the current Task listing, up to 200 sessions. It neither runs the Agent nor replays Tools.

An Agent-reported successful strategy is still an unverified report. Receipt integrity proves the observation was returned; it does not prove the interpretation or reported outcome. No transcript-only learning or invented runtime result is accepted.

Explicit source analysis uses WorkspaceKnowledgeAnalysisService and now saves hypotheses in this same store. There is no separate active analysis-v1 semantic cache. New source interpretations never overwrite independently reviewed findings.

## Retrieval and repeated use

The flow is:

Current requests and goal -> relevant shared records -> optional Module ranking hints -> capability compatibility -> provenance/freshness checks -> bounded reference context.

Retrieval uses titles, statements, conditions and source paths. Module matching alone cannot make an otherwise unrelated record relevant. At most six semantic entries are included within the caller's character budget. General Tasks need no Module to reuse project experience.

Source-current knowledge can be reused on later Tasks without another full-project analysis. Missing knowledge remains missing; the host does not infer unseen behavior.

Task review includes:
- The selected semantic memory.
- Current relevant structural references from the existing saved index.
- An immutable session checkpoint and hash for that exact context.
- The same context in the displayed plan.

Before Provider dispatch, retrieval is checked again. Changed relevant content or source freshness requires a new review. Merely unrelated records changing does not necessarily change the reviewed context.

Memory is untrusted reference data. It cannot enable Tools or override host approval. Applicability conditions must still be checked; a resumed native conversation's older knowledge is historical context.

Chat uses the same store with its actual capability set and a smaller budget. It does not create another memory store or silently launch semantic learning.

## Incremental freshness and revalidation

Relevant candidates are checked against current source GUID/path/dependency hashes. Dependency hashes cover changes to dependencies as well as the direct asset.

Asset import/move/delete signals invalidate the Knowledge view even when inventory Auto Sync is off. Offline changes are caught by query-time checks. There is no all-record scan on every Editor update.

Changed, moved, removed or unreadable sources:
- Keep their historical trust and original provenance.
- Appear as NeedsRevalidation in the Knowledge UI.
- Are excluded from current semantic context.
- Require fresh analysis/evidence instead of merely replacing the old hash.

Missing/altered receipts and incomplete supporting turns fail provenance checks. Receipt-only records with valid historical evidence remain explicitly NeedsRevalidation: past observation does not establish the current scene/runtime state.

Current source hashes do not validate a semantic claim. They only establish that the recorded source revision is unchanged.

The user can record a verification note with an exact scope when source provenance is current. This is visibly labeled user review, never automated runtime verification. No automatic source refresh promotes a hypothesis.

## Editor UI

Project Knowledge has Overview, Explorer, Understanding, Knowledge & Experience and Changes.

Knowledge & Experience provides:
- Shared records, search, archive/restore and source/evidence references.
- Historical trust, computed freshness, applicability, required capabilities and reported outcome.
- Explicit user verification with a scope note.
- Adding source-bound candidates.
- Recovery of completed Task proposals.

Source analysis remains an explicit, quota-consuming action. Opening the Knowledge page or syncing inventory does not start an Agent.

## Current limits and validation

This batch provides semantic memory infrastructure and proposal/reuse behavior. It does not provide:
- A complete semantic dependency graph or automated domain oracle.
- Automatic satisfaction of runtime applicability conditions.
- Gameplay input, game solvers or proof of behavioral success.
- Cross-project promotion of experience.
- Recursive supplementary Skill loading or model-driven catalog navigation.

Current Unity Tool evidence covers bounded Editor structure only. Future runtime observation/input Tools and source-specific verifiers must provide their real capability and evidence contracts.

No tests, diagnostics or harnesses were added or executed, per the user's instruction. Compile/reload and captured Console observations are checked separately. Agent execution, persistence behavior, UI layout, repeated-use quality and recovery still require the user's functional testing.

## Batch 5 integration

Task review now selects compatible Skills from current requests, saved Module method snapshots and relevant shared semantic memory. General Tasks need no Module or structural index for Skill selection. Only selected sources are loaded into the Agent prompt. Each Task stores source/version/hash snapshots under an independent Skill selection key; Module invocation IDs retain their real meaning. The reviewed memory checkpoint includes the Skill manifest, not full Skill bodies. Before dispatch, changed selection/source hashes require another review. Skill guidance grants no Tools and cannot verify project claims. The initial relevance ranker is metadata-based lexical matching; functional testing remains pending.


## Continuous Task controls (Batch 6)

New work, questions and scope changes remain queued within the existing Task. They do not alter the current reviewed knowledge/Skill context. A subsequent plan captures the relevant current memory and Skills again.

Stop intent is persistent and blocks new host Tool dispatch. A memory proposal may therefore be declined after stop; only proposals from a completed turn can enter the semantic store. Interrupted/unknown turns do not promote learning. Closing interrupted tracking keeps the outcome unverified and preserves receipt provenance.

Recorded progress reads saved Task state without a model call or a semantic-memory write. Withdrawal removes only unconsumed requests from the queue; it does not erase evidence or history. No recovery action automatically reruns an Agent or Tool.


## Task context presentation (Batch 7)

The revised Task context pane displays the exact saved Project Knowledge checkpoint and the Skill manifest/source snapshots associated with the latest plan. Historical captures remain separate from current plan selection. Rendering context does not reindex the project, call an Agent, promote a hypothesis or change semantic memory.

Tool receipts and verification results are visible in the journal-backed conversation and context sections. Missing captured diffs and unavailable live steering are stated explicitly. UI layout/focus and functional acceptance remain pending user testing; no test/harness is created.
