# PlayerProgress

PlayerProgress owns typed local sessions, durable checkpoints and pending upload
journals. Game integrates guest startup, account switching, whole-game cloud
save/load (including settings), route-init restoration and provider-owned QA
lookup. Authentication and cloud transports remain separate adapters; the domain
journal itself performs no network requests. Implementation does not imply that
all providers, platforms or recovery paths have completed acceptance; consult the
Game guide and dated verification records for those boundaries.

`PlayerProgressSession` owns the active immutable section set and its one
`PlayerProgressLocalSession` journal. Ordinary data declares a type and rules;
feature business logic and schema validation remain Game-owned. Do not construct
a second journal writer beside a live typed session.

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
the gap. `DurableCheckpoint.Revision` counts changed snapshot checkpoints independently, and
metadata-only journal writes do not increment it. AcknowledgedRevision is the
separate cloud acknowledgment clock. Neither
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

Schema 2 stores the latest checkpoint, its exact cloud reference and at most one
pending upload together. Opening schema 1 validates and preserves its existing
local data and legacy acknowledgment history without writing the file. The next
successful journal mutation writes schema 2. A legacy cloud token is not a complete
candidate reference: `IsCloudBaselineUnresolved` blocks new upload preparation.
Newer, corrupt, foreign or mismatched outer/inner schemas remain read-only.

## Durable upload preparation

Use these operations through the live `PlayerProgressSession`; its journal API
exists for lower-level composition and tests, not a second concurrent writer:

1. Capture `DurableCheckpoint` and encode that exact snapshot. The caller owns
   codec/schema validation, authenticated identity, bounded discovery, candidate
   selection and fresh random operation IDs. Local profile kind is not proof of
   authentication. Do not upload a newer runtime snapshot with an older checkpoint.
2. `PrepareUploadAsync` captures the checkpoint's revision, candidate/operation/
   snapshot IDs, profile key, exact envelope bytes and their SHA-256 hash. Supply
   the full current `CloudReference` for an update; omit it only for an eligible
   first create. Guest and QA profiles cannot prepare uploads. Only one pending
   operation may exist. Envelope bytes must be nonempty strict UTF-8 and at most
   128 KiB; future transport framing/escaping needs its own bound.
3. `BeginUploadSubmissionAsync` accepts only the original live preparation object.
   It commits `MayHaveSubmitted` before returning a `PlayerProgressUploadSubmission`.
   Call `TryAcquireSend` immediately before the provider request; it succeeds once.
   Closing revokes unused capability. Caller/provider still owns draining a request
   already acquired; local close is not cancellation of a remote write.
4. Lost response or process restart retains the exact pending bytes. All restored
   states, including `Prepared`, grant no submission capability. Later local saves
   remain available and preserve the older upload. `ObserveUploadAsync` records
   matching operation and payload presence as `PayloadObserved` without acknowledging
   it, clearing the operation, permitting a resend or granting mutable reuse.
5. Only a settled provider completion may call `AcknowledgeUploadAsync` with the
   original acquired live submission, matching operation ID and exact response
   reference. Caller must establish that provider completion/replay boundary; this
   journal does not prove it. It acknowledges only the captured revision, retaining
   newer local progress. On local write failure the same completion can retry local
   acknowledgment, never acquire a second send. A restart requires reconciliation.

The legacy `AcknowledgeAsync` signature remains for existing local-contract
consumers but rejects a pending upload or explicit candidate baseline. New cloud
code must use the submission API; the legacy method cannot resolve an ambiguous
creation. Automatic recovery, explicit manual recovery, authenticated cloud
coordinator, conflict resolution and scheduling remain unimplemented.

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

## Cloud envelope codec v1

The internal `UnityCloudSaveEnvelopeCodec` in the Unity adapter converts snapshots
and exact historical references into a bounded Cloud Save string value. It uses
an explicit Systems.PlayerProgress dependency; the domain remains independent of
Unity and JSON packages. The codec is not registered as a gameplay or network service.

The caller supplies the expected Player profile and provider key. Decoding rejects
mismatched identity, unsupported format versions, duplicate/unknown fields, invalid
JSON or Base64, duplicate section IDs, and foreign/repeated/direct-self references.
The combined parent/selection limit is 32. A historical candidate/snapshot identity
may occur only once across both lists, even if its hash or lock differs. An older
snapshot on the same candidate remains valid. Global ancestry and conflict decisions
remain the reconciliation owner's responsibility.

Encoding orders fields, sections and references deterministically. Decoding preserves
the admitted string and hashes its exact strict UTF-8 bytes without reserialization.
Both raw bytes and the outer JSON string value must fit 128 KiB; decoded section
payloads also obey the caller's Game budget before Base64 allocation. A strict syntax
pass bounds depth (16) and tokens (8192) before building the JSON tree. Failure returns
a status with no partial envelope; it never means an empty cloud save.

