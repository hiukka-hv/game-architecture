# PlayerProgress (P2 local foundation, incomplete module)

This module is not yet installed in Game composition. Existing save keys are
unchanged. Identity, cloud execution, scheduling and Diagnostics integration are
still campaign work, not features supplied by this local slice.

Ownership direction was corrected on 2026-09-30. `PlayerProgressSession` now owns
one active immutable section set; `PlayerProgressLocalSession` remains its durable
journal. Ordinary data declares a type and rules, not a handwritten binding,
repository or lock. The inactive MissionProgressBinding experiment and its helper
APIs were removed; existing gameplay repositories and saves are unchanged.
Feature business logic and schema validation remain Game-owned. Real Game and
Diagnostics cutover is still pending under section 2.1 of the campaign plan.

## Typed local session

1. Define each ordinary section with `PlayerProgressDataDefinition<TData>`: stable
   ID, schema, explicit default factory, pure validation and optional migration.
2. Register these definitions in one `PlayerProgressRegistry`, supplying the
   existing `ISaveSerializer`, a decoded-payload budget and cross-section validator.
   A validator can use `registry.Read(snapshot, definition)` for typed checks.
3. Construct one `PlayerProgressSession` with that registry, confirmed local
   profile and borrowed `IVersionedSaveService`. Construction seals registration;
   composition must ensure one writer per profile, without a global singleton.
4. `OpenAsync()` loads existing valid data. `NotFound` is a decision point, not an
   empty player's progress. Only an explicit `OpenAsync(initializeIfMissing: true)`
   permits defaults, and only for a missing journal. Never choose this flag merely
   because cloud lookup failed or identity is unresolved.
5. Capture `BeginEdit()`, read detached values, change them and explicitly `Set`
   them back. Commit once with an explicit `persistBeforePublish` choice. A stale
   or foreign-session draft cannot overwrite newer state. Failure/cancellation
   consumes the submitted draft; retry from a fresh baseline.
6. Await `FlushAsync()` for noncritical dirty changes and `CloseAsync()` before
   switching profiles. A failed close flush refuses closure, keeps dirty state
   available and allows retry; callers must not open the next writer on failure.

Example (definitions are registered once at composition):

```csharp
PlayerProgressDraft draft = progress.BeginEdit();
InventoryData inventory = draft.Read(inventoryDefinition);
inventory.Coins += reward;
draft.Set(inventoryDefinition, inventory);
PlayerProgressCommitResult result = await progress.CommitAsync(
    draft, persistBeforePublish: true, cancellationToken);
```

The draft owns serialized immutable sections, not mutable DTOs. `Set` captures
bytes immediately; later edits to the input, nested collections or returned
values cannot change authoritative state. Serialization must faithfully preserve
the registered DTO, produce detached decoded values, and be safe for the calling
threads. This is a trusted composition contract, not arbitrary type discovery.
Validators/migrations are pure: callback mutations are not a supported edit path.

`Read` decodes just the requested section; it does allocate a detached DTO. Do not
call it every frame. Refresh feature-owned derived views on session/revision
changes. Use a captured draft's Revision and reads for a coherent multi-section
view; separate live Read calls may straddle a commit. There is no zero-allocation
or device-performance claim. Unchanged immutable section bytes are reused.

Runtime `Revision` is session-local. `DurableRuntimeRevision` identifies the
runtime revision represented by the latest local checkpoint; `IsDirty` reports
the gap. `DurableCheckpoint.Revision` counts journal writes independently, and
its AcknowledgedRevision is the separate cloud acknowledgment clock. Neither
runtime revision nor local initialization is evidence of a cloud upload.

Critical commits validate the complete candidate, persist it and its pending
metadata, then publish one state reference. A late cancellation after storage
success cannot abandon that publication. Noncritical commits publish without I/O
and stay dirty until flush. Unknown sections round-trip opaque. Existing saves
with missing required sections require an explicit upgrade, never defaults.

Open/commit/flush return explicit expected statuses; validation detail is in
Preparation, and journal load rejection in LoadStatus. Cancellation and I/O
exceptions propagate. Programming errors (unregistered definitions, duplicate
registration, use before open or repeated draft submission) throw. There is no
callback/event ordering needed for correctness and no network call under the gate.
Whole-profile import/restore is not exposed as a hot-swap API in this slice; the
future route owner must quiesce and rebuild gameplay at a safe boundary.

## Local ownership

Create a `PlayerProgressProfile` from a confirmed environment, identity authority,
subject and kind. Identifiers are case-sensitive and not silently trimmed. The
versioned length-prefixed hash produces a safe storage key; it neither encrypts
data nor authenticates ownership. Guest and QA subjects identify the local copy,
not the account from which data was imported.