Unknown section bytes remain opaque. The caller must still validate Game schemas and
cross-section rules, own an authenticated captured session, and obtain a complete cloud
observation before any load or write. Envelope hashes identify exact wire versions;
they do not compare gameplay content across candidates or prove account ownership.
No HTTP writer, automatic synchronization or sign-in UI is introduced by this codec.

## Captured authentication session boundary

`UnityCloudSaveSessionOwner` and `UnityServicesCloudSaveIdentitySource` are internal
Unity adapters. The source borrows an already initialized `IAuthenticationService`;
its caller supplies the exact project/environment IDs from that initialization.
Do not substitute a local guest ID or an unverified environment display name. The
source checks signed-in, authorized, nonexpired state and nonblank subject/access
token. It never initializes UGS, signs in/out, changes SDK profiles or persists tokens.
The adapter subscribes to sign-in/out, expiration and subject-change events; disposal
removes these subscriptions and invalidates outstanding captured generations.

Construct, capture, pause, resume and close on the Unity main thread. A successful
`TryCapture` returns an owned operation with an immutable reader session. Pass its
`Session` and `CurrentGeneration` callback to the candidate reader. The callback is
thread-safe and never reads SDK state from a reader continuation. Before accepting a
result, recheck `IsCurrent` at the consumer's main-thread commit boundary. Release the
operation in `finally` only when the underlying task has actually settled. Canceling
a caller's wait is not permission to dispose ownership early.

Before changing SDK identity, call and await `StopAndDrainAsync`. It immediately
invalidates results and rejects new captures, but waits for every owned operation.
Only after that wait may the future account coordinator change SDK identity on the
main thread and call `Resume`. Repeated stop/close is safe; `CloseAsync` permanently
blocks capture, unsubscribes the owner and drains work. The caller owns the source
and disposes it after closing/draining the owner. A source event can invalidate work
if another SDK consumer changes identity, but cannot prevent that external mutation.
All future account-changing consumers must therefore use the same drain protocol.

Subject/project/environment changes and lifecycle invalidation advance the generation,
including A-to-B-to-A. A token refresh without an identity/lifecycle change keeps the
account generation; new captures receive the fresh token while existing requests keep
their exact captured token. Authorization failures remain reader outcomes, never a
reason for an automatic write or resend.

This boundary has no Game registration or login UI yet. Initialization context binding,
provider login behavior, account coordination, cloud writes and external-candidate
loading still require their own consumer implementation and workflow verification.

## Verification boundary

The captured-authentication slice passes 75/75 Unity Edit Mode cases: 24 owner/source
and 51 reader cases. The source is exercised through a synthetic implementation of
the installed Authentication interface; it does not initialize UGS or contact a provider.
The affected assemblies compile and Unity reports zero compiler diagnostics. The plan
records the request and source hash; real login and Game integration remain open.

The envelope codec passes 60/60 focused Unity Edit Mode cases, including journal
prepare/reopen hash agreement. The preceding combined run also passed all 51 reader
and 54 journal cases. One new codec test initially reused a closed session; it was
corrected to create a fresh owner and all 60 codec cases were rerun successfully.
The affected assemblies compile with zero Unity compiler diagnostics. The plan records
both request identities, the final source hash and remaining integration gates.

The October 3 schema-2 journal slice passes 116/116 focused Unity Edit Mode cases:
54 journal, 39 typed-session, and 23 existing Game save/load/profile-handoff cases.
All five affected assemblies compile; Unity reports zero compiler diagnostics.
The first run exposed ordinary Game reopen failures with optional inline records;
validated zero-or-one arrays fixed those production-serializer regressions.
The ledger records the final request identity and current-source hash.

A subsequent production-serializer run passes 30/30 Game cases: 11 integration,
7 local Load and 12 profile handoff. Seven new cases use UnitySaveModule's real
serializer and isolated physical files to verify nonempty pending creation in all
three durable states, a pending update with its complete expected reference,
failed local acknowledgment, and schema-1 compatibility with/without cloud history.
Exact UTF-8 bytes including Vietnamese/emoji, hashes, identities and newer local
progress survive close/reopen. Restoring never grants another send capability;
opening valid schema-1 data alone leaves the file bytes unchanged. Test directories
are cleaned and the ledger records source-bound evidence.

This closes the pending-record Unity serializer/file round-trip gap. Reopening a
session in the Editor does not prove process-kill recovery, power-loss durability,
authenticated cloud operations, automatic recovery or physical-device behavior.

Historical local-foundation evidence follows; it does not replace the current slice:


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

See `Documentation/History/PlayerProgressPlan.md` and the public API ledger for current
evidence and remaining work.


## Replaceable cloud read sessions

`IPlayerProgressCloudSession` and `IPlayerProgressCloudReadOperation` are domain
contracts without Unity SDK types or credentials. Composition selects an adapter;
progress consumers capture a read operation, await its single `ReadAsync`, check
`IsCurrent` immediately before consuming the result on the account-transition
owner's thread, then always await `CloseAsync` in a `finally` block. A candidate
is an observed immutable snapshot/reference, not gameplay validation, an automatic
load decision, or permission to acknowledge an upload.