The lower-level `PlayerProgressLocalSession` owns one immutable profile and a serialization
gate. Supply the existing `IVersionedSaveService` and a positive total decoded
section-payload limit. The coordinator must enforce one live writer per profile.
Do not create another session while an old write for that profile is unresolved.
When using `PlayerProgressSession`, do not also construct this lower-level writer
for the same profile: the runtime owner creates and exclusively owns its journal.

`OpenAsync` distinguishes missing, valid, corrupt, newer-schema and missing
migration outcomes. Only missing/valid journals enable checkpoint writes.
Corruption or incompatible data is not permission to replace it with defaults.
The raw-byte prototype has been replaced, not retained as a second write path.
There are no consumers or persisted prototype saves to migrate.

## Snapshots and pending state

A snapshot has a unique ID and up to 128 unique immutable sections. Each section
has its own schema version and opaque bytes; Game owns the meaning, migrations,
required sections and semantic validation. Unknown sections survive local
round-trip unchanged. This does not authorize their application to runtime.

`CheckpointAsync` stores the whole snapshot, local revision and cloud baseline
together through Save's existing versioned/checksummed envelope. There is no
separate pending flag file. Unchanged section content skips the write. Failed
storage commits do not publish a new Current checkpoint.

Capture the immutable checkpoint for an upload. Only a confirmed provider commit
may call `AcknowledgeAsync` with that exact session-bound checkpoint and its
returned revision. A newer local checkpoint remains pending. Another session's
token, duplicate acknowledgment or changed cloud base is rejected. An ambiguous
network outcome is NOT success: the future coordinator must reconcile it first.

Cloud knowledge (present/absent/unknown), durable in-flight upload intent and
conflict resolution remain P3 work. A missing cloud revision does not grant
permission to create or overwrite cloud data.

## Preparing feature data

`PlayerProgressSnapshotPreparer` performs structural/schema preflight, explicit
Game-supplied migrations and section validation, then a required whole-snapshot
validator for relationships between sections. Section rules declare a stable ID,
current schema, whether the section is required, and pure validation/migration
callbacks. Optional missing sections do not manufacture defaults. Unknown sections
are retained; this is not permission to instantiate or apply their data.

Preparation returns a status and either a complete immutable candidate or no
snapshot. It never writes storage or invokes runtime owners. Changed schemas get
a new snapshot ID; unchanged valid snapshots retain their identity. The original
candidate remains available if migration or validation fails. Payload limits are
checked before callbacks and after migration. Cancellation remains cancellation.

Callbacks must be deterministic, bounded, side-effect-free and must not access
Unity objects or credentials. Return a short safe message for invalid data; do not
include payload contents or secrets. Unexpected programming exceptions propagate;
argument/format/invalid-operation rejection is reported without exception text.
This API cannot prevent a caller-authored callback from violating that contract.

The runtime session rechecks draft identity/revision and publishes a complete
prepared section set. The future route coordinator must still quiesce gameplay
for profile replacement. Preparation success alone must not enable a new account.

## Close and safety boundaries

Await `CloseAsync` before replacing the writer. Close is repeatable and rejects
queued/new operations while draining an already-started commit at the old key.
It borrows Save and does not dispose or clear it. The caller must check its
active-session identity before applying a result: closure can race after a
local check. Current is durable local state, not proof that runtime owners have
applied the data or that the account is authenticated.

The payload limit bounds decoded section content, not the physical file before
the borrowed Save implementation parses it. Untrusted QA/cloud import therefore
requires a separate bounded ingress check. Checksums detect accidental corruption;
they do not prove economic integrity or purchase entitlement.

## Verification boundary

The typed-session fixture and existing journal/preparation fixtures passed 58/58
on a standalone CLR NUnit host (24 session cases). A later current-source Unity
request ran those fixtures and the existing Game reward fixture: 77/77 passed,
with all four affected assemblies present and zero compiler errors or warnings.
This includes the real Save module's envelope/checksum implementation, but
storage remains in-memory and the serializer is test Newtonsoft JSON. It does
not establish a Game scene, device, cloud or production serializer workflow.
The API ledger preserves request identities and remaining acceptance boundaries.

The focused fixture uses the actual Save module with in-memory storage and a
test JSON serializer. It covers profile isolation, close/drain, cancellation,
byte ownership, unchanged saves, revision acknowledgments, reopen, checksum/schema
rejection and unknown section preservation. It does not certify Unity JsonUtility,
physical-disk recovery, real process termination, IL2CPP, cloud or device behavior.

See `Documentation/PlayerProgressPlan.md` and the public API ledger for current
evidence and remaining work.