Before changing accounts, stop new work with `StopAndDrainAsync`, close every
captured operation, and await the drain. Closing an operation invalidates it
immediately but retains the underlying lease until its read settles. It does not
forcibly cancel transport; pass a cancellation token to the read when needed.
Read completion alone does not release the operation, because its validity must
remain checkable until the consumer commits or rejects the observation. Call
`Resume` only after the drain completes. Permanent session `CloseAsync` also
waits for operation closure before releasing owned subscriptions. Keep the
borrowed dispatcher alive until session close completes. Do not await session
drain while retaining an operation that only that caller can close.

`UnityCloudSaveProgressSession` is the first public implementation. Construct it
on the main thread with an already initialized `IAuthenticationService`, an
`IMainThreadDispatcher`, the initialization owner's exact project/environment
IDs, and a positive decoded-payload byte limit. Lifecycle/capture calls use the
main thread; operation close and validity checks are thread-safe. It composes the
existing bounded reader, codec and session owner. It does not initialize UGS,
sign in, sign out, write cloud data, or register itself into Game.

The Unity adapter binds a Player profile using environment = exact UGS environment
ID, authority = `ugs/` plus exact project ID, subject = authenticated UGS Player ID.
This is a new explicit integration binding; it does not reinterpret or migrate
existing local keys or envelopes. A matching subject in another project or
environment cannot select the same profile. Production composition must verify
that supplied IDs match its UGS initialization; the adapter cannot independently
attest that caller-owned configuration. A future custom-server adapter must bind
its authenticated subject and storage scope explicitly, keep credentials private,
and implement equivalent stale-result/drain guarantees. Authentication and storage
must be compatible; choosing an adapter does not migrate accounts or saved data.

`PlayerProgressCloudReadResult` distinguishes successful empty/candidate observations
from incomplete reads, invalid data, unsupported versions, identity mismatch,
limits, stale sessions, cancellation and timeout. Failures contain no candidates.
Candidates retain exact content hashes and opaque provider version references;
they do not expose REST keys or access tokens. Parent/selection history keeps the
existing bounded, same-profile, non-self semantics. Game-owned schema validation
and explicit route loading still follow a successful observation.

This slice covers read/session replacement only. Authentication commands, cloud
writes, Game registration/UI, real custom-server behavior and account migration
remain separate integration work. Synthetic adapter tests establish the contract
seam, not a deployed backend or a real login/save/load workflow.

### Confirmed cloud load and guarded writes

`IPlayerProgressCloudWriter` captures an account-scoped write operation alongside
the existing read session. Encode before preparing the durable upload; acquire
the one-shot submission immediately before network I/O. A successful settled
response returns an exact reference. The owning session acknowledges it locally;
the adapter never acknowledges on behalf of gameplay. Failure or ambiguous
submission retains the journal and cannot be retried as a new write.

`PlayerProgressSession.PrepareImport` validates game sections without applying.
`ImportAsync` is an explicit durable acceptance API: its owner must preserve the
old data, quiesce consumers, verify the authenticated profile/selected version and
finish route recovery after acceptance. Import refuses unresolved uploads and
corrupt existing journals. Do not use it for implicit sign-in or account linking.

The Game integration asks before applying, saves a unique local backup and restarts
the configured InitialRoute. Later preserves local play and blocks cloud writes.
Auto-save uses the same guarded coordinator and defaults off. New-provider
implementations must supply both read and write lifetimes before exposing saving.

### Unity Cloud Save timing

`UnityCloudSaveTimingOptions` captures the read deadline, upload deadline and request
poll interval. Existing session constructors retain defaults of 30 seconds for an
entire read, 30 seconds for one upload, and 100 milliseconds between observations.
Each observation is a main-thread dispatch that allocates, so the default stays at
100 ms (changed from 10 ms on 2026-11-28): the added latency is negligible against
the deadlines and it avoids steady allocation during uploads in gameplay.
The session overload accepting capacity and timing options supports explicit composition.
In Game, edit **Unity Player Progress Cloud Config > Timing**. The config captures
immutable options when its runtime is created; later edits apply to newly created runtimes.
Missing timing configuration uses the same defaults.

Timeout fields use positive integer seconds; polling uses positive integer milliseconds
and cannot exceed either deadline. Integer representability follows the underlying native
request and delay APIs; there is no separate one-minute product cap. A read shares one
budget across discovery, payload downloads and final metadata confirmation. Increasing
page count does not restart that budget. Polling waits are bounded by remaining time,
and caller cancellation wakes them so the dispatcher can abort and dispose native resources.
The dispatcher must stay alive until operations have drained. A deadline initiates cleanup;
it cannot guarantee completion while the Unity main thread is blocked.

These fields do not control login deadlines, local save debounce or cloud auto-save.
A timed-out/canceled upload may have reached the server. Preserve the pending upload and
use the existing reconciliation workflow; never blindly resubmit it as a new upload.
