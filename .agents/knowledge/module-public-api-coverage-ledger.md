---
knowledgeType: project-fact
topics: public api, module verification, evidence coverage, device boundaries
scope: unity architect foundation, reusable modules, and game application shell
claimState: verified
confidence: high
verifiedAt: 2026-10-12
evidence: dated current-source records and explicit pending boundaries in this ledger
freshness: source-bound
invalidatedBy: changed public source, newer verification evidence, or an approved coverage policy change
---

# Module Public API Coverage Ledger

## Purpose

This is the canonical progress record for public API verification. Update one
entry only after reconciling the module's owned public members against
public-api-verification-standard.md. Existing tests are candidates, not proof
of complete coverage until that reconciliation is recorded.

Ledger status measures evidence completeness; it does not grant or deny feature
integration. An `Inventory Pending` or `Evidence Mapping` module may enter a
real Game-owned vertical slice after its bounded readiness audit finds no
responsibility, naming, ownership, dependency, lifecycle, setup, or compilation
blocker. Evidence from that slice is recorded here progressively. Only the
existing verification standard may promote a module to `Runtime Verified` or
`Integration Complete / Device Pending`.

Execution order, real-task ownership, cross-module flows, and change control
are defined by the
[Foundation module verification campaign plan](foundation-module-verification-campaign-plan.md).

## Campaign 0A Inventory Baseline

### Editor Player ID lookup and QA copy — Evidence Mapping (2026-10-06)

> Historical evidence, superseded on 2026-10-10: the Game Editor lookup
> interface, registry, controller, Unity adapter and their dedicated tests were
> removed. The Manager now authors configuration only. Runtime QA lookup/copy
> remains in the game dialog; the reusable platform read-only session is retained.


- **Scope:** Game-owned Editor lookup boundary and local QA transitions; source-bound
  project fact. No new authentication policy or blanket QA feature restrictions.
- **Public surface:** `UnityArchitect.Game.Editor` / `Game.Editor.IPlayerProgressEditorLookupProvider`:
  `Supports(PlayerProgressCloudConfig)`, `ContextId`, `UnavailableReason`,
  `DrawSettings(PlayerProgressCloudConfig)`,
  `FetchAsync(PlayerProgressCloudConfig,string,IMainThreadDispatcher,CancellationToken)` and
  inherited `IDisposable.Dispose`. Concrete `UnityPlayerProgressEditorLookupProvider`
  has its public constructor and implements that surface. Registry/controller and
  Game QA service remain internal. The Manager retains its existing public `Open()`.
- **Public platform surface:** `UnityArchitect.Platforms.Unity.PlayerProgress` /
  `UnityCloudSaveProgressLookupSession` public constructor with dispatcher, project,
  environment, subject, bearer token, capacity and timing; `TryCapture(out
  IPlayerProgressCloudReadOperation)`, `StopAndDrainAsync()`, `Resume()`, `CloseAsync()`.
  The existing progress session only exposes its nested reader internally, with no
  changed public signature or writer authorization.
- **Evidence mapping:** `PlayerProgressEditorLookupTests` exercises another provider
  through the same registry/controller: full multi-section snapshot, input validation,
  access failure, wrong identity, late canceled response, disposal and ambiguity.
  `UnityCloudSaveProgressSessionTests` adds read-only arbitrary-subject simulation,
  whole-envelope retrieval, no authentication subscription/writer and stop/drain/resume.
  `GamePlayerProgressQaSessionTests` uses real local files and controlled route callbacks
  for original preservation, QA edits/exit, startup receipt recovery, canceled prepare,
  backup failure, Init failure/retry and account change. Manager Editor tests render
  the Player ID field in the actual window; this does not prove button interaction.
- **Current-source local evidence:** the six focused Game Editor fixtures passed
  112/112 through Unity Test Runner, with no skipped/inconclusive tests and zero
  compiler errors/warnings. Four affected assemblies also compiled sequentially.
  Request `439576fb23854fd8bac6261b31cb194f` binds source hash
  `5f259fa1543ec20425991e51455f70138977e90e9df293399f0cb2c7d745abd1`.
  Exact-path authoring validation reports zero errors/warnings; source checks pass.
  The cache test explicitly invokes its owning refresh: the runner did not deliver
  its queued delayCall during the observed coroutine. This is cache-data evidence,
  not proof of that deferred callback in the interactive Editor.
- **Pending:** concrete environment/token UI discovery, real authorized Unity fetch,
  actual production game Init/click workflow and device evidence remain separate
  manual/external gates.
  No promotion of the complete PlayerProgress module follows this bounded slice.


### Game login-provider configuration — Evidence Mapping (2026-10-03)

- **Scope/type:** Game application-shell configuration, project fact; no new reusable
  Authentication module. Source-bound to the three `GameLoginProvider*` classes and
  their two fixtures. Confidence applies to the bounded local contracts below, not
  real provider support. Invalidate when those sources or Unity serialization change.
- **Public API inventory:** `UnityArchitect.Game` /
  `Game.Persistent.GameLoginProviderConfig` and its authored `public void Validate()`.
  Inherited ScriptableObject APIs are excluded. Catalog, selection and nested choice,
  metadata and readiness members are internal and have no new reusable public API.
- **Contract mapping:** `GameLoginProviderConfigTests` covers default empty choices,
  malformed host/provider IDs and ambiguous duplicate hosts/providers. The public
  validation method checks structure only; installed-adapter support belongs to the
  internal selection consumer for the actual host.
- **Unity integration mapping:** the config fixture performs JsonUtility round trips,
  SerializedObject authoring of the default Inspector fields, and immutable config
  capture across edits. This is automated serialization/property evidence, not an
  interactive Inspector/Undo or asset-creation workflow certification.
- **Consumer mapping:** `GameLoginProviderSelectionTests` covers platform-specific
  ordered choices, new provider/host registration without selector edits, strict
  current-host preflight, optional other-host/disabled adapters, Editor isolation,
  immutable capture and explicit readiness reasons. Metadata and readiness sources
  are synthetic; no SDK or cloud request is made.
- **Remaining boundary:** no Game registration or account UI, no provider SDK adoption,
  real Editor login, sign-in/out integration, account linking or cloud Load. Configuration
  is eligible for bounded integration, not evidence that the account feature is complete.


Validation: Unity request `4ff26f62b0d04b8db3e46f8f86b59219` passes 48/48 tests
(21 config cases and 27 selection cases), with zero compiler errors/warnings.
Source hash: `27f3a27c085d652ffedfb6a444ad60b7135ee257c25ae638e0967391b3a1e9d3`.
Game, Game.Editor and Game.Tests compiled sequentially before one Unity test batch.
NUnit XML: `Library/UnityArchitect/Automation/TestResults/4ff26f62b0d04b8db3e46f8f86b59219.xml`.
Exact-path authoring, source freshness, unique metadata GUIDs, diff hygiene and cleared
automation markers are verified. Changes stay within the twelve approved paths.

### PlayerProgress P2 durable upload journal — Evidence Mapping (2026-10-03)

Current schema/API continuation, superseding the schema-1 journal boundary below.
Exact approved scope: `e9e58c0e258f248bb3996f00617082571db4f748cd1874d50ed4d249302bb467`.
No assembly dependency, provider writer, authentication integration or backend was
added. This is local recovery infrastructure, not completed cloud synchronization.

Changed public API inventory and evidence mapping:

- `PlayerProgressCloudReference` constructor and ProfileKey/CandidateId/SnapshotId/
  ContentHash/WriteLock getters: immutable exact-version contract; profile/candidate/
  snapshot/hash completion rejection, stale update base and reopen tests.
- `PlayerProgressPendingUpload` MaximumEnvelopeBytes, ProfileKey/CandidateId/
  OperationId/SnapshotId/Revision/ContentHash/EnvelopeSize/ExpectedReference/IsCreate/
  State getters and CopyEnvelope: owning-contract evidence from capture, caller-byte
  mutation, newer local checkpoint, bounded/invalid UTF-8 rejection, serialized
  reopen and malformed hash/state/cardinality histories. Construction is internal.
- `PlayerProgressUploadState` Prepared/MayHaveSubmitted/PayloadObserved: submission
  and observation transition tests; every restored state lacks send authority.
- `PlayerProgressUploadSubmission` Upload getter and TryAcquireSend: one-shot live
  capability, repeat rejection, close revocation, foreign/restored-session rejection
  and local acknowledgment retry. No public constructor or serialization contract.
- `PlayerProgressCheckpoint` CloudReference/PendingUpload/IsCloudBaselineUnresolved:
  owning-contract evidence from schema-1 migration, schema-2 reopen, pending upload
  preservation and exact captured-revision acknowledgment with newer local data.
- `PlayerProgressLocalSession` PrepareUploadAsync/BeginUploadSubmissionAsync/
  ObserveUploadAsync/AcknowledgeUploadAsync: contract and lifecycle evidence for
  validation before write, profile kind/base checks, marker/persistence failure,
  queued cancellation, cancellation after storage commit, close races, read-back
  without acknowledgment, and retry of only the same local completion. Existing
  OpenAsync/CheckpointAsync/AcknowledgeAsync/CloseAsync tests were rerun; the legacy
  acknowledgment method rejects new pending/candidate state.
- `PlayerProgressSession` forwards those four operations through the existing
  owner gate. Its new histories cover newer gameplay and close/reopen, acknowledgment
  while runtime data is dirty, queued-byte capture and close during submission
  marking. Existing typed-owner contracts and Game consumers were rerun.

Sequential temporary C# compilation passed for Systems.PlayerProgress, its tests,
Game, Game.Tests and Game.Editor. Current-source Unity request `9fca5a3ab8d04b819345173656512f1a`
passed **116/116** Edit Mode tests with zero compiler errors/warnings and no skipped
or inconclusive cases. Source hash:
`3b1f80dfed867661f1bd698d2899c63ded0d8088bbd8ec5b22f1b3f186aadbe7`.
NUnit result: `Library/UnityArchitect/Automation/TestResults/9fca5a3ab8d04b819345173656512f1a.xml`.
Fixture totals: journal 54, typed session 39, Game integration 4, local Load 7,
and profile handoff 12. Current source identity and automation marker cleanup were
checked at handoff; this evidence invalidates on changed code, serializer behavior,
Unity/package version or relevant Save/consumer contracts.

The first run (`65121c57c11b4ce78a7e23fa550aa6aa`) passed 101/113 and failed 12
production-serializer Game regressions on reopen/load/handoff. The nullable inline
record representation was replaced by bounded zero-or-one arrays, with explicit
cardinality validation. The final run above closes those regression failures;
the first run must not be cited as a successful integration check.

Boundary: new pending-upload tests use the actual Save envelope/checksum service,
in-memory storage and Newtonsoft serialization. Existing Game regression fixtures
use isolated physical files and the Unity serializer for ordinary local checkpoints.
The 116-case run did not establish nonempty pending-upload serialization; the
focused continuation below now supplies that evidence. OS-kill recovery,
cloud/auth/provider behavior, automatic recovery and device performance remain open.
The future coordinator must validate encoded snapshot semantics and prove a settled
provider response before acknowledgment; this local API does not prove server
quiescence or authority. Restored pending records intentionally remain blocked.
PlayerProgress remains Evidence Mapping and the cloud workflow remains incomplete.

### PlayerProgress pending upload production serialization - Evidence Mapping (2026-10-03)

No public API or runtime changes. Exact approved test/documentation scope:
`27f52ee851f4b3fd7b5f937dfb5e16e9371945582ee5cb9def38e0c7e82d7e03`.
This extends serialization/storage evidence for PlayerProgressPendingUpload,
PlayerProgressCloudReference, PlayerProgressCheckpoint and the existing session's
PrepareUploadAsync/BeginUploadSubmissionAsync/ObserveUploadAsync/
AcknowledgeUploadAsync/OpenAsync/CloseAsync contracts.

Seven added cases in GamePlayerProgressIntegrationTests use the production
UnitySaveModule serializer and physical-file store, rather than Newtonsoft and
memory. They cover all three durable pending-create states, a pending update's
full expected reference, local acknowledgment failure, and schema-1 files with
and without legacy acknowledgment history. Exact UTF-8 bytes (Vietnamese/emoji),
hashes, identifiers and later gameplay checkpoints survive session close/reopen.
Restored pending state grants no new submission capability or acknowledgment
from an old token. Failure injected before the local storage write preserves file
bytes. Opening schema 1 preserves file bytes, and later saving retains local data
and unresolved legacy cloud history while emitting the new journal format.

Game.Tests compiled successfully. Current-source Unity request
`6f82ee460b184e0ab6aa63ba0c75e272` passed **30/30**: integration 11, Load 7,
profile handoff 12. No compiler errors/warnings, skips or inconclusive results.
Source hash: `b6a4ae5b0ccadbf047dda26e51fc8e890eb1c24ead189af7f5f9363bf9bfca35`.
NUnit XML: `Library/UnityArchitect/Automation/TestResults/6f82ee460b184e0ab6aa63ba0c75e272.xml`.
Source identity, the unchanged previously verified runtime batch, cleared bridge
markers and cleanup of isolated test directories were checked at handoff.
Invalidation: changed journal/session APIs, serializer/storage behavior, affected
Game consumers, Unity/package version or newer contradictory workflow evidence.

This closes the earlier nonempty pending-record Unity serializer/file round-trip
gap for these tested histories. It does not prove OS-kill or power-loss durability,
mobile/IL2CPP behavior, valid authentication, cloud writes, server quiescence,
automatic recovery or performance. Provider responses here are synthetic local
contract inputs. The 30-case continuation overlaps the previous 116-case run;
do not add their counts as unique coverage. PlayerProgress remains Evidence Mapping.

### PlayerProgress P2 local journal — Evidence Mapping (2026-09-30)

Scope: the new engine-independent PlayerProgress domain assembly only; not yet
installed in Game. Public inventory: `PlayerProgressProfileKind` values;
`PlayerProgressProfile` constructor and EnvironmentId/Authority/SubjectId/Kind/
StorageKey getters; `PlayerProgressSection` constructor, Id/SchemaVersion/PayloadSize
and CopyPayload; `PlayerProgressSnapshot` constructor, Id/Sections;
`PlayerProgressCheckpoint` Revision/AcknowledgedRevision/CloudRevision/
CloudSnapshotId/Snapshot/IsPending; `PlayerProgressLocalSession` constructor,
Profile/Current, OpenAsync, CheckpointAsync, AcknowledgeAsync and CloseAsync.
The initial raw-byte API was replaced before integration; no permanent wrapper.

`PlayerProgressLocalSessionTests` passed 19/19 through the context-free NUnit
bridge, request `cdb5b7e4b7294193a5b4a93b42ada73f`, source hash
`ddb7947f800528287a4e9245c1b0332568707430bf6fea669ddce5209166c721`.
Unity compilation and the generated test project build both reported zero errors
and warnings. Tests cover profile separation across subject/environment/authority/
kind, stable safe keys, invalid identifiers, close/drain, late reads observing close,
queued cancellation, byte ownership and recovery after injected storage failure.
The actual SaveModule/versioned save implementation is used with a test JSON
serializer and in-memory storage. Evidence also covers pending state across reopen,
old upload acknowledgment with newer local changes, stale/session-foreign tokens,
failed acknowledgment persistence, unchanged-save no-op, checksum/newer-schema and
foreign-profile rejection, unknown section preservation and payload validation.

Boundary: in-memory contracts only, not full member/branch or module verification.
Unity JsonUtility serialization, disk recovery, actual process restart,
IL2CPP/device, active-session apply ownership, feature schema migration,
durable in-flight upload intent, real identity/cloud integration,
automatic scheduling and QA UI remain pending. A caller must recheck its active
session before applying returned data; a local read check is not an atomic runtime
apply guarantee. P1 cloud capability proof and the rest of P2 are still incomplete.
Revalidate when the listed source, storage contract or lifecycle integration changes.

P2 preparation continuation (2026-09-30): added SectionRule constructor and
Id/CurrentSchemaVersion/IsRequired, SnapshotPreparer constructor/Prepare,
PreparationStatus values and PreparationResult Status/Success/Snapshot/WasMigrated/
SectionId/Error. These are pure preparation contracts, not runtime apply ownership.
The new fixture covers required/schema preflight, migration identity and failure,
unknown-section preservation, cross-section validation, cancellation and limits.
Current generated test-project build passed with zero errors/warnings. The combined
journal/preparation request `bea84a6a24414e17b0c54cf4c4b65c30` bound source hash
`fa6a76b25dcf507bbb143beddc1a1f7bab20c846a680b4663b0dc0be464f9607`
timed out during Unity assembly reload before any test executed. After that request
terminated and reload completed, request `2a1657a19f074b8c8218235d8ddf0935` passed
34/34 (19 journal plus 15 preparation cases) at the same source hash, with zero
compiler errors/warnings and no skipped/inconclusive cases. Its NUnit artifact is
`Library/UnityArchitect/Automation/TestResults/2a1657a19f074b8c8218235d8ddf0935.xml`.
This establishes pure preparation contracts only: no concrete Game migration,
runtime apply, route/session handoff, device or provider claim is promoted.

Historical Game consumer experiment (2026-09-30, removed below): MissionProgressBinding and its
immutable capture use the actual MissionResultRepository/MissionRewardRepository.
Bounded internal access holds owner gates in result-then-reward order and expires
on release. Capture validates both records; Apply validates before mutation,
checks both revisions and binding identity, commits both fields without I/O or
events inside the joint commit, then notifies after releasing owner locks.
Disposal invalidates waiting work. Unknown sections survive later captures.
No new public Game API is introduced; Game and Game.Tests now explicitly reference
Systems.PlayerProgress. Existing repository APIs and composition are unchanged.

Request `b6b5021d20f34e8a9eea4b76404685f3` passed 62/62 at source hash
`0a9f70c2531ac37a7f99be4f8b67c537f52bdf782b8fed1d84d60c2679374424`:
the binding fixture, existing reward fixture and both PlayerProgress fixtures.
Unity compilation and generated Game.Tests build had zero errors/warnings. Tests
cover coherent observer state, stale/foreign baselines, invalid coupled data,
cancel/close while waiting, expired access and unknown sections. GUID checks passed.
Authoring found one non-blocking over-120-column line in the new test fixture;
line wrapping is deferred to the next source batch, preserving this run's exact
source identity. This is not a compiler warning or a runtime failure.

Boundary: test storage and scalar DTO-copy serializer only. The binding is not
registered or invoked by production composition. Profile persistence, legacy
migration, route/input quiescence, account teardown, real serialization and scene/
device/cloud workflows remain pending. In-memory pair commit does not establish
cross-storage atomicity, a full account switch or rollback of external side effects.

Architecture correction (2026-09-30, user-approved direction): the per-owner
MissionProgressBinding approach is superseded as the extension model. Its 62/62
result remains historical behavioral evidence only; it must not be promoted to
architecture acceptance or used to justify another binding per ordinary data type.
The prototype was removed in the scoped correction below. PlayerProgress stays
Evidence Mapping. Acceptance now requires one authoritative profile-scoped
section owner, shared transactions/Diagnostics editing, alias-safe reads/drafts,
and adding Inventory/Map test sections without editing infrastructure. None of
those new implementation claims is established by the previous fixtures.

Typed-session correction (2026-09-30): removed the unregistered binding/capture,
its fixture and repository helper additions, including the Game assembly edges
introduced solely for that experiment. Existing gameplay repository source now
matches its pre-experiment implementation; real Game/Diagnostics cutover remains
pending. Added one profile-scoped PlayerProgressSession using the unchanged
immutable sections, preparation rules and versioned journal. No per-section
repository, lock, debug adapter, event bus or provider code is generated or needed.

New public inventory and owning evidence boundaries:

- PlayerProgressDataDefinition<TData>: constructor and Id/SchemaVersion/IsRequired
  are feature schema declarations, covered through registration, initialization,
  validation/migration and typed reads rather than isolated getter assertions.
- PlayerProgressRegistry: constructor, Register, Seal, IsSealed, Sections,
  MaximumPayloadBytes and Read. Composition rejects duplicate/foreign definitions
  and post-seal registration. Inventory/Map/Collection test consumers exercise
  extension without runtime infrastructure changes. Serialization is borrowed;
  callback purity and codec fidelity remain trusted composition contracts.
- PlayerProgressSession: constructor, Profile, Revision, DurableRuntimeRevision,
  IsDirty, DurableCheckpoint, OpenAsync, Read, BeginEdit, CommitAsync, FlushAsync,
  CloseAsync. Tests cover coherent coupled commits, detached nested edits, local
  save/reopen, critical persistence failure, dirty flushing, close refusal/retry,
  queued work, late cancellation, foreign/stale drafts, corrupt/missing-required
  data, optional absence, migration commit failure and opaque section retention.
- PlayerProgressDraft: Revision, Read and Set are snapshot-bound detached edits;
  submission freezes the candidate before any wait and is single-use.
  Added ReplaceWith(snapshot) in the subsequent P2 prerequisite: it replaces
  the complete staged section set without changing the captured session/revision,
  clears earlier typed edits and retains supplied opaque sections without merging
  old-profile data. Its caller still owns authorization, durable-before-publish
  selection and the safe Game route boundary; this API does not acquire them.
  Request `cb6c6b0199154ccbb9020ca001ccb699` passed 35/35 session cases
  (11 new replacement cases), no failures/skips/inconclusive results and zero
  compiler diagnostics at source hash
  `4c437596b42482f267378ca11a3d22152854db51e9d6b6573308dbbdd8f06ae1`.
  Cases establish complete replacement/reopen, unchanged source snapshot,
  unknown payload preservation, stale/foreign draft rejection, invalid input
  rejection, disk failure/retry, submission freezing and no-op persistence.
  Route-controlled restore, account handoff and cloud integration are still
  unverified; this evidence does not promote the module beyond Evidence Mapping.
- PlayerProgressCommitStatus values and PlayerProgressCommitResult Status,
  Success, Revision, Preparation and LoadStatus are owning-contract outcomes of
  the preceding workflows. Cancellation/I/O exceptions are not converted to success.

Verification (2026-09-30): domain and test source passed Roslyn compilation against
the generated project's references without editing generated projects. A standalone
NUnitTestAssemblyRunner in PowerShell 7.6.5 then ran the compiled context-free
assembly: 58/58 passed, zero failed/skipped/inconclusive, including 24 new session,
19 journal and 15 preparation cases. The final rerun after XML-comment wrapping
also passed 58/58 in 0.129 seconds after recompiling both assemblies. Its canonical
source-set hash (same path set as the Unity requests below) was
`4f3188141470f164ec0cb6c8f565050d3e1d8ca6abd901a853d6fb88fdb9892b`.
Authoring checks finished with zero errors/warnings, new metadata GUIDs were unique,
and diff hygiene passed. Both Unity request/active markers were cleaned. This proves
the local contracts on that CLR host, not Unity import or production integration.
The test source SHA-256 was
`eaf357cb5f7ede74cd0e55ccde89434442cc19a82f92d71d447e5a8da9a73a3a`.
Initial standalone harness attempts stopped before execution on dispatcher/API
compatibility; they were not product test failures. The successful run used the
installed NUnit assembly's standard runner and DefaultTestAssemblyBuilder.

Unity requests `fc56dd377cbe4baaa82ca18370dd53c0` and
`cd1e4cc733cb4e569780a51b44bc3127` both bound source hash
`e9064355a010dba0428bfba46d6e80b1f7a691759635ac485d44300d610a1a42`.
Both observed zero compiler errors/warnings and all four requested assemblies,
but failed discovery with zero tests: PlayerProgressSessionTests was absent from
the loaded test assembly. The generated test project and Bee compiler input also
omitted that file despite its presence in the hashed request. The cause of this
delayed Unity source inventory update is not established. One reimport reproduced
it; no Editor restart was performed.

After the Unity compiler inventory contained the fixture, request
`b4f4617027534118bbb916cf2a243ccb` bound current source hash
`5fccef4ee17910c326f806ef0148a655e0a4c1093ed39473810ea5b89f700350`
and passed 77/77: 24 PlayerProgressSession, 19 journal, 15 preparation and 19
existing Game reward tests. No failures, skips or inconclusive cases. All four
required assemblies were verified with zero compiler errors and warnings; NUnit
artifact: `Library/UnityArchitect/Automation/TestResults/b4f4617027534118bbb916cf2a243ccb.xml`.
The fixture load gate is now established for this source, while real Game startup,
legacy import, route/profile handoff, physical storage, JsonUtility, Diagnostics,
cloud and device behavior remain pending. PlayerProgress stays Evidence Mapping.
No device allocation/frame-time, production serializer, physical disk/crash,
whole-profile route replacement, cloud acknowledgment wiring, Diagnostics UI or
real gameplay migration claim is established by this local contract evidence.

Local guest startup and Unity storage continuation (2026-09-30): Game now registers
LocalGuestProfileInstaller in Persistent with an explicit SaveServiceInstaller
dependency. LoadLocalGuestProfileGameFlowStep.ExecuteAsync resolves application
mode from the application scope and the guest store from the shared scope. The
internal store persists one installation subject, rejects invalid/newer identity
data without replacement, and keeps Sandbox/Production profile keys separate.
This is a local guest identity, not authenticated or cross-device identity.

Request `f2f572f8563e4358a69e1449b2e9093d` passed 6/6 through Unity Test Runner,
with zero compiler errors/warnings, at source hash
`cd5ea5a7e0a63a828abdcdf2c62fb3bf2e2ffcae23e033d198605a13cf55abc5`.
Evidence comprises four guest-store cases, one real UnityJsonSaveSerializer and
UnityFileSaveStorage journal round-trip, and the serialized startup-order contract.
The generated Game and Game.Tests projects also compiled with zero diagnostics.
The prior request stalled in Assert.ThrowsAsync around an operation that needed
Unity's synchronization context; direct await/catch removed the blocking assertion.
An authorized Editor restart released the old run before this successful rerun.

The physical file/production serializer boundary is now established for the
tested serializable DTO with integer fields and arrays and the journal envelope.
This does not certify Dictionary DTOs or arbitrary serializers/types. Full running
startup and guest-store lifecycle, OS kill recovery, real mission migration,
legacy import, account/cloud/QA flows and device checks remain pending. The new
step/installer public surfaces initially remained Evidence Mapping pending real
startup proof; the following run closes that specific boundary.

Guest startup integration: request `74ee45a5845f4daaaffde0fff5db3e5b`, source hash
`ba1b77948ded2e8b505a5724ae93e0a1c83102867974a63154e9bbc50ea171bf`, passed 1/1
for ApplicationStartupFlowTests.Startup_WhenBootstrapSceneRuns_ReachesMenuAndShutsDownCleanly.
The existing isolated fixture enters Play Mode and exercises actual Bootstrap,
Persistent service resolution, guest startup, Menu entry, shutdown, Play Mode exit
and start-scene restoration. The fixture's isolated directory contains
player-progress-guest-id-v1.save. Unity reported zero compiler errors/warnings;
request and active markers cleared. This supersedes the full-startup gap for this
guest slice, but does not establish account switching, OS-kill recovery, migrated
mission ownership, legacy import, cloud, QA or device behavior. PlayerProgress
remains Evidence Mapping and P2 is not phase-complete.

Game progress adapter checkpoint (2026-09-30): the internal GamePlayerProgressCatalog
and GamePlayerProgressService integrate typed registrations, local session ownership
and a shared PlayerProgressDebugDataEditor<TData>. No reusable public API changed.
PlayerProgressDebugDataEditorTests passed 10/10 in Unity request
`51a960f878ee4cacb02c2c95f3d56fd2`, source hash
`ff41ce7a26e7eae2ce6f476eb423032b53e915ba27e99ea4d1bd3081ee7a46f6`.
Evidence: isolated production Unity serializer/file storage; two independent
test-only sections registered without custom adapters; durable/runtime edits,
stale/cross-section/read-only rejection, observer isolation, failed-save uncertainty,
dirty shutdown retry, old editor invalidation and explicit initialization/profile
boundaries. Game and Game.Tests compile with zero errors/warnings; the Unity run
also reports zero compiler diagnostics. The owner is not installed in Persistent
yet and mission still uses its original Save paths. In-flight rewarded-ad ownership,
legacy import, real gameplay cutover, production Diagnostics touch interaction,
cloud/account switching and device performance remain pending. No module-status
promotion or phase-completion claim follows from this checkpoint.

Mission cutover continuation (2026-09-30): PlayerProgressInstaller (Unity-facing
public installer and declared Save/guest dependencies) now installs the shared
Game owner in Persistent, and LoadLocalGuestProfileGameFlowStep opens its session.
The two internal mission repositories now use shared transactions exclusively.
Their old cache/gate/save/debug implementations were removed, not wrapped. A
temporary explicit importer preserves both old keys and commits their pair plus
the import marker atomically to an untouched guest. Generic editor discovery and
stored-section previews use the catalog/profile checkpoint rather than physical
save-key guesses. Captured operation leases drain provider work before shutdown;
Diagnostics mutation is denied while such an operation is active.

Request `4333ec25f26243edb4099a20747c97fe` passed 30/30 consumer/adapter/import/
reward/notification tests; request `185adc0fac824487afba92df0269e85c` passed actual
Bootstrap/Persistent/Menu/shutdown 1/1. Both use current source hash
`22e26bf863fa2d9f788dc157a3923c4ea7e20f71735d5dd0e851cbb2518f4518`, zero compiler
errors/warnings and no skipped/inconclusive cases. The runtime fixture resolves
the installed owner and reads both sections at Menu. The rewarded-ad fixture owns
the cancellation-plus-shutdown scenario through fake provider completion and
real-file reopen; it also verifies pending rewards cannot be invalidated by Data
editing. Generated Game/Game.Tests compilation, exact-path authoring, 12 unique
GUIDs and diff checks passed; automation markers cleared. An initial test-only
missing extension namespace compile error was fixed before these passing runs.

This supersedes the preceding uninstalled-owner/legacy-writer limitations. It does
not verify phone interaction, real ad/UGS providers, Identity/account switching,
whole-profile restore, OS termination or performance. PlayerProgress remains
Evidence Mapping and P2 remains incomplete; no phase commit is implied.

The canonical machine-readable
[Foundation public API inventory](foundation-public-api-inventory.json) records
the complete approved Campaign 0 source scope at member level:

- 27 primary reusable modules plus Core, Bootstrap, GameFlow, integration and
  provider packages, and the Game application shell;
- 94 product assemblies, excluding test assemblies and Foundation automation;
- 747 accessible public types and 3,901 type or member entries;
- 85 assemblies read from current compiled metadata and nine read from source
  fallback;
- project fingerprint
  `6824bc813db2868126a1a29a1e4e643e1ce1e990bda6ad1c7ff557179c7cf833`;
- scope fingerprint
  `8bf085d62a790524ddbcf950e4f03cc01891f7bc8ddf0138d9002ea152d109ac`;
- source fingerprint
  `a385dc766ea0587c583e2cbb7381b067c503ad0dae99c5b6f1421a7bf23db7ea`;
- API-surface fingerprint
  `163df2bd41fa19eb90448ba042e7e4509e817c313c69c2d73085fa0cce047b58`.

This baseline proves deterministic discovery and drift identity, not behavior.
Existing module statuses remain unchanged until Campaign 0B reconciles each
stable API identifier with current contract, lifecycle, Unity, Editor,
provider, device, or owning-contract evidence. Source-fallback AdMob entries
also retain an explicit provider compile and device boundary.

## Campaign 0B1 Evidence-Candidate Baseline

The machine-readable
[Foundation public API evidence-candidate map](foundation-public-api-evidence-candidates.json)
reconciles every one of the 3,901 inventory identifiers exactly once against
compiled metadata from the approved evidence scope:

- 31 Unity evidence assemblies: 28 current, two stale, and one explicitly
  missing;
- three current Game-owned consumer assemblies;
- 1,195 APIs with an exact fresh compiled-reference candidate and 286 with a
  stale reference candidate;
- 589 passive fields, properties, or enum values whose referenced owning type
  makes them candidates for owning-contract review;
- 292 provider or source-fallback entries that retain an external, device, or
  compiled-provider review boundary;
- 1,539 APIs with no compiled-reference candidate;
- zero automatic semantic, verified, or not-applicable decisions.

The evidence-source fingerprint is
`69d461ac1ff5bb80d77258707eac563a94227630815369ca33a87c3fef49268a` and
the candidate-map fingerprint is
`381bf94e4364b15c703f498963b8ed2e84e6f73f561a19fa1ae57455ce0e205e`.

These counts are bounded navigation evidence, not coverage claims. Campaign
0B2 must inspect the referenced fixture or consumer behavior, reconcile it
with the existing current-source validation record, assign the applicable
evidence class and owner, and explicitly classify missing, device-pending, and
not-applicable APIs. No module status changes from this baseline alone.

## Status Snapshot

### Foundation

- **Core — Evidence Mapping**
  - B1 ownership continuation (2026-09-23), focused lifecycle verified:
    `IApplication.ShutdownAsync` now defers earlier shutdown registrations while
    an owner reports `IShutdownCleanupState.HasPendingCleanup`. No public
    signatures changed. `ApplicationTests` adds dependency-retention assertions;
    the Game shell's `ApplicationRouteNavigatorTests` adds a real Core-to-route
    ownership composition case. `IApplicationRouteLease.ReleaseAsync` retains
    its signature and documents optional pending cleanup through the existing
    Core contract; the internal navigator implements that contract. Pending
    lease retention, rollback, reentry rejection, wait cancellation and mixed
    terminal/pending errors passed on Unity Test Runner: ApplicationTests 10/10
    and ApplicationRouteNavigatorTests 19/19 at source hash
    `a000396e3ca97cf58bdc7fd00187b6c712bc6ec1495dd917a3f9b80d261f0cc5`.
    Request `e8170cdeb2974513b617238e6c78f463` has a failed outer bridge status
    because runtime assemblies were incorrectly requested as test assemblies;
    exact fresh NUnit XML verifies all 29 cases independently, with clean
    compiler diagnostics and matching source. Do not label the bridge passed.
    The scene service is fake in these cases. Keep Evidence
    Mapping and the separate Scene/provider/device gaps; see the B1 section in
    `startup-loading-boundary.md` for scope and compatibility boundaries.
  - P0.1B reconciliation (2026-09-23): added
    `UnityArchitect.Core.Application.IShutdownCleanupState.HasPendingCleanup`
    in `UnityArchitect.Core`. Owning lifecycle evidence is ApplicationTests
    10/10 and SceneDomainTests 20/20 via direct compiled-fixture invocation on
    .NET, not Unity/NUnit runner discovery. Cases verify pending-only retry,
    terminal failure retention, concurrent callers, wait cancellation and
    disposal rejection while cleanup remains. Existing signatures are unchanged.
    Core and affected consumers compiled with the new contract explicitly
    included. Unity `nunit-contract` then passed the owning Core and Scene
    fixtures 30/30 with zero compiler diagnostics; the new source was imported.
    The generated public API inventory still needs reconciliation, so retain
    Evidence Mapping rather than extending the earlier Runtime Verified claim
    automatically to this API. Exact hashes and validation boundaries
    are in `startup-loading-boundary.md`, P0.1B. Earlier evidence remains valid
    only for its original source and contract scope.
  - Refactor Batch 1 (2026-11-28), focused verification: added
    `IServiceScope` and `ServiceCollection.BuildScope(IServiceProvider)`;
    `ServiceCollection.ContainsCollection<TService>()` and
    `ModuleCollection.Build(ServiceCollection)` became public. Transient
    registrations whose implementation or factory result is `IDisposable` are
    now rejected (behavior change); collection duplicate detection compares the
    caller's factory delegate. Unity bridge request
    `159dee61a09e4ec8805360c753b3d85f` passed Core.Tests, Scene.Tests and the
    Game architecture validator fixture 119/119 with 0 compiler diagnostics at
    source hash
    `137606f7e738c4dcae8db3eece31a1ca92b609524c550200d8f409f866fa53bb`.
    The generated public API inventory is not regenerated yet (needs `dotnet`);
    keep Evidence Mapping until it lists these APIs.
  - Inventory: `ApplicationBuilder`, `IApplication`,
    `IApplicationShutdownHandler`, `IShutdownCleanupState`,
    and `IApplicationCompositionValidator`;
    `ServiceCollection`, all public registration and provider extensions,
    `ServiceLifetime`, and `ISharedServiceProvider`; `IModule`,
    `ModuleCollection`, `IModuleCatalog`, and `ModuleRegistration`; the
    `DebugPage` and `DebugControl` family with `DebugPageBuilder`; and
    `IScopeLifecycleParticipant` including inherited disposal.
  - Application evidence: builder configuration is stable until the first
    build attempt, then both successful and failed builds seal module and
    service mutation. Module configuration failures preserve their cause.
    Shutdown is shared, caller-cancellation-isolated, reverse ordered,
    repeat-safe, failure-aggregating, and required to finish before disposal;
    disposal is repeat-safe and closes subsequent resolution and shutdown.
    Composition validators remain an authored-order contract whose invocation
    is owned and verified by the Bootstrap host.
  - Dependency-injection evidence: every public single and collection
    registration shape resolves its declared service and lifetime. Invalid,
    duplicate, and single-versus-collection registrations fail before build;
    missing services, null arguments, factory null/failure and retry,
    constructor shape, circular paths, parent/child ownership, ordered
    collections, failed-graph rollback, reverse disposal, cleanup aggregation,
    caller-owned instances, provider self-resolution, shared-provider marking,
    and disposed-provider rejection have contract or lifecycle evidence.
  - Module and diagnostics evidence: module dependencies are captured once,
    ordered deterministically, published as immutable catalog snapshots, and
    rejected with owner/path context when missing, null, duplicate, throwing,
    or circular. Catalog membership validates input. Debug controls validate
    required inputs, preserve trimmed identity and authored order, forward
    cancellation and values, normalize nullable text, reject null async tasks,
    clamp finite slider values, and reject non-finite mutation.
  - Scope lifecycle evidence: Scene, UI Navigation, and Advertising owners
    include the currently failing participant, continue reverse cleanup after
    exit failures, preserve the original error first, and retain retry after
    successful rollback. The current-source focused fixtures passed 12/12 on
    2026-08-23 at source hash
    `e6c71e0d4624443c116fc6d60a907157b0e396f19e329f3fd9b24a26546bffc4`.
  - Validation: the complete current-source Core Edit Mode suite passed 57/57
    with 0 compiler errors and 0 warnings on 2026-08-23 at source hash
    `2b6bcaecbd78fab2d55bd3bce034c6553bfc0b992d82b12126dad3bb926f5f18`
    and token `f2094bda89e34239bae90bff5a964a8d`. The generated
    `UnityArchitect.Core` and `UnityArchitect.Core.Tests` projects both built
    with 0 errors and 0 warnings.
  - Adoption: zero-configuration engine-independent infrastructure. A consumer
    creates `ApplicationBuilder`, adds explicit modules and registrations,
    builds once, awaits shutdown, then disposes. Core requires no scene object,
    Addressable, catalog asset, provider, platform setting, or custom Editor;
    those belong to consuming Unity hosts and modules. Runtime Debug hosting,
    package-management tooling, and device performance remain outside this
    Core runtime verification claim.
- **GameFlow — Integration Complete / Device Pending**
  - Refactor Batch 2 (2026-11-28), focused verification: added
    `GameFlowUntimedReason`, `GameFlowStepTimeoutException.AttemptAbandoned`
    and its four-argument constructor. A timed-out attempt now gets a 2-second
    grace period and is then abandoned without retry; the cancellation-token
    lifetime is documented on `GameFlowStep.ExecuteAsync`. The abstract
    `GameFlowPhaseScope` lost its unusable `[CreateAssetMenu]`. Unity bridge
    request `cf1655f9b37341d1b7c158d6c98aa8d6` passed GameFlow.Tests and
    Game.Flow.Tests 89/89 with 0 compiler diagnostics at source hash
    `fade0f3df63bcca423c1eb9135956c8d74748d80048c37dc98abd76261dfa78c`.
    The generated public API inventory is not regenerated yet (deferred, needs
    the .NET 9 SDK).
  - Verified configuration slice: `GameFlowPipelineConfig.Phases` and
    `GameFlowPhase.Steps` preserve authored order through immutable snapshots
    instead of exposing their serialized arrays. Pipeline validation rejects
    missing phases, invalid phase identity and execution modes, missing or
    duplicate parallel steps, and propagates condition, scope, and step
    validation failures before execution.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed 8/8 focused `GameFlowPipelineConfigTests` on
    2026-08-23 at source hash
    `5c542bc428aa5411f7bf908f49ddabb11fe098524e4d9b16c76f6b6ecbeb7482`.
    Both generated GameFlow projects then built sequentially with 0 errors and
    0 warnings. Serialized field names, public signatures, and assembly
    references remain unchanged.
  - Verified failure-policy slice: public `GameFlowFailure`,
    `GameFlowStepException`, and `GameFlowStepTimeoutException` reject empty,
    missing, non-finite, out-of-range, and internally contradictory state
    before publishing a failure snapshot. Sequential execution preserves the
    original error on Abort, advances with explicit failure evidence on
    Continue, applies the configured bounded retry count, records the final
    RetryThenContinue action deterministically, and isolates failure-handler
    faults without replacing the step failure.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed 8/8 focused `GameFlowFailurePolicyTests` on 2026-08-23
    at source hash
    `fc1ffe93294a539449db9899c600a541cb6a1de670b2583b241f1008ffa07796`.
    The tests resolve the real `IGameFlow`, diagnostics, progress, and failure
    handlers through Core application composition. Both generated GameFlow
    projects then built sequentially with 0 errors and 0 warnings.
  - Verified cancellation lifecycle slice: caller cancellation is normalized
    back to the caller's token, active-run disposal cancels the operation and
    finalizes owned cancellation state before returning, and repeated disposal
    is safe even when a cancellation callback failed. Parallel fail-fast
    cancellation awaits every launched peer through cleanup, preserves the
    authored non-cancellation failure as primary, and isolates peer callback
    faults without letting cleanup replace the step failure.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed 5/5 focused `GameFlowCancellationTests` on 2026-08-23
    at source hash
    `6623148ca9a7e961684f4efe96f84e800dcbeb1e90097a8a55e15aa35fbb5258`.
    Diagnostics and progress recorded the expected Failed or Cancelled outcome,
    peer cleanup completed before the parallel failure escaped, and both
    generated GameFlow projects built sequentially with 0 errors and 0
    warnings.
  - Verified timeout lifecycle slice: a timed attempt is cancelled from the
    owned execution path instead of an uncontrolled `CancelAfter` timer
    callback. Cancellation callback faults are isolated without replacing the
    timeout, and the launched step reaches cleanup before failure or retry can
    escape. Caller cancellation remains a Cancelled outcome and is not
    reclassified as timeout. Timeout is cooperative: GameFlow requests
    cancellation at the authored deadline but awaits cleanup, so a step that
    ignores its token can exceed the wall-clock deadline rather than being
    abandoned with live ownership.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed 4/4 focused `GameFlowTimeoutTests` on 2026-08-23 at
    source hash
    `f489c1c326c4b69676ff2233da52e90ad6b4f66e9c43c8bb9e1f2e02d9a34fe0`.
    The generated runtime and test projects also built sequentially with 0
    errors and 0 warnings. The focused evidence covers cleanup ordering,
    retry ordering, caller cancellation, timeout diagnostics and progress, and
    callback-failure isolation.
  - Verified runner lifecycle slice: `GameFlowRunner.Initialize` rejects null
    input consistently, resolves required services before committing initialized
    state, and permits a clean retry after resolution failure. Repeated startup
    callers share one owned GameFlow run; secondary caller cancellation does
    not stop it, while cancellation from the first owning call is preserved and
    remains the cached shared outcome. Performance recorder ownership stops on
    disable, resumes while startup remains active, and clears its deferred stop
    request after completion without retaining per-frame cleanup work.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed 8/8 focused `GameFlowRunnerTests` on 2026-08-23 at
    source hash
    `0227d0147e813a638b893907d575b67c6c7937c7993e9978ea412d5c6489c6f0`.
    The generated runtime and test projects also built sequentially with 0
    errors and 0 warnings. Profiler recorder lifecycle ownership is verified in
    Edit Mode; frame-budget and allocation values remain unverified until a
    Development Build is measured on a target device.
  - Verified telemetry slice: diagnostics and progress expose deterministic,
    read-only snapshots before execution. Progress entries are registered when
    the lazily constructed flow is resolved, previously published snapshots
    remain detached, and reported progress cannot regress. Duplicate reports do
    not emit redundant `Changed` events, a failing listener does not block the
    remaining listeners or the flow, and non-finite or out-of-range progress is
    rejected before observable state changes.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed all 37 GameFlow Edit Mode tests, including 4/4 focused
    `GameFlowTelemetryTests`, on 2026-08-23 at source hash
    `dbd3b998873466e853124246214ecd6009e88750069b0d75cab909b32fb313c9`
    with token `264bda2868ad4c059f2a5d4d35e91536`. The generated GameFlow test project
    also built with 0 errors and 0 warnings.
  - Verified scene-contract slice: `GameSceneServiceExtensions` rejects null
    services and scenes before delegation, maps `GameScene.Id`, load flags,
    progress, and cancellation into the Scene package contracts, and preserves
    the invariant that selecting an active scene also activates it. The Load,
    Prepare, and Unload steps validate their authored scene assets and delegate
    through `ISceneService`; Load forwards progress into GameFlow, Prepare and
    Unload preserve authored order, and Unload is idempotent when its scene is
    not loaded.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed all 44 GameFlow Edit Mode tests, including 7/7 focused
    `GameFlowSceneContractTests`, on 2026-08-23 at source hash
    `8461f5acde064574c97f72b9494e74820ee1ef8a00de6359a82c00695d14e56e`
    with token `4b8f3207cf8c47a1bceeeebe7a60fe8a`.
  - Verified runtime public-contract reconciliation: compact and full progress
    snapshots agree on current operation, message, and weighted progress; local
    performance aggregation clamps invalid negative samples, tracks frame and
    GC maxima and thresholds, and saturates accumulated bytes. `GameFlowContext`
    rejects a missing provider, resolves application services only through
    `GetRequiredService`, and requires explicit shared-scene resolution through
    `GetRequiredSharedService`; neither scope falls back to the other.
    `GameFlowModule` declares and registers stable singleton
    contracts, while `UnityGameFlowInstaller` validates before mutation,
    registers the minimum working composition, and relies on its required
    `GameFlowRunner` component.
  - Verified runtime extension and lifecycle reconciliation: condition false
    skips scope and steps, condition failure adds phase context, scope execution
    preserves before/step/after ordering, and the protected scope reference
    guard reports its owner and field. A flow is one-shot, dispose-before-run is
    repeatable and prevents execution, runner startup before initialization is
    rejected, and every serialized step policy rejects unsupported enum,
    negative, or non-finite values before execution.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed all 57 GameFlow Edit Mode tests on 2026-08-23 at source
    hash
    `84167b7421153d9d65aeeaf8bce1084b5820efe773781164008bf59133457bc7`
    with token `dbf46d283ab64ccc84871265d337e020`. Both generated GameFlow projects then
    built sequentially with 0 errors and 0 warnings. Contract, lifecycle, Unity
    integration, and owning-contract evidence now map the locally verifiable
    runtime public surface.
  - P2 explicit-scope reconciliation (2026-09-23): current-source Unity Test
    Runner request `4aff3f6f10234b5094a332be2e954f2e` passed 17/17 focused
    GameFlow composition, Game startup-step, and exact Bootstrap-to-Menu tests
    with zero compiler diagnostics at source hash
    `c7c8fe86e1932da0056efe495f66fd6dff4efefeb5df480832217a4a068ab166`.
    Semantic cases prove application registrations cannot be shadowed by shared
    registrations and shared resolution cannot fall back to application state.
    GameFlow and Game test projects built sequentially with zero warnings/errors.
    The deterministic public-API inventory was not regenerated in this slice;
    it remains a separate refresh obligation and does not override current
    source and contract evidence.
  - P2B explicit composition reconciliation (2026-09-23): the existing public
    `GameFlowContext(IServiceProvider)` constructor is now application-only and
    does not discover `ISharedServiceProvider` through the supplied provider.
    The new public
    `GameFlowContext(IServiceProvider, ISharedServiceProvider)` overload makes
    shared-scope capability explicit, and `GameFlowModule` performs the one
    optional shared-provider lookup at the application composition boundary.
    This preserves application-only composition without allowing shared scope
    to become a hidden dependency. Unity Test Runner requests
    `96d3322cee4a4f5f9e405efcaeab0c6b` and
    `2d158a07aecc456a9a7c63df92c423e2` passed the affected composition and Game
    startup-step contracts 6/6 and 10/10 at source hashes
    `62c734a011d1992d97ef3ca3d3a55201889ca48affa9245e83b48fb17260fa8c` and
    `60aa3462ae8fdc72edee425baa54683be0806947d660f7686858cc1ea4bc6cce`.
    Request `de59597722364dc0bacf5d5dbaa7ab19` passed the exact
    Bootstrap-to-Menu workflow 1/1 at source hash
    `45a049c61eb616baa5cef628c987875735bafe81040a38e79566753252e44985`.
    All accepted requests and the sequential generated GameFlow/Game test
    builds reported zero compiler errors or warnings. The overload is
    reconciled here; the generated public-API inventory remains intentionally
    pending a separate approved refresh.
  - Verified Editor-authoring slice: the public
    `GameFlowPipelineConfigEditor.OnInspectorGUI` callback owns one disposable
    authoring view, while its internal workflow validates step input, creates
    and clones fixed-path assets, applies failure presets, preserves phase and
    step ordering through `SerializedObject`, records Undo, rejects duplicate
    parallel-step reuse before mutation, reports cross-phase asset reuse, and
    fails closed when an Object Picker callback arrives after Play Mode begins.
  - Validation: the current-source Unity bridge compiled with 0 errors and 0
    warnings and passed 7/7 focused `GameFlowEditorAuthoringTests`, then all
    64/64 GameFlow Edit Mode tests, on 2026-08-23 at source hash
    `a9f784b24d235bc07251d1102fc527b22c05d4ceb7a7b15e7b16eeccd54b56ec`
    with final token `986f92b7f6f44fdfb462b933f88819ac`. The generated
    Editor and test projects also built sequentially with 0 errors and 0
    warnings, and both fixed-path test assets and their `.meta` files were
    removed by teardown. Inspector layout and wording quality are not claimed
    because this slice did not control Unity UI.
  - Device pending: target-device frame-budget and allocation measurements
    remain outstanding and must not be inferred from the verified local
    performance aggregation contract.
- **Platforms.Unity.Bootstrap — Evidence Mapping**
  - Refactor Batch 3 (2026-11-28), behavior change, no signature change:
    `IUnityApplicationConsumer` components are initialized only in the initial
    composition (bootstrap hierarchy and scenes loaded at startup); the
    `SceneManager.sceneLoaded` scan of later scenes was removed, so a later
    scene no longer gets consumer initialization or the duplicate-startup-owner
    check. Unity bridge request `0a2a8b874d2e4fef90e368fac144c2ba` passed the
    Bootstrap, EditorUi, Automation and Core tests 171/171 (1 explicit sample
    skipped) with 0 compiler diagnostics, and `02f612a21bda47c79dfc53983bc85a91`
    passed Game bootstrap, flow and routing tests 107/107.
  - P0.1B reconciliation (2026-09-23): shutdown now retains the application
    while its opt-in cleanup state remains pending, and permits a subsequent
    shared retry attempt. Non-pending terminal failure still disposes and shares
    the failure. Runtime, Editor dependency and test assemblies compile with
    zero errors/warnings. The new
    `ShutdownAsync_WhenCleanupIsPending_RetainsApplicationUntilRetry` case passed
    1/1 in Unity Test Runner after its blocking assertion was corrected; the
    full lifecycle fixture passed 9/9 at the same current source hash with zero
    compiler diagnostics. The original grouped runner timeout and a direct
    contract run contaminated by the open production scene are recorded in
    `startup-loading-boundary.md`, P0.1B. Generated API inventory and actual
    provider failure remain separate gaps.
  - Inventory: `IUnityApplicationConsumer.Initialize`,
    `IUnityApplicationStartConsumer.StartApplicationAsync`,
    `IUnityApplicationLifetime.WaitForStartupAsync` and `ShutdownAsync`,
    `IInitialSceneReleaseService.IsReleased` and `ReleaseAsync`,
    `UnityApplicationContext`, `UnityApplicationInstaller.Install`, and the
    `UnityApplicationBootstrap` application, validation, startup, and shutdown
    surface.
  - Existing lifecycle evidence: `UnityApplicationBootstrapLifecycleTests`
    covers missing and duplicate runtime startup owners, consumer failure
    cleanup, readiness, startup failure, active-startup cancellation, caller
    cancellation isolation, repeated shutdown, and shared shutdown failure.
  - Unity integration evidence: `ApplicationStartupFlowTests` owns the current
    Bootstrap-to-Menu startup, initial-scene release, transition handoff, and
    explicit shutdown proof against the Game-owned startup scenes.
  - Verified in the current slice: owning-contract evidence covers
    `UnityApplicationContext`; composition validation now rejects missing or
    duplicate startup owners before installers run; repeated validation uses a
    validation context without initializing or starting runtime consumers; and
    installer failure does not commit an application. Initial-scene release
    tests cover loaded state, pre-commit caller cancellation, and active-scene
    rejection. The focused Bootstrap Inspector targets the runtime host and its
    validation action fails closed during Play Mode, compilation, or asset
    updates.
  - Validation: the current-source filesystem bridge compiled with 0 errors
    and 0 warnings and passed all 19 Bootstrap Edit Mode tests on 2026-08-23 at
    source hash
    `d87278ecdf677937a383d64e685a7ae0d9fba4e118c28408344b114a9afbae34`
    with token `a4421752f3cc4c56bb9543551992ac43`. All nine affected
    Bootstrap, GameFlow, and Game generated projects then built sequentially
    with 0 errors and 0 warnings. A deterministic preview-scene validation first
    identified a zero effective X/Y scale on the dirty Bootstrap scene's
    Transition Canvas. After restoring only that scale to one, the same current-
    scene fixture passed 5/5 with token
    `4217172c90564882a04af413f94eb24a` and source hash
    `5565055b1265ac48925d9098837f9fee406ac8c8efbb2a0791cc07483861b46f`.
    The current-scene Play Mode startup/shutdown proof then passed 1/1 in 37.84
    seconds through Bootstrap, Splash, Loading, Persistent, and Menu before
    explicit shutdown. The fresh exact NUnit XML was written at
    `2026-08-23T09:15:34.7176546Z` for test
    `Game.Bootstrap.Tests.ApplicationStartupFlowTests.Startup_WhenBootstrapSceneRuns_ReachesMenuAndShutsDownCleanly`.
    Its filesystem request used source hash
    `9835346bac2d5b3006446412a3028d692ece2de38461cd871a2ab456e6e5979d`
    and token `fb1d3244908f482d871336686c349de0`. The outer bridge callback
    separately timed out after the Enter Play Mode domain reload; the runtime
    pass is accepted only as the documented composite exact-XML evidence, not
    as a successful bridge terminal result.
  - Adoption: configured Unity host. A fresh project requires one root
    `UnityApplicationBootstrap`, at least one project-owned installer, exactly
    one startup owner, the pinned UniTask requirement, and explicit awaited
    shutdown. The focused Inspector is justified because it validates the
    complete DI/module composition before Play Mode; no separate Manager or
    Runtime Debug page is needed.
  - Device pending: real application quit, operating-system interruption, and
    target-device shutdown timing remain outside Edit Mode and local Play Mode
    evidence.

- **Platforms.Unity.EditorUi — Inventory Pending**
  - October 11 catalog-selector slice adds public Editor-only
    `EditorUiSelectionSnapshot(Object[])` and `IsCurrent()`. Consumers are the
    IAP, Advertising, Privacy and Scene selection callbacks. The snapshot checks
    serialized owner identity/state and Editor authoring availability; it does not
    infer runtime configuration or replace domain validation. Unity request
    `c6b7aeee7bef416285280bf3bab6168a` passed 25 focused cases covering valid writes,
    Undo, changed ownership/catalog membership, stale collection order and atomic
    rejection across targets. Constructor misuse and busy-state permutations are
    not independently mapped; module status is unchanged. Native popup interaction
    remains pending. See Documentation/History/ProjectReview.md CF4-CF7 for source identity.

  - Evidence candidate: the Editor-only assembly exposes shared metrics,
    cached styles, content-measured action controls, page/section headers,
    status and read-only fields, pure responsive property/list geometry,
    selector states, reusable one/two-line rows, guarded multi-target string
    application, and explicitly invalidated searchable-index snapshots. Module
    drawers retain domain validation and do not inherit a shared drawer base;
    no runtime assembly depends on this Editor-only boundary.
  - Current-source validation candidate: the EditorUi assembly builds with zero
    warnings and errors. Focused fixtures exercise non-negative,
    non-overlapping property and row rectangles at 240/280/320/480/680/780
    pixels, search snapshot reuse and one-time invalidation, and warmed
    allocation-free pure geometry. Unity import and the exact NUnit result are
    still pending for the complete approved batch, so these fixture claims are
    not yet promoted to verified evidence.
  - Gap: member-level public API reconciliation, Unity import/test execution,
    visual behavior across light/dark themes and narrow windows, and profiled
    large-list interaction remain pending.

### Reusable Modules

- **Optimization — Evidence Mapping**
  - Import-policy slice (2026-10-11), assembly
    `UnityArchitect.Platforms.Unity.Optimization.Editor`: new public
    `OptimizationModels.ImportAutomationMode`, `ManagedImportFields`,
    `OptimizationProjectConfig.ImportMode`, and profile `ManagedFields` /
    `TextureReadable` are owning-contract data for the Editor import policy.
    Existing `ApplyRulesOnImport` remains a compatibility getter. Legacy enabled
    configs migrate to Enforce Policy; disabled configs remain Disabled.
  - Consumers: `OptimizationAssetPostprocessor` and `OptimizationAuditService`
    share `OptimizationImportPolicy`; the Optimizer window previews default
    importer field differences before reviewed apply. Existing platform overrides
    are outside this policy and remain unchanged. A checked field means Set Value;
    an unchecked field means Keep Existing. Exclusions outrank inclusion rules.
  - Evidence mapping: `OptimizationAssetPostprocessorTests` covers legacy-mode
    migration; `OptimizationApplyRestoreIntegrationTests` covers first import,
    mode-specific reimport, unmanaged fields, preview parity and platform override
    preservation; `AudioOptimizationAnalyzerTests` covers explicit Load Type;
    `OptimizationRuleResolverTests` covers exclusion precedence.
  - Gate: 76/76 focused Unity Edit Mode cases passed on 2026-10-11 with zero
    compiler diagnostics, skipped or inconclusive tests. Request
    `677e6bd9282b44c78256c7f518564413` bound source hash
    `4cf66c85e2037fe21538bcd853fee7c1209e82dae89931f373cc2055cdcd2216`.
    Legacy migration also passed reimport of an actual old-format config asset.
    Managed enum validation ignores unchecked fields and hidden legacy settings.
    Advisory observations are included by the audit without creating plan changes.
    A real EditorWindow event test covers 53 changes across two pages, Select All,
    Clear Selection, paired sample-rate toggles, stale controls and config invalidation.
    Apply/Restore is verified by asset integration tests, not window dialog clicks.
    Native UI automation timed out; visual/mouse interaction remains unverified.
    This bounded slice does not reconcile every legacy Optimization public member
    or establish multi-machine import parity, build-size benefit or device performance.


- **Advertising — Inventory Pending**
  - Review wave 1 (2026-10-05), touched public members:
    `AdvertisingGatewayRouter` constructor and `Dispose` keep their signatures.
    Complete route/snapshot validation precedes subscriptions; failed construction
    rolls back each attempted add without disposing borrowed gateways. Disposal
    attempts all event removals and owned gateways before aggregating failures;
    repeated disposal does not repeat releases. The new router fixture passes
    30 Unity cases; the existing provider-extension resolver fixture passes one.
    Faults cover later invalid routes, all five event-add positions on either
    route (before/after attachment), synchronous callbacks, rollback failures,
    unsubscribe/Dispose failures and repeated disposal.
    Request `6538c0c5213c4265a1c192ac81db94f4`, six-file source hash
    `a41421478ca3cbf3f413d3030ed54283871da0ec3e0937228a556bda4b8b5d16`,
    passed the combined Advertising/Analytics group 91/91 with zero compiler
    errors/warnings, failures, skips or inconclusive results; exact NUnit XML and
    cleared bridge markers were verified. This is domain contract evidence,
    not real MAX/AdMob teardown or a complete API inventory. A provider that
    throws without releasing ownership remains a reported provider cleanup
    failure; no pending-native-ownership API was invented. R1's fresh Doctor
    coverage issue for conditional AdMob assemblies remains open in ProjectReview.
  - Verified lifecycle slice: `UnityAdvertisingScope` records the component
    whose `Enter` is attempted, rolls it and earlier components back in reverse,
    continues after cleanup errors, preserves error ordering, and supports a
    later enter retry after successful rollback. The owning focused fixture is
    included in the 12/12 current-source activation suite dated 2026-08-23.
  - Campaign 5B1 local contract evidence: four focused fixtures map service
    lifecycle, operation ownership and policy, public simulation-provider
    behavior, and immutable value contracts. The affected generated projects
    build with zero errors and warnings, and exact-path authoring validation
    passes. No Advertising runtime implementation changed in this batch.
  - Campaign 5B1 execution blocker: current-source Unity requests
    `2e82853a36e04d06b9160dcee2f63115` and
    `bbc242b31fc94560b3e0d01535e59b16` imported source hash
    `bae6f2ed96ba32abbd3447f77bf319da8feb3dd7a279489d49be63d12f48197e`
    with zero compiler diagnostics and discovered the requested test assembly.
    A third retry, `55e5ffa727aa43edb0a571c6842dcb68`, reproduced the same boundary.
    After removing automatic Package Manager List requests from passive
    dependency discovery, request `380747566e38454baa3e5d260eb4cc15`
    imported source hash
    `d53629961f6f33af3a83ed5f1d07300691c9882631a9b2ce4176fb4a968c23e6`
    without the prior Package Setup timeout, but still froze before the first
    selected test in the global
    `Unity.PerformanceTesting.Editor.TestRunBuilder` prebuild callback. Both
    source generations produced zero executed tests and are not product
    evidence.
  - Campaign 5B1 package A/B boundary: removing the unused direct Performance
    Testing declaration caused Unity Package Manager to resolve transitive
    `3.2.0` at depth 2. Request `daa28268a4224f81ae1a3dc207f14d32`
    compiled the required Advertising test assembly with zero diagnostics at
    source hash
    `2b7f03572c3222738a4a9d75fa0cc9defc92e2af9f1d7de9c617026234abd02d`,
    then timed out in `awaitingReload` before Test Runner started. It executed
    zero tests and emitted no NUnit XML. The graph was restored to direct
    `3.2.1`; the A/B result is not Advertising behavioral evidence and does not
    establish a package-version fix.
  - Automation-boundary evidence (2026-08-29): a temporary
    `Unity.PerformanceTesting` prebuild probe compiled with zero diagnostics but
    never reached its `[InitializeOnLoad]` checkpoint. Unity stopped at the
    forced synchronous recompile/domain-reload handoff before probe
    initialization. Restart converted request
    `2876e8f0a4434226bb5ae3e2dbae056e`, source hash
    `02e87d02734666774c6483db64ffb053d83f3eda20b51e670c1d3e08f0f3b9ec`,
    into a timeout with zero tests and no NUnit XML. The temporary source,
    `.meta`, assembly reference, and checkpoint are clean.
  - Automation execution evidence (2026-09-03): request-bound import persists
    the next stage before `ForceUpdate` and lets Unity own compilation and
    domain reload. The explicit `nunit-contract` backend then bypasses the
    package-owned global prebuild pipeline for exact compatible fixtures. Its
    Automation self-check passed 14/14 under request
    `7efc29bb31b3400d8daf0880410de764` at source hash
    `351847d685927be23034092d1cccb577a142ff56b257d14455a4e700667cf08a`.
    The Python client suite passed 12/12, authoring validation passed, and
    affected generated projects built sequentially with zero errors and
    warnings.
  - Current Campaign 5B1 behavioral evidence: the two cancellation contracts
    now directly await caller cancellation, narrowly capture
    `OperationCanceledException`, assert the caller token, and deterministically
    release owned gateway work. The full-screen ownership test awaits its
    `ShowCompleted` signal instead of polling a fixed number of yields. Request
    `701ec81908474609a5e1d09d5514e1ba` at source hash
    `883a6b1fddf4c27a226b30da752093bba67483a564614664ac78673c13e1a964`
    verified the requested test assembly, reported zero compiler diagnostics,
    discovered and passed all 28 selected tests, emitted exact NUnit XML, and
    completed the test body in 0.165 seconds with zero failed, skipped, or
    inconclusive tests. Campaign 5B1 is locally complete.
  - Campaign 5B2 verified Game consumer evidence: `GameplayConfig` owns a typed
    rewarded placement and reward amount; successful mission results receive a
    persisted monotonic sequence; and one versioned Save snapshot atomically
    stores coin balance with the last claimed sequence. The Game-owned claim
    service serializes overlapping calls, commits only `RewardEarned`, makes
    repeat callbacks idempotent, and preserves an earned reward after show
    ownership even when the caller cancels. The localized result popup owns
    claim presentation and blocks conflicting return navigation while a claim
    is active. Focused request `d18dbbf77d074fa1b865cd8c0046890c`
    imported source hash
    `8341e0fd07014cef57af516d2f1d7470b2a515ac462b0dabdb712986c0d767b2`,
    verified Game Tests with zero compiler diagnostics, and passed 22/22
    selected Game tests in 0.378 seconds with no failed, skipped, or
    inconclusive tests. It emitted exact NUnit XML.
  - Gap: retained real MAX/provider, mobile interruption, target-device visual,
    and performance checkpoints remain. Local contract and Game consumer
    evidence do not promote those behaviors.
- **Analytics — Evidence Mapping**
  - Review wave 1 (2026-10-05), touched implementation contract:
    internal `AnalyticsService` validates initial properties and initializes its
    snapshot before source subscription. Failed construction rolls back attempted
    adds and releases its lifetime/semaphore resources without disposing the
    composition-owned provider. Disposal isolates unsubscribe/cancellation errors
    and reports them after all cleanup attempts. No public signature changed.
    `AnalyticsServiceConstructionTests` passes 22 Unity cases for source getter
    and validation errors, each event-add failure before/after attachment with
    collection enabled/disabled, rollback errors, synchronous source callbacks,
    successful initial properties/event delivery, and repeated disposal after
    an unsubscribe error. The existing contract, lifecycle and service fixtures
    pass 12, 9 and 17 cases respectively under the same request/source hash as
    Advertising review wave 1 (91/91 total, zero compiler diagnostics).
    Domain fault injection and local compilation do not establish Firebase
    upload, mobile lifecycle, target performance or complete public API coverage.
  - Verified diagnostics contract slice: `IAnalyticsEventObserver.Observe`
    receives the immutable event and final `AnalyticsTrackResult` after queue
    mutation. Observer failure is isolated from event acceptance, pending
    count, and provider delivery. `AnalyticsConfig.LogEventsInEditor` remains
    opt-in and serialized, while the Editor-only console observer emits one
    deterministic entry with sorted typed values and pending queue count.
  - Verified Editor workflow slice: Firebase DebugView is an internal tool
    window at `Tools > Unity Architect > Analytics > Firebase DebugView`, not
    a provider-asset public API. It resolves ADB from the SDK embedded in the
    running Unity Editor before preference, environment, and `PATH` fallbacks;
    per-machine overrides remain in `EditorPrefs`, commands require an explicit
    button press, and process execution does not use a shell. The user accepted
    the visible workflow on 2026-08-27.
  - Verified local contract slice: immutable events and properties, option and
    identifier validation, bounded pre-initialization buffering, queue-full and
    collection-disabled outcomes, provider failure and retry, flush behavior,
    caller cancellation versus owned initialization, repeated initialization,
    disposal, Unity config/composition, and optional Firebase adapter validation
    are separated into owning fixtures. The obsolete unreachable
    `DroppedNotReady` status is removed; the three public result/status/state
    types now each have a matching source file without changing the retained
    `AnalyticsServiceState` asset GUID.
  - Verified Game-owned integration slice: the operational collection switch
    is a typed Boolean Variable with an enabled local/RemoteConfig default.
    `AnalyticsCollectionPolicyCoordinator` applies local and operational
    policy before startup. `AnalyticsConnectivityRecoveryCoordinator` does not
    treat periodic connectivity `Checking` as a loss and serializes/coalesces
    offline-to-online RemoteConfig refresh, Analytics retry, and flush. Remote
    failure retains the active fallback; shutdown cancels in-flight recovery
    and unsubscribes. The integration is optional at Game composition and adds
    no reusable-module dependency edge.
  - Campaign 5A1 verified integration evidence: Analytics policy now also ANDs an optional
    catalog-backed Privacy purpose. Installer dependencies distinguish no
    policy, operational-only, privacy-only, and combined policy, so Privacy
    does not force Network/RemoteConfig and recovery remains a separate owner.
    Game initializes the app-owned `analytics` purpose before Analytics and
    Advertising. The exact current-source Unity run passed the policy,
    recovery, composition, and startup-order fixtures rather than inheriting
    Campaign 4 evidence.
  - Campaign 5A2 verified Game integration evidence: Analytics owns an optional consent
    requirement, localized blocking presentation, and pre-initialization
    GameFlow step. Omitting the presentation config produces a no-op
    requirement; configuring it waits only for an unresolved app-owned
    `analytics` purpose and submits Allow or Decline through the Privacy
    decision contract. The shared Application UI is only the visual host.
    Other privacy capabilities remain independent and optional. The refreshed
    Game and Game Tests projects compile with zero errors and warnings. Unity
    request `a5486755b21b47db9bbae9381ecdf020` passed all 23 focused tests at source
    hash `d463a3f0d8d910fbdee30bb2c4902987000ec01525c9f6d05a3458129a589076`
    with zero compiler errors, warnings, failures, skips, or inconclusive
    results. The post-slice schema-4 architecture manifest is fresh and passes
    Architecture Doctor 9/9 plus evaluation 6/6.
  - Campaign 5A2 touched-public-surface mapping: the configuration key
    properties are owning-contract candidates exercised through
    `AnalyticsConsentPresentationConfig.Validate` and popup configuration;
    `AnalyticsConsentView.ValidateConfiguration`, `Configure`, `SetState`, and
    its two request events are Unity-integration candidates exercised through
    prefab composition and the presenter; `AnalyticsConsentPresenterBinder`
    is public only as a Unity-authored component; and
    `ResolveAnalyticsConsentGameFlowStep.ExecuteAsync` is a lifecycle and
    integration contract. The current-source popup, localization, startup, and
    requirement fixtures verify this touched surface. The decision requirement
    and presenter remain internal Game implementation contracts rather than
    exported module API.
  - Validation: five affected generated projects built sequentially with 0
    errors and 0 warnings. The current Systems Analytics Edit Mode assembly
    passed 49/49 tests in 4.084 seconds and the optional Firebase Analytics
    assembly passed 7/7 in 0.144 seconds on 2026-08-28. Exact-path authoring
    validation passed with zero findings, and the refreshed architecture
    manifest exported schema 4 and passed Architecture Doctor 9/9.
    The Game-owned integration fixture subsequently passed 9/9 current-source
    Edit Mode tests at hash
    `94a8c056ece6e9c926754411c3d840314efea04cc8c12e6608291be73babb02d`
    (request `10ef5924490b485392ed16339a9f3fdf`); Game and Game Tests
    compile with zero errors and warnings. The terminal bridge result verified
    the Game Tests assembly and reported no failed, skipped, or inconclusive
    result.
  - Evidence map: Analytics owns 129 inventory entries: 21 fresh-reference,
    two stale-reference, two passive owning-contract, 97 provider-pending, and
    seven missing candidates. Those candidates are navigation evidence; the
    complete public surface is not yet reconciled member by member.
  - Test-run reliability note: Unity Edit Mode tests must not wrap operations
    that yield back to Unity's synchronization context in NUnit's synchronous
    `Assert.ThrowsAsync` wait. The affected lifecycle assertions now use normal
    `await` plus typed `try/catch`, which removed the main-thread deadlock and
    accepts the valid `TaskCanceledException` cancellation subtype.
  - Gap: the complete public surface still requires semantic member mapping.
    Firebase SDK startup, device connection, DebugView property application,
    event upload, Firebase Console display, consent-presentation runtime
    behavior, background delivery, and target-device performance remain device
    or external checkpoints.
- **Audio — Inventory Pending**
  - October 11 config-reference repair: Audio address selection now rechecks unique current clip identity and all serialized targets before committing; stale removal/remapping/duplicates are rejected.
    Four affected assemblies compile; the owning combined Edit Mode group passed
    18/18 with zero compiler diagnostics, token `d5c58c56ade54b88b577ac55d28c5ecf`.
    ProjectReview CF12–CF14 records source identity and limits. Tests establish
    bounded callback/option behavior, not native Inspector or device acceptance.
  - Evidence candidate: runtime startup uses the audio service.
  - Verified Editor authoring slice: `[AudioAddress]` fields use a searchable
    catalog picker backed only by Addressable `AudioClip` entries. Search is
    case-insensitive across address, group, clip name, and asset path; `None`,
    missing-value repair, multi-object editing, and Undo are preserved. Drawer
    layout and repaint read an event-refreshed snapshot rather than performing
    Addressables discovery. The runtime string attribute and Audio runtime
    assemblies remain unchanged.
  - Validation (Audio address picker): the current-source Unity bridge
    compiled with 0 errors and 0 warnings and passed 4/4 focused Edit Mode
    tests at source hash
    `121bb14f9b1ab01c52e5b5b5621091248eb6bf80e813e60ecab50799b6d79a9e`
    (request `67a5166ad31742d7a8cc35a5728920d0`). The Audio Editor
    and new Audio Editor test generated projects both built with 0 errors and
    0 warnings. The refreshed manifest includes the Audio test assembly, with
    Architecture Doctor 9/9 and evaluation 6/6. Visual focus, scrolling, and
    large-catalog responsiveness are intentionally manual-pending because
    visible Unity UI control was outside this slice.
  - Gap: services, handles, settings, and Unity adapter behavior.
- **Diagnostics — Evidence Mapping**
  - October 11 authoring review adds `DiagnosticsUiConfig.DestructiveConfirmationSeconds`:
    finite positive timing policy with a three-second compatible default, consumed
    by the host confirmation deadline and message. Focused config/host tests cover
    invalid input, custom deadline/message and expiry. Request
    `7f51f08e1e544fb09bdde511e52c3036` passed the 40-case focused selector/config
    group including all five Diagnostics cases, with zero compiler diagnostics;
    source identity and host boundaries are in ProjectReview CF8-CF11. Navigation/shutdown reset paths are unchanged. Device
    second-tap acceptance remains pending; module status is unchanged.

  - Runtime permission migration (September 29): `Configure(config, isAllowed)`
    replaces `Configure(config)`; `RuntimeDebugConfig` is renamed to
    `DiagnosticsUiConfig` with its GUID preserved, and the build-enable fields
    are removed. Game composition captures GameRuntimeOptions and
    gates host, page providers, log buffer and QA registry together. Permission
    matrix/snapshot and host-denial tests are authored; execution on this source
    remains pending. Earlier passes below do not verify this changed policy.
  - Latest startup/recovery gate passed: e1ea41b5e7154fa9807da2cbbc629f87,
    1/1 with zero compiler diagnostics and cleared markers. Checked recovery
    actually ran; the fixture verifies isolated Save configuration before scene
    scope construction, Menu readiness, application shutdown and restoration.
    This supersedes the startup/recovery blockers below. Runtime source is
    unchanged from the 57 host/composition and one destruction passes. Current
    source identity is in runtime-diagnostics-boundaries.md. No production
    timeout changes; cold-load cause, mobile, Release-player, AOT and performance
    are not established by this gate. Module remains Evidence Mapping.
  - Consolidated lifecycle/recovery slice: new public
    `UnityRuntimeDebugHost.ShutdownAsync(CancellationToken)` and
    `UnityRuntimeLogBuffer.StopCapture()` are mapped to host contract/drain,
    real composition ordering and isolated destruction/startup integration.
    Current-source host/composition run 1bae18b534fd42879cedfe64c7ea3016 passed
    57/57; actual-destruction run ac9281e49ff842cf99ed1ba65e64e00e passed 1/1
    with three scenarios. Both have zero compiler diagnostics and cleared
    markers. Startup run 5e6f89ab751e4bc0898063b313a14cbb expired after a real
    Splash step timeout; startup/save-isolation integration remains unverified.
    Its log continued through Menu after retry. Follow-up isolated run
    e157fbd4008a4d17b02e12f5427b0782 failed at SetUp on retained restoration
    state, not a new startup assertion. Checked fixture-state recovery is pending.
    Both are main-thread owner operations; shutdown drains despite caller
    cancellation and StopCapture retains the snapshot. No Core contract,
    save schema or production configuration changes. Exact scope and evidence
    are maintained in runtime-diagnostics-boundaries.md. Mobile UI, Release and
    device/AOT gaps remain; no module-status promotion.
  - September 29 controls hardening: internal host implementation guards slider
    mutation while busy/after shutdown, reports synchronous provider faults once
    per source until Reload and balances GUI/scroll cleanup. Existing host fixture
    plus seven new cases passed 46/46 in request
    a2471fffec834cc092ecc77cca5336e6, zero compiler errors/warnings and no skipped
    or inconclusive cases. No public API changes. Real popup failure recovery,
    touch and device frame budget remain unverified; helper evidence cannot close
    those workflows. Exact source identity and fault-log expectations are in
    runtime-diagnostics-boundaries.md.
  - **Latest composition gate passed:** 9/9 in request
    9a1cb4a52b8642c0b3f11f539db1c0dd, zero compiler errors/warnings,
    none skipped/inconclusive. Real Bootstrap preview composition verifies
    disabled/validation-only exclusion and enabled host/provider/Data/log wiring.
    The test stub and pool Edit Mode cleanup defects below are resolved by the
    approved follow-up; no Release-player or running shared-service proof claimed.
  - Composition gating continuation: request 627f7b419bdf4d7b9498acc1af51f305
    returned 4/9 passed, compiler zero diagnostics. Three new test cases had a
    duplicate shared-provider stub, now removed but not rerun. Two existing
    composition tests exposed real Edit Mode validation cleanup calling Destroy
    in UnityGameObjectPoolService.DestroyPoolRoot. This blocks this integration
    gate; no runtime fix is authorized yet. Earlier host-only passes remain
    valid within their narrower boundaries. Details in Diagnostics boundaries.
  - **Latest isolated destruction gate passed:** request
    c898aa77474a4d47931e5cbf063eee99 ran one NUnit case covering three
    actual Play Mode destruction scenarios, all passed; zero compiler errors/
    warnings, none skipped/inconclusive. Teardown assertions passed and bridge
    markers cleared. Cancelling pending work, containing late success/failure,
    releasing lifetime and refusing new actions are now verified on this host.
    This supersedes the fixture setup/timing failures below, not the retained
    application integration, Release-player and device gaps. Runtime unchanged.
  - Isolated Play Mode destruction fixture authored (September 28): one test
    covers three pending-operation outcomes with actual Object.Destroy, no
    Bootstrap/gameplay, and scene/start-scene restoration across reload.
    Execution is pending; no new lifecycle proof or public API change claimed.
    First run 46b67a509c7a410c8242a3aaab7a42f3 failed in SetUp on an empty
    scene path, compiler zero errors/warnings. Installed Test Framework creates
    an unsaved staging scene before fixture setup; the guard rejected that
    scene. No Play Mode lifecycle assertion executed. Fix fixture isolation
    assumptions before rerunning; production code remains unchanged.
    Runner-aware continuation 4977d9c129b544b9b46f3cab350f63e4 also failed
    in setup: its default-root guard assumed 3D but this project is 2D. Source
    now uses EditorSettings.defaultBehaviorMode for camera/light expectations;
    this final correction remains Unity-unexecuted. No lifecycle coverage added.
    Subsequent run f13654686d7846ab8a2bd2c1f9f56127 entered Play Mode but
    failed before cancellation assertions: actual Destroy had not committed
    after a single runner yield. No teardown failure or compiler diagnostic was
    reported. Latest fixture waits on destruction with a bounded Editor-clock
    deadline; that source correction is still Unity-unexecuted.
  - Latest shutdown-contract gate (September 28): corrected Edit Mode callback
    setup and guaranteed host cleanup; runtime/public APIs unchanged. Request
    21ef97cb854647b680ebf1a1c6d03587 passed 39/39 with zero compiler errors
    or warnings, none skipped/inconclusive. This supersedes the three setup
    failures below for explicit shutdown logic only. Actual Unity destruction
    callback delivery still needs Play Mode evidence; Release/device and whole
    module completion remain open. Source hash/XML are in Diagnostics boundaries.
  - Host lifecycle preparation (September 28): nine cases added to the existing
    Game fixture for Editor enable flags, lazy/disabled initialization, duplicate
    actions, destruction cancellation, late completion and failure recovery.
    Plain Game test compilation passed with zero errors/warnings; execution is
    pending. Five new coroutine cases require the normal Unity Test Runner and
    the fixture's ContextFree opt-in was removed. No runtime/public API change
    or new behavioral coverage is claimed. Historical Data results below do not
    establish these new expectations; Release-player and integration gates remain
    open. Exact scope and evidence boundary are in Diagnostics boundaries.
    The authorized run 8661820a8b2e4c2f8d6644e3ddcc85d0 returned pending
    after 180 seconds with an active compilation/reload request and zero tests.
    No new behavioral pass or product assertion failure is established.
    That run later terminated with timeout. The user-authorized retry
    6135c247b51c47b38c18bec01aa28066, same source, returned pending/active
    after 180 seconds at the reload boundary, again with zero discovered tests.
    Latest authorized retry 6c291c8632dd47c285c53abcd189eea8 completed on the
    same source: 36/39 passed, three destruction-token cancellation assertions
    failed, no skipped/inconclusive tests, zero compiler errors/warnings. The
    old explicit OnDestroy test passes; actual destruction delivery in Edit Mode
    versus test setup requires diagnosis. Do not claim the late-completion
    assertions passed: those three cases stopped at the earlier token assertion.
  - Unified Data slice (September 28): Game-internal contracts add capability
    flags, context identity and separate runtime/persistence outcomes. Settings,
    rewards and results use the generic DTO editor; transitional field adapters
    are removed. Settings registers after owner load and drains during shutdown.
    Save public APIs and schemas are unchanged. Final plain Game/tests build
    passed with zero diagnostics after the generated source list updated;
    no generated file was edited. Request aa06ea1039734a75874d8bef65c23160
    compiled with zero Unity diagnostics and its exact current-source NUnit XML
    reports 54/54 passed across Data (30), Rewards (19), Settings (5).
    The outer request failed because the runtime Game assembly was incorrectly
    included in test discovery requirements; it is not a passed automation gate.
    See Diagnostics boundaries for source identity and XML. Phone interaction,
    real-file persistence and a clean outer gate remain pending.
    Corrected request 06d49464e4e34f4799c9124d710c7a02 timed out at the
    reload boundary before tests under its 45-second whole-request deadline.
    It reported zero compiler diagnostics and zero tests, not a product failure;
    the unchanged-source 54-case XML above remains the fixture evidence.
    Subsequent authorized request 5b1d23c6a45e4e938ee9fbf2bf6f2dc0 used
    180 seconds and initially returned pending at awaitingReload. On continuation,
    its terminal result was timeout with zero tests/diagnostics and cleaned
    request/active markers. The latest reload took 311348 ms; its cause remains
    unverified. No new test pass or product assertion failure is claimed.
    The user then reported the manual Data checklist working ("ok roi"). This
    closes user-reported acceptance of the implementation slice, not device-
    specific performance or broad persistence coverage. Keep the failed outer
    automation gate visible; do not mark the entire Diagnostics module complete.
  - Runtime-first slice (September 25): Game-internal editor contracts now
    distinguish Apply from Apply & Save and accept detached structured drafts.
    Generic typed mission reward editing replaces its per-field adapter; the
    active result popup observes committed state with stale-read protection.
    At that gate Settings/results retained transitional adapters. Save module/public APIs and
    stored schema are unchanged; no broader module API coverage is claimed.
    Current Game/tests compile without errors/warnings. Request
    87ade3e01d334fac8b16e41aafe492d4 passed 46/46 focused cases; exact source
    identity and phone/real-file acceptance remain in Diagnostics boundaries.
    After the final popup activation-flag correction, compilation passed but
    request 9d89e1f22be54f528b0c5ac04e49ae97 timed out with zero tests,
    reconciled September 28. The preceding 46-case gate is not final-source
    test evidence; no request remains active.
  - September 25 correction adds text-only FPS corner/font/offset and optional
    DebugTextArea expansion. Game-internal data editors now cover Settings and
    active Gameplay mission rewards/results via an owner-lifetime registry.
    No assembly edge or saved schema changed. Current Game/tests dependencies
    compile cleanly; new focused contract cases and device limits are recorded
    in runtime-diagnostics-boundaries.md. The earlier Settings-only restriction
    is historical, not the current supported edit surface.
    Request 8b533d77d93c4511bfc8a4464cc1f12e passed 36/36 with zero compiler
    diagnostics. The final empty-Settings-key guard compiles, but its 37-case
    request 0a85e4c4a2644bc28562a3400f16376d expired before execution; architecture
    manifest freshness and device workflows are not closed.
  - Phone usability correction: user interaction failures reopen the earlier
    Data/Logs UI conclusion. New `DebugPage.OpenAsync`, builder `OnOpen`/`When`,
    `DebugControl.VisibleWhen`, asynchronous/severity-aware `DebugChoice`,
    `DebugSeverity`, `UnityRuntimeLogEntry`, buffer `ReadEntries`/`ErrorCount`,
    host `ConfigureLogShortcut` and config `ReferenceShortEdge` compile in the
    current Game test dependency graph. New focused cases cover provider-level
    key reads/owned edits and log error filtering/counts. Actual phone input,
    filesystem persistence and performance remain pending; see the current
    correction gate in `runtime-diagnostics-boundaries.md`.
  - Dev/QA implementation gate: new `DebugActionRow`, `DebugChoice`,
    `DebugTextArea`, `DebugPageBuilder.Control`, log-buffer capture/read/clear,
    `IRemoteConfigOverrides`, `ISaveInspection.ListKeysAsync`, Audio source
    descriptions, and `IGameSettingsPersistence.SaveKey` now compile in the
    owning Unity assemblies after user-owned Editor recovery. Request
    `5e62e018f1c54d3a8309ec8e1dd51c0f` passed 27/27 focused cases at source
    hash `56943e86163dcf4359affb8d4bcb0ebb1b6e282d846e31ab931132187cfc8ac2`
    with zero compiler errors/warnings. New behavioral evidence covers action
    row immutability/validation, log buffer bounds/redaction/clear, stored
    envelope preview checksums, override/cache separation, clear-to-base, and
    invalid/canceled override rejection. This is not full coverage of all new
    APIs: file enumeration, settings edit/autosave, consumer application,
    startup log capture and visible phone workflows remain pending. Fresh
    architecture Doctor passed 9/9 and evaluation 6/6; see
    `runtime-diagnostics-boundaries.md` for exact evidence and limits.
  - Verified foundation: explicit provider metadata is validated before page
    creation; case-insensitive duplicate IDs fail deterministically; ordering
    is stable; selected pages are created once; provider exceptions, null
    pages, and mismatched page IDs become cached error pages instead of
    recurring render-loop failures. Repeated host initialization is lazy and
    host destruction cancels its owned lifetime idempotently.
  - Verified service ownership: Game composition supplies application and
    shared service providers as explicit, separate scopes. Each debug provider
    selects its owning scope; optional lookup and required lookup never fall
    through to the other scope, and a required missing service identifies its
    expected scope without changing page IDs, control order, or Health
    categories.
  - Evidence: Unity Test Runner request
    `6be2f74a166b47289ea9bd807abb6ead` passed 7/7 focused registry and host
    lifecycle cases at source hash
    `7876c1744834fee1dc31c2c633ed97078e80d6ae3c252d355e856cfab0382f3f`;
    Unity and the sequential Diagnostics/Game test generated-project builds
    reported zero compiler errors and zero warnings. The refreshed manifest
    hash is
    `c0f187d486b1f7868f0981e1d4f6e162c662f52a3e3c207cbca398c267e59bc5`,
    with Architecture Doctor 9/9 and evaluation 6/6.
  - Service-scope evidence: fresh `nunit-contract` request
    `c78ee53c43124ece83585304309133e3` imported source hash
    `0c428bea35c6b7fd177f36e9c800ec934840dea8ecb25c93bbfe94a634fc54a1`
    with zero compiler diagnostics and passed 4/4 focused identity,
    no-fallback, and missing-owner cases. Both generated Game projects built
    with zero errors and warnings. The refreshed manifest hash is
    `cb0befd7e9063b1b3d6a7dcb5b16a2365a28c81e3612fb2810bbb9952dd783f9`;
    Architecture Doctor passed 9/9 and evaluation passed 6/6.
    Authoring validation found only the existing
    `DebugPageProviders.cs`/`DebugServiceAccessor` filename-to-primary-type
    mismatch; the new test and meta passed, and the legacy asset rename remains
    outside this slice.
  - Verified local mobile-shell behavior: navigation state owns one selected
    page and one page-picker state; previous/next selection wraps
    deterministically, invalid input is rejected before mutation, and picker
    dismissal precedes hub dismissal. The host uses a vertical scrollable page
    picker without creating inactive pages, stacks compact search and actions,
    preserves equal action widths, and calculates a minimum 56-logical-pixel
    touch target. Unity Test Runner request
    `addef4ebc1b74eb29155ea5b1d2e5f56` passed 10/10 focused cases at source
    hash
    `c6a69e31648150d94aaaaa9fcc4d0afd0b1374432389c5130ea218e1175f4729`
    with zero compiler diagnostics; the sequential Diagnostics and Game test
    builds also passed with zero errors and warnings. Refreshed manifest hash
    `949d5e6d84aed2f22f7cebfbd0a9acf0fd750087a183da5fb7a463033052b0fa`
    passed Architecture Doctor 9/9 and evaluation 6/6.
  - Verified grouped extensibility: the public `DebugPageGroup` vocabulary is
    limited to Overview, Modules, Data, and Logs, while the optional
    `IDebugPageGroupProvider` preserves existing `IDebugPageProvider`
    implementations by assigning them to Modules. Registry construction
    rejects unknown group values, sorts and indexes group ranges once, and
    keeps page creation lazy. Previous/next navigation and picker search remain
    inside the selected group; empty destinations are disabled. The host keeps
    module APIs behind Game-owned providers and adapts the four group actions
    across four, two, or one columns without reducing the 56-logical-pixel
    target. Fresh `nunit-contract` request
    `4b378ed0c3cf4abeb62fa3716e3e708e` imported source hash
    `17ebdb22e2fceab92b4530f8144ce01cbbde5e43f202abe0421e2aa209e6253a`
    with zero compiler errors or warnings and passed 13/13 focused grouping,
    ordering, navigation, responsive-geometry, lifecycle, and provider-failure
    cases. Refreshed manifest hash
    `54bc7d54316dbfc8172fca81674492f133b541c78de55f37f771f57894547765`
    passed Architecture Doctor 9/9 and evaluation 6/6.
  - Gap: reconcile every public page/control/config/host member against the
    inventory; verify control semantics, Development/Release gating, service
    availability through real application integration, async actions, complete
    host rendering behavior, operational logging, visible mobile touch/keyboard
    and safe-area usability, allocation/frame-time cost, and Android/iPhone
    device behavior. The local layout/navigation tests do not close those
    visual, performance, release-policy, or target-device claims.
- **Events — Inventory Pending**
  - CF20–CF21 Editor repair (2026-10-11): combined request
    `46e89ef1ccb7433294250471c915572c`, source hash
    `ec2275a3dbb2e1a7918b5c001f7342f5f1a6bd9f07050d1a713e2471cc0a88c8`,
    passed 16/16 focused creation/Logging Inspector tests, zero compiler diagnostics.
    Events captures owner state and display text instead of a delayed SerializedProperty;
    assignment rejects replaced references, reordered owner data, destroyed owners and
    incompatible types, and valid assignment supports Undo. Logging fields and preset
    commit use the same idle-state predicate. Predicate tests are not native busy-state
    transition tests. Native menu/save-dialog cancellation and post-create race feedback
    remain unverified; no runtime event/logging behavior change is claimed.
  - Verified (Campaign 3 consumer): the Game-owned typed mission channel uses
    the reusable Scriptable signal contract for prioritized subscription,
    disposable ownership, immutable snapshot publication, no-listener
    publication, and duplicate-completion suppression. Mission integration
    observes spawn, collection, timer, pause, and outcome snapshots through the
    same channel.
  - Validation: the current-source Events contract group passed 19/19 with
    zero compiler diagnostics at source hash
    `41ed17245beed4956a0a853513aa35c66c3e919b270823072b83973c03b68638`
    (request `b2fa21d9892f4da3946e145a058fe6dd`). The final Campaign 3
    Gameplay/Mission consumer group passed 22/22, and its scene round trip
    passed 1/1 through application shutdown.
  - Gap: the complete channel, variable, reference, listener, Editor, and
    runtime-session public surface still requires member-level reconciliation;
    ordering mutation, subscriber-failure isolation, and Play Mode listener
    callbacks must not be inferred solely from the mission happy path.
- **Haptics — Inventory Pending**
  - Evidence candidate: a Game settings synchronizer is present.
  - Gap: service semantics and device checkpoint.
- **IAP — Evidence Mapping**
  - Verified (Campaign 5C1 local contracts): configuration accepts DI-aware
    fulfillment and optional server-verification factories. Legacy direct
    processor and verifier assets remain valid adapters. Application lifetime
    owns factory-created fulfillment, including the verified/decorated path;
    null factory results fail closed.
  - Verified (Campaign 5C1 local contracts): initialization coalescing,
    retry after failure, caller cancellation without stealing store ownership,
    availability, duplicate purchase rejection, same-token order coalescing,
    pending retry, fulfillment-before-confirmation, restore delegation,
    observer isolation, disposal, verification decisions, immutable value
    snapshots, catalog conflicts, and fail-closed Editor generation.
  - Validation: request `3c83ed9af58f40848a32a4c4ec6c5c63`
    at source hash
    `fedc31254790e1fdfc18a0bd59cd4b5ec66d92d48e608782caf7ee87a33f3516`
    verified all four required IAP assemblies with zero compiler diagnostics
    and passed 48/48 selected tests with no skipped or inconclusive results.
  - Verified (Campaign 5C2 Game consumer): a project-owned processor factory
    resolves `IVersionedSaveService`; its non-consumable entitlement repository
    persists a stable order identity before reporting fulfillment. Duplicate
    and overlapping callbacks grant once, failed or cancelled saves remain
    retryable, invalid saved state fails closed, and a new repository instance
    recovers the grant before a restored callback is processed.
  - Validation: request `92e91b42d30e4e1a83baea788af7babb`
    at source hash
    `91967632773031efa9a5af1f5bf79699d3dbadaaa5cb72ecc3cebdd276002d45`
    verified the Game and Game Tests assemblies with zero compiler diagnostics
    and passed 9/9 selected tests with no failed, skipped, or inconclusive
    results. Both generated projects built sequentially with zero errors and
    warnings; authoring, GUID, manifest freshness, and architecture Doctor
    checks passed.
  - Verified (Campaign 5C3 Game integration): a real Catalog, Configuration,
    Save-backed processor asset, Persistent installer, and bounded startup step
    compose the service. A localized Addressable keep-alive Shop popup renders
    snapshots, delegates purchase and restore, serializes interaction, closes
    through `IUIPopupService`, reuses its instance, and never grants ownership
    outside the processor.
  - Validation: current-source request
    `23c829bf322a4047a2d8f16bb0169d97` passed 15/15 contract and composition
    tests, and request `c67d6f15a13848bd995c262019038210`
    passed 7/7 Unity startup and scene-lifecycle tests, all at source hash
    `0444c702dcd9388fc57a2986d631ec03d54df5ad1764e285b7fcb94a7d35a9dd`
    with zero compiler errors or warnings. The exact Shop PlayMode fixture
    passed 1/1 through Bootstrap startup, popup reuse, and shutdown in a fresh
    source-correlated NUnit XML; its bridge callback terminal timed out after
    the Enter/Exit Play Mode reload. Bounded authoring and governance checks
    passed, both Unity-generated projects built sequentially with zero errors
    or warnings, and the fresh schema-4 architecture manifest passed Doctor
    9/9 and evaluation 6/6.
  - Gap: complete member-level public API reconciliation, store sandbox
    callbacks, backend receipt verification, native interruption,
    provider-side Restore delivery, and target-device behavior remain pending.
  - Current-source evidence candidate: only exact `editor-simulator` orders
    bypass backend verification under `UNITY_EDITOR`; they still run project
    fulfillment. Real verifier errors remain deferred and unconfirmed. The
    purchase overlay uses one-shot controls, responsive scrolling, safe-area
    padding, and nested centered button labels. Focused compile/import and
    interaction evidence is pending explicit Unity observation.
- **Input — Evidence Mapping**
  - October 11 config-reference repair: Map/action drawers now require explicit InputActionAsset context, isolate options to that source and recheck asset JSON, paired map and all targets before committing.
    Four affected assemblies compile; the owning combined Edit Mode group passed
    18/18 with zero compiler diagnostics, token `d5c58c56ade54b88b577ac55d28c5ecf`.
    ProjectReview CF12–CF14 records source identity and limits. Tests establish
    bounded callback/option behavior, not native Inspector or device acceptance.
  - Verified (C2A consumer slice): the Game-owned Input Action asset contains
    Menu/Start and Gameplay/ReturnToMenu actions. Menu and Gameplay presenters
    acquire and release their own map leases, and the Gameplay coordinator uses
    the shared suspension handle across both scene transactions. The real
    pointer round trip proves Menu enabled before entry, Gameplay enabled after
    commit, the inverse state after return, and no duplicate EventSystem.
  - Verified (C2B local assurance): module-composed lookup, invalid lookup,
    multiple map owners, explicit enablement, nested suspension, rollback after
    enable failure, aggregate disable failure, repeated handle disposal, Unity
    map/action/value lookup, typed value-action reuse, and invalid type reuse.
  - Validation (C2B): the dedicated Input test assembly builds with zero
    warnings/errors and is part of the 35/35 current-source Edit Mode result.
    Its candidate split is 41 fresh, 10 passive, and 2 missing.
  - Verified (authoring picker slice): `InputMapIdAttribute` and
    `InputActionIdAttribute` let ordinary serialized string fields use the
    project Input Action assets as their source of truth. The shared picker
    caches discovered maps and actions, invalidates on project changes, filters
    actions by the selected sibling map, surfaces missing or ambiguous values,
    and applies selection through serialized properties with Undo. The Game
    consumer applies these attributes to every configured map/action pair
    without a `GameplayConfig` custom Inspector.
  - Validation (authoring picker slice): Unity compiled the Input runtime,
    Input Editor, Game runtime, and Game Editor assemblies with 0 errors and 0
    warnings. The focused Input/Resource/Game authoring group passed 8/8 at
    source hash
    `90d328bfbf885e4af4110b3b35c558fcf522569ef5ad38fc371e53ccca43611e`.
  - Gap: a real canceled-action callback, rebinding, physical touch/controller,
    and target-device input/platform settings remain pending.
- **Lifecycle — Inventory Pending**
  - Verified (Campaign 3 consumer): mission movement and timing subscribe to
    `Updated`; focus, Unity pause, manual pause, and quit each own explicit
    pause or stop behavior; route cleanup unsubscribes before releasing player
    and pooled scene objects. The real Menu-to-Gameplay-to-Menu case completes
    application shutdown without a live gameplay subscriber or retained
    Addressable instance.
  - Validation: the current-source Gameplay/Mission group passed 22/22 with
    zero compiler diagnostics at source hash
    `2ae63540dcd43125929173385885a06ff86864473797d22ddf83942dc554ca80`
    (request `a40ecdd771374150abf9e615c6131cd8`). The exact pointer-driven
    Play Mode case passed 1/1 in 20.70 seconds on 2026-08-26 at source hash
    `bfa4a24ab9670d38671d074fec7d395394ee8043f90c6b45f7af5551def7b3f6`
    (outer request `d4bab6b2dd1d4f1ba92fdc2e0c87c754`). Its newly written
    NUnit XML is accepted as composite evidence because the outer filesystem
    request lost its callback across Enter Play Mode domain reload.
  - Gap: the full lifecycle module surface, exception isolation across every
    event, repeated initialization/shutdown, low-memory, fixed/late update, and
    physical focus/background/quit behavior remain unreconciled or
    target-device pending.
- **Localization — Inventory Pending**
  - Evidence candidate: keys, formatting, locale changes, and Unity bindings.
  - Verified (localized UI/font consumer slice): the Game catalog provides
    `en`, `vi`, `zh-CN`, `ja`, and `ko` with identical keys; language option
    names remain stable English labels in every locale. `LocalizedFontProfile`
    selects Roboto for the default locale and the configured Noto Sans asset
    for Vietnamese, Simplified Chinese, Japanese, and Korean, with tested
    default-font fallback for an unknown locale. `UnityLocalizedText` switches
    fonts on locale changes while preserving key, argument, and literal-text
    behavior.
  - Verified (startup ownership): one application-scoped
    `LocalizationFeatureInstaller` registers localization before Loading is
    entered. Persistent owns only `LocalizationSettingsSynchronizer`, so it
    consumes the inherited service without creating a second localization
    container. The real Bootstrap startup fixture reaches the configured
    initial route and shuts down cleanly with this ordering; Menu is the current
    project configuration rather than a Localization or Bootstrap invariant.
  - Verified (Presentation Localization UGUI boundary): `UnityLocalizedText`
    preserves its public key, argument, and literal APIs while implementing
    `IUiTextContent`; literal assignment clears localization state and survives
    later locale refresh. `UnityLocalizationScope` preserves its serialized
    script identity while becoming an ordered `IUiScopeParticipant` discovered
    and driven by the nearest `UnityUIScope`. Focused tests cover changed and
    unchanged keys, formatted arguments, literal override, contract assignment,
    and automatic participant discovery.
  - Validation (Presentation Localization UGUI boundary): Unity compiled the
    nine required Localization, Presentation, integration, and Game assemblies
    with 0 errors and 0 warnings at source hash
    `5838aaffffc71581c4c98f3a0b75f84336e1c60939fdb999e4ed7da94fc2a41f`
    (request `87433cda7c4549ecb366dce4bcc845a5`). The exact focused
    EditMode group passed 17/17 at source hash
    `11b280bffec332d31000c80d51230a38166288daf169e72a3a11fb591911b9aa`
    (request `11346fc7bc714584bab1c2332486c5c0`). Localization
    `0.1.0-beta.7` and Presentation Localization UGUI `0.1.0-beta.1`
    both exported and verified.
  - Gap: the wider service, table, fallback, notification, font-coverage, and
    authoring public surface still requires member-level reconciliation.
- **LocalNotifications — Inventory Pending**
  - Verified (CF15–CF16 Editor freshness, 2026-10-11): request
    `8291252834a54ee5b02fecf2f59cb8f5`, source hash
    `45d25b145a7789cbf03502023b9124470c53e6ba3ee8c1db4daf967c55d9c5d5`,
    passed 44/44 combined Resource/LocalNotifications Edit Mode tests with zero
    compiler diagnostics. New cases cover source identity/removal/duplicates,
    changed targets, multi-object Resource Undo, notification assignment Undo,
    replacement-reference preservation, invalid paths and destroyed owners.
    Native popup/menu/file-dialog, collection-reorder interaction and busy-state
    interaction remain unverified; this does not establish device behavior.
  - Verified (contract): initialization does not request authorization;
    authorization refresh and explicit requests publish deterministic state;
    immediate, delayed, absolute local date/time, and daily schedules validate
    before provider mutation; stable logical IDs reuse native ownership;
    payload open handling removes one-time ownership and retains daily
    ownership; individual, group, and all-owned cancellation affect only
    registry-owned native IDs.
  - Verified (lifecycle and persistence): group and repeat metadata survive a
    service restart, legacy registry entries without group metadata remain
    loadable, and a failed ownership save rolls back new or updated in-memory
    metadata before native scheduling. `IsOwnedAsync` exposes the exact durable
    logical-ID state without creating a second preference or GameSettings key.
  - Verified (Game consumer): the Settings popup owns a localized daily
    engagement reminder toggle and honest loading, enabled, disabled, denied,
    blocked, unsupported, and failed states. Popup activation initializes and
    reads exact ownership without requesting OS permission. Only the explicit
    user enable action may refresh/request permission and schedule; repeated
    enable is idempotent, disable cancels the exact configured ID, and blocked
    authorization routes to platform settings. The reminder uses the
    Game-authored 19:00 daily schedule and localized content in all configured
    locales.
  - Validation: fresh `nunit-contract` request
    `06bdb05828c54877ab7420324f5aac84` passed 35/35 LocalNotifications and Game
    presenter tests at source hash
    `3a26afd90bedf2b01fcc34860d6109af67ab0105637553e62d62e953ed050b55`
    with all four required assemblies present and zero compiler errors or
    warnings. Unity Test Runner request
    `26dec96a23c14499a2a60ab6a43d5cc4` passed 3/3 Settings popup composition and
    lifecycle tests at the same hash. The regenerated Game and Game Tests
    projects build with zero errors and warnings. New meta GUIDs are unique,
    diff hygiene is clean, and bounded authoring validation reports only the
    pre-existing dotted partial filename and multi-type LocalNotifications test
    conventions. Architecture Doctor retains valid layer coverage, reference
    integrity, and dependency order; its sole failing check is the pre-existing
    stale manifest, whose generated refresh path was outside this approved
    slice.
  - Gap: the wider 204-member domain, Unity, and Editor surface remains
    member-level inventory work. Android/iOS permission presentation, delivery,
    tap behavior, reboot persistence, timezone changes, icons, platform
    settings, and visual/device confirmation of the new Settings row remain
    target-device checkpoints. The existing Play Mode fixture produced no test
    result through the Edit Mode filesystem bridge and is not counted as
    passing evidence.
- **Logging — Runtime Verified**
  - CF20–CF21 Editor repair (2026-10-11): combined request
    `46e89ef1ccb7433294250471c915572c`, source hash
    `ec2275a3dbb2e1a7918b5c001f7342f5f1a6bd9f07050d1a713e2471cc0a88c8`,
    passed 16/16 focused creation/Logging Inspector tests, zero compiler diagnostics.
    Events captures owner state and display text instead of a delayed SerializedProperty;
    assignment rejects replaced references, reordered owner data, destroyed owners and
    incompatible types, and valid assignment supports Undo. Logging fields and preset
    commit use the same idle-state predicate. Predicate tests are not native busy-state
    transition tests. Native menu/save-dialog cancellation and post-create race feedback
    remain unverified; no runtime event/logging behavior change is claimed.
  - Inventory: engine-independent `LogLevel`; `ILogService.ForSource`,
    `IsEnabled`, and both `Log` overloads; `LogServiceExtensions.For<T>`,
    level-specific methods, and Warning/Error/Critical exception overloads;
    `LogConfig` enablement, source/tag/color accessors, prefix queries, and the
    source-compatible `EnableAllLogs`; `UnityLoggingModule` configured and
    configuration-free constructors, empty dependencies, and service
    registration. `UnityLogger`, the custom Inspector, and build validator are
    internal adapter or authoring mechanics covered through their public
    owners.
  - Verified (contract): level extensions route the expected level and
    exception, reject a null service, and derive a type source. A synchronized
    new config enables every defined level; filtering, minimum-level queries,
    sanitized tags, plain prefixes, and undefined-level failures are covered.
  - Verified (Unity integration): configuration-free composition resolves one
    enabled `ILogService`; unscoped, sanitized explicit, replaced, and cleared
    sources produce stable prefixes. Information, Warning, and Error route to
    Unity `Log`, `LogWarning`, and `LogError` severity respectively; exception
    output retains its message, type, and stack text; disabled levels emit no
    Unity entry, and config edits after composition do not alter the immutable
    startup snapshot. Lifecycle, Threading, Scheduling, Game bootstrap
    validation, and Service Health compile against the new contract and share
    the single application registration.
  - Verified (Editor authoring): the existing focused `LogConfig` Inspector
    remains appropriate for this configured system. Errors Only applies the
    expected level filter and records an Undo operation that restores the
    prior asset state. Source review confirms mutating Inspector controls are
    disabled during Play Mode. No Manager window or Runtime Debug page is
    needed; Service Health owns registration diagnostics.
  - Adoption: minimum setup is `UnityLoggingModule()`; a `LogConfig` is
    optional for filtering, tags, and Editor colors. Consumers may remain
    unscoped, derive a source with `For<T>()`, or explicitly replace it with
    `ForSource(string)`. `ILogger` and `LoggerExtensions` were intentionally
    migrated before Logging beta rollout to avoid the `UnityEngine.ILogger`
    collision and align with project service naming.
  - Validation: filesystem automation request
    `128ef63492d6417ba89ed24413e500cf` imported source hash
    `393ac31e6e9fb5ef188b2e844b0664a66c2e450cdf0bc481d1c6820a158d9307`
    with 0 compiler errors and 0 warnings, then passed the focused Logging Edit
    Mode group 19/19. All eight affected generated projects build sequentially
    with 0 errors and 0 warnings after restoring the two newly generated
    Editor/test NuGet asset files. The refreshed architecture manifest includes
    the Logging test assembly; Doctor passes 9/9 and evaluation passes 6/6.
  - Validation (Game consumers): filesystem automation request
    `45a52e6bcb634e12a170d24d771c1bce` imported source hash
    `56abea828d43d2fec0344b0069f4e7fa1463bd803092431e660ca7e3dbf49da6`
    with 0 compiler errors and 0 warnings, then passed 7/7 focused Game consumer
    tests. The tests verify scoped Localization fallback warnings, Settings
    load-status warnings, Bootstrap failure errors, retry/continue silence,
    and the Unity exception fallback when the logging service itself throws.
    The affected Game and Game Tests generated projects build sequentially
    with 0 errors and 0 warnings. The refreshed architecture manifest is fresh;
    Doctor passes 9/9 and evaluation passes 6/6.
  - Boundary: primary Game runtime operational calls now use the shared
    service; its only remaining `Debug.Log*` call is the Bootstrap emergency
    fallback when logging itself fails. Migrating unrelated optional-module
    `Debug.*` calls remains a separate consumer-adoption slice. Unity Console
    routing is verified; no target-device volume, allocation, file/remote sink,
    or performance claim is made.
- **MVP — Runtime Verified**
  - Inventory: `IPresenter` lifecycle/state, marker `IPresenterView`, `IView`
    visibility contract, `Presenter<TView>` state and protected hooks,
    `PresenterBinder` construction extension point, `ViewRoot` lifecycle/state,
    and `ViewRootEditor.OnInspectorGUI`. `PresenterCollection` and binder
    `Build` are internal mechanics covered through their public owners.
  - Verified (contract/lifecycle): `Presenter<TView>` rejects a null view;
    repeated initialize/activate/deactivate/dispose calls are deterministic;
    state and the protected `View` contract remain coherent; failed initialize
    and activate hooks clean partial work; cleanup failures preserve the
    original error first; activation can retry after successful rollback; and
    disposal commits permanent state even when deactivate and dispose both
    fail. These paths cover the `IPresenter` contract and protected lifecycle
    extension hooks. `IPresenterView` is owning-contract evidence; `IView` is a
    consumer-implemented visibility contract with no module-owned behavior.
  - Verified (Unity integration): standalone `ViewRoot` builds binders in
    authoring order, drives presenters forward on initialize/enter and in
    reverse on exit/dispose, rejects null services, null/duplicate/out-of-root/
    nested-root binders before construction, cleans initialization failures,
    includes the currently failing custom presenter in activation rollback,
    preserves original-error-first aggregation, remains retryable after clean
    rollback, and commits disposal before or after initialization. Binder null
    results fail actionably. Direct handler tests cover entered/inactive enable
    and disable logic without claiming engine-dispatched Play Mode callbacks.
  - Verified (Editor authoring): binder collection is repeatable, hierarchy
    ordered, and excludes nested roots; validation reports null, duplicate,
    nested-owner, and unregistered owned binders. Collection records a Unity
    Undo operation that restores the prior serialized binder list. The focused
    Inspector remains sufficient; no Manager window, configuration asset,
    global registry, or Runtime Debug surface is needed for this
    zero-configuration module.
  - Verified (Presentation MVP boundary):
    `UnityMvpUiScopeParticipant.ViewRoot` and `Order` have owning-contract
    evidence; nearest-scope discovery, repeated lifecycle, nested scopes,
    invalid ownership, activation rollback, and reverse cleanup are covered.
  - Validation: Unity imported the current MVP, Presentation MVP, and UI
    Navigation source with 0 compiler errors and 0 warnings. The six focused
    fixtures passed 37/37 at source hash
    `e8cf6716784e3c74bc0fb05e384d910ec6f2f744deb2af0f43fc942e79337691`
    (request `7ece518e846344ca98357a41bacdb97c`). The MVP runtime, Editor,
    test, Presentation MVP test, and UI Navigation test generated projects
    build with 0 errors and 0 warnings. All 44 packaging tests pass, the
    37-package catalog has 0 cycles, and MVP `0.1.0-beta.4` exports and verifies
    as 28 files. The refreshed manifest includes the MVP test assembly;
    Architecture Doctor passes 9/9 and evaluation passes 6/6.
  - Validation (Unity lifecycle and Undo): the imported current test assembly
    builds with 0 errors and 0 warnings. A fresh exact NUnit result written
    after automation request `65dc989b546e47daab420812e908fbca` passed 23/23
    requested MVP tests at source hash
    `aad3a89b30b88e910ee9950c28b29854056b7b6081b30a15380d88b6a3483d53`.
    The lifecycle fixture entered Play Mode and verified engine-dispatched
    enable, disable, and destroy callbacks drive activation, deactivation, and
    exactly-once disposal. The outer filesystem request separately timed out
    after domain reload and produced no terminal NUnit copy; the fresh exact
    Test Runner result is the accepted composite evidence.
  - Boundary: visual layout and physical button clicking in the custom
    Inspector remain manual Editor QA; the collection, validation, ordering,
    idempotence, and Undo behavior behind those controls are automated. No
    device or performance claim is made.
- **Network — Evidence Mapping**
  - Verified by source and reference-Game composition:
    `UnityNetworkConfig` selects disabled, local-interface, or backend-probe
    composition and validates endpoint, timeout, expected status, and online /
    offline intervals. `UnityNetworkModule` keeps the platform adapter optional.
    `INetworkStatus` remains a local-route signal; `IConnectivityMonitor.Current`,
    `Changed`, and `CheckNowAsync` own active technical snapshots. The Game-owned
    `IConnectivityGate` maps those facts through an explicit access policy, so
    offline-capable, preferred-online, and required-online consumers may reach
    different decisions without changing the package or UI. The project-owned
    startup policy is selectable: `OnlinePreferred` continues with transient
    repeatable feedback, while `OnlineRequired` waits on the Persistent
    Application UI requirement instead of treating offline state as an
    exceptional GameFlow failure.
  - Verified operational evidence: the configured development URL
    `https://connectivitycheck.gstatic.com/generate_204` returned HTTP 204 with
    an empty response body on 2026-08-26. Unity imported current source hash
    `c53a6368d35668e2d8bdfff0adeaff75714274f3da9a33d1397745b7473cc89c`
    and verified all five affected assemblies with zero compiler errors and
    warnings. After the no-probe fallback was added, Unity imported the changed
    Game runtime and test source at hash
    `1d3a93b25030c76769093266198158d163695419de519b0ac56afd16ff698a9b`
    with zero compiler errors and warnings. Generated Game runtime, Game tests,
    and Network tests projects also build with zero errors and warnings.
  - Verified focused behavior: the current-source five-fixture connectivity
    group passed 20/20 with no skip or inconclusive result at source hash
    `44ec62244a05664e49b01b23115ed988d909e986084d19ea26a57dfd343b0c90`
    (request `9f1b80b283cb4a4b8fd0249d8ec5e7f1`). It covers all three access policies,
    active-probe refresh, disposal, startup allowed/degraded/blocked behavior,
    Application UI composition, preferred reminders, required retry and
    monitor recovery, and cancellation cleanup. HTTP/transport variation,
    cancellation during a real UnityWebRequest, focus/resume, in-flight probe
    cleanup, and device network changes remain pending.
  - Current connectivity UX slice: generated `UnityArchitect.Game` and
    `UnityArchitect.Game.Tests` projects compile with zero errors and warnings.
    Unity imported the current runtime and both Application UI prefabs without
    compiler diagnostics or final prefab-import warnings. Automation request
    `c3451d39967c4a7daf360e3de103a46e` executed 21 focused cases: 18 passed,
    including preferred reminders, required presentation separation,
    Application UI composition, GameFlow integration, and shutdown-during-
    navigation rollback. Three new requirement cases initially failed because
    their fixture read a stale imported user policy instead of creating its own
    `OnlineRequired` policy. After fixture isolation, automation freshness, and
    async assertion fixes, the exact requirement fixture passed 3/3 at source
    hash `580ff887b58367027d43d294716372c51afb5372bc2ad982bd1efa0591c3c550`
    (request `e3a65548da204e649442d5494889125d`), and the wider current-source group
    passed 20/20 as recorded above.
- **Pooling — Inventory Pending**
  - Refactor Batch 5 (2026-11-29): `UnityGameObjectPoolService` takes an
    optional `IUnityLifecycle` and clears idle instances on `LowMemory`; the
    package depends on Lifecycle. Verified with the same bridge request.
  - September 28 Editor validation cleanup regression: pool-owned root uses
    DestroyImmediate outside Play Mode and Destroy while playing, both through
    main-thread cleanup. Composition request 9a1cb4a52b8642c0b3f11f539db1c0dd
    passed 9/9 with zero compiler diagnostics, including root removal, host
    preservation and repeated disposal. This closes the reproduced Editor
    validation error only; it is not complete pooling or worker-thread evidence.
  - Verified (Campaign 3 consumer): the mission prewarms the configured orb
    pool, rents inactive instances under the gameplay runtime root, returns
    collected and active instances, clears inactive ownership on stop, and
    disposes scheduled respawn before route release. The Play Mode round trip
    observes `2 + ActiveOrbCount` owned Addressable instances in Gameplay and
    zero after returning to Menu.
  - Validation: mission contract and integration fixtures are included in the
    22/22 current-source Gameplay/Mission result at source hash
    `2ae63540dcd43125929173385885a06ff86864473797d22ddf83942dc554ca80`;
    the exact scene round trip passed 1/1 in 20.70 seconds with clean resource
    ownership after exit.
  - Gap: domain pool factory APIs, asynchronous rent creation, exhaustion,
    capacity changes, foreign/repeated release, reset hooks, callback failure,
    repeated shutdown, and the remaining public surface still need
    member-level reconciliation.
- **Presentation — Evidence Mapping**
  - Verified (Game Application UI consumer):
    `IInAppNotificationService.Show`, `Dismiss`, and `IsVisible` define the
    game-owned notification boundary. `Show` returns an issuance-bound
    `IInAppNotificationHandle`; its `Id`, `Dismiss`, and `Dispose` members let a
    feature release only the notification instance it owns, while stable-id
    `Dismiss` remains an administrative operation. `InAppNotificationId`
    construction, validity, equality, hashing, and string conversion define
    stable identity;
    `InAppNotificationRequest` construction and its Id, LocalizationKey,
    Arguments, Severity, and Lifetime properties define immutable content.
    `InAppNotificationConfig.ToastDurationSeconds`, `MaximumVisibleBanners`,
    `MaximumVisibleToasts`, `MaximumQueuedToasts`, and `Validate` own bounded
    display and overflow policy. `InAppNotificationView.IsVisible`, both
    `Show` overloads, `Hide`, and `ValidateConfiguration` own localized content
    and authored severity state. `InAppNotificationMotion.IsAnimating` and
    `ValidateConfiguration` own the prefab-authored unscaled enter, exit, and
    layout-reflow contract. `InAppNotificationBannerMotion` and
    `InAppNotificationToastMotion` keep their motion profiles independent and
    animate a visual child rather than the layout-controlled root. Focused
    service tests verify prioritized concurrent banners, concurrent transient
    toasts, queue promotion, replacement, dismissal, visibility semantics,
    immutable request arguments, idempotent handle disposal, and protection
    against an old handle dismissing a newer issuance. Existing lifetime tests verify
    initialization rollback, cancellation-safe shutdown, repeated lifecycle,
    and the deliberate boundary that local `Unavailable` means no interface
    rather than proof of Internet or backend reachability. The new Game-owned
    connectivity coordinator adds active-probe policy, delayed transient
    warning, configurable reminders, and recovery-toast coverage. The
    application requirement adds a route-independent blocking startup popup
    with retry, monitor-driven recovery, and cancellation cleanup. Their
    focused current-source NUnit behavior is verified by the 20/20 result in
    the Network entry. Composition tests verify
    the imported persistent Application UI scope, banner-first top stack,
    independently authored banner/toast motion, child-only motion targets,
    localization ownership, Canvas configuration, and the absence of a second
    EventSystem. Gameplay integration verifies that feature-owned notification
    handles are released on deactivation and that a divisible final mission
    milestone remains visible to the presentation flow. Loading-flow tests
    verify optional localization-key
    propagation and the startup ordering that enters Loading before Persistent
    initialization.
    `ConnectivityRequirementView.ValidateConfiguration`, `Configure`, and
    `SetState` own the public Unity-facing popup surface; the presenter binder
    composes it from the shared localized-text and action-button prefabs. Those
    members compile and import cleanly; the exact requirement fixture passes
    3/3 and the integrated Application UI group passes as recorded above.
  - Validation (Game Application UI consumer): Unity imported current source
    hash
    `0bb74e9954a96b5258780f1a32f0be9c8d9e9bb7ac0e61db9a5dbce8d709a7c0`
    with 0 compiler errors and 0 warnings and passed 23/23 focused Edit Mode
    tests with no skip or inconclusive result (request
    `f043acff0ff14c8691eef2c31b65983d`). Generated Game runtime and test
    projects build sequentially with 0 errors and 0 warnings. Bounded
    authoring, meta pairing, GUID uniqueness, prefab-reference, and diff
    hygiene checks pass. Play Mode visual behavior, allocation, frame budget,
    and target-device connectivity remain deferred.
  - Validation (notification ownership and motion slice): Unity imported the
    notification source and all three prefabs with zero compiler errors or
    warnings. The current-source filesystem bridge passed 20/20 focused Edit
    Mode cases with no skip or inconclusive result at source hash
    `392dbb42f6a6b47e280af91429e28071719800666058f8333f54de5a3a7ed987`
    (request `cd6018517a864b0290d50e8cb594750e`). The generated Game runtime
    and test projects build sequentially with zero errors and warnings. The
    exact 22-path authoring validator passes with no finding. Visual motion,
    spacing, allocation, and target-device frame behavior remain pending
    Play Mode or device review.
  - Verified (option selector and localized prefab slice):
    `IOptionSelectorView` owns presentation-neutral options, selection,
    interactability, visibility, and user-change semantics.
    `UGuiDropdownView` adapts the native UGUI Dropdown, forwards user changes
    once, and applies presenter writes without notification. The shared
    Dropdown, LocalizedText, ActionButton, Menu screen, Settings popup, and
    Loading composition use the same scope-owned lifecycle with no manual UI
    registration.
  - Verified (scope and consumer flow): `UnityUIScope` participates in the
    scene lifecycle while remaining the sole coordinator for its discovered
    localization, MVP, navigation, and sensory participants. Menu composition
    discovers three localized bindings and four UI participants; Settings
    popup creation, reuse, cleanup, and language selection pass through the
    real prefab/catalog flow.
  - Validation (localized UI/font consumer slice): the final exact EditMode
    group at
    `Library/UnityArchitect/Automation/LocalizedUiTests-Current.xml` passed
    47/47 with no skip, including real Bootstrap startup, Menu lifecycle,
    Settings popup, loading presenter, dropdown, font switching, and gameplay
    entry fixtures. Every affected generated Presentation, integration, Game,
    Editor, and test project built sequentially with 0 errors and 0 warnings.
    The idempotent Game localization/font authoring batch returned code 0 and
    retained the Bootstrap config reference on disk. The fresh architecture
    manifest passes Doctor 9/9 and evaluation 6/6. Visual layout, glyph
    coverage on every target device, and performance remain manual/device
    checkpoints; no such claim is made by this slice.
  - Verified (C1A): async interaction gate acquisition, rejection, release,
    repeated disposal, and owner-disposal contracts have focused Edit Mode tests.
  - Verified (C1A): semantic sensory cue values and the provider-neutral
    sensory feedback interface have contract evidence.
  - Verified (C1B/C1C): `IActionButtonView` exposes presentation-neutral label,
    interaction, busy, visibility, and click semantics with contract tests;
    it does not expose UGUI types and remains a future UI Toolkit adapter seam.
  - Verified (text-content foundation): `IUiTextContent` owns literal text
    mutation without renderer or Localization types. `UGuiTextContent` provides
    the default TMP implementation, while `UGuiActionButtonView` discovers and
    delegates to a colocated implementation before using its backward-compatible
    direct TMP fallback. Focused contract and UGUI tests cover the interface,
    delegation, default implementation, and fallback behavior. Localization-key
    mutation and root-scope integration remain a separate integration-package
    slice rather than a dependency of Presentation.
  - Validation (text-content foundation): Unity imported the exact changed
    source with 0 compiler errors and 0 warnings and produced an exact NUnit
    result with 9/9 focused tests passing at source hash
    `b6b175c72d272188328fa1692fda57d19876ba9ff3c942f455cb67a24198d016`
    (request `3da6ecf833a94b569588c7e4b913a3a1`). The automation summary was marked
    failed only because runtime assemblies were also supplied as Test Runner
    assembly filters; they were present in compilation but correctly absent
    from test discovery. After import, all four generated Presentation projects
    built with 0 errors and 0 warnings. Presentation and Presentation UGUI
    `0.1.0-beta.2` both exported and verified, the 35-package catalog remained
    valid, and all 44 packaging-tool tests passed.
  - Verified (Localization integration): the optional
    `UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization` assembly
    depends one way on Presentation and Localization. `UnityLocalizedText`
    satisfies `IUiTextContent`, so ActionButton delegates literal copy without
    a Localization reference. `UnityLocalizationScope.Order` is owning-contract
    evidence for deterministic UI-scope participation; the shared
    `UnityUIScope` remains the sole root lifecycle coordinator and requires no
    manual registration.
  - Validation (Localization integration): the current-source Game prefab
    composition, ActionButton text contract, UGUI view, localized text, and
    UI-scope fixtures passed together in the 17/17 focused result. The
    36-package catalog is valid with 0 cycles, all 44 packaging tests pass,
    both affected packages verify, Architecture Doctor passes 9/9 with a fresh
    manifest, and architecture evaluation passes 6/6.
  - CF23–CF25 implementation (2026-10-11): UnityLocalizedText Inspector exposes
    its existing fontProfile; LocalizedFontProfile has an Editor-only selector
    sourced from the active LocalizationConfig, preserving missing/ambiguous IDs
    and rejecting stale source/owner callbacks. MVP binder authoring, UGUI toggle
    preview and localized-key assignment guard Play transitions, compilation and
    import. Runtime APIs and profile serialization are unchanged. Six affected
    assemblies compile locally; authoring and 140-assembly source checks pass.
    Final Unity request `5ae968e7d286456ea8b58b0c6692617a` passed 45/45 Edit Mode
    cases, zero compiler diagnostics/skips, at source hash
    `11a5e4a6594688dc998f670b4414eaa1ddefb8c91e1807d5546ad0203863f4ea`.
    The initial startup request expired. The first executed run passed 44/45;
    its preview Undo test incorrectly expected Off color instead of the original
    serialized color. The corrected test verifies original color and active state
    restoration; production preview code was unchanged. Request markers cleared.
    Native Inspector interaction and actual busy-state transition interaction
    remain separate acceptance gates.
  - CF22 migration safety (2026-10-11): Editor-internal implementation only;
    no runtime/public API or serialized schema changed. Scan snapshots bind
    selected config, file contents, asset GUID/dependencies and target fields.
    Apply validates the whole batch before writes, rejects open target scenes
    and Prefab Mode, checks again at each commit and restores attempted files
    from retained backups after failure. Scene commits use an owned additive
    scene because Unity cannot save preview scenes. Successful disk migrations
    use version control for reversal, not a partial config-only Undo entry.
    Request `32db36bcd7ce4fabb5d1017e98de637a`, source hash
    `bdedde8a7ae035d91a7d0fe64d039ded800ec1242910bab24072732e033734a9`,
    passed 16/16 Edit Mode cases with zero compiler errors/warnings/skips.
    Cases include changed text/hierarchy/binding/config, deleted targets,
    complete-batch preflight, recovery after prefab and config commits,
    open dirty-scene rejection, scene persistence and active-scene preservation.
    Native migration-window interaction, actual disk/permission recovery failure
    and process-crash recovery remain unverified. CF23–CF25 remain open.
  - Current implementation (localized text ownership): every text object owns
    its own `UnityLocalizedText`, including text inside a nested prefab. The
    binding registers directly with the nearest `UnityLocalizationScope`;
    ActionButton and other composite parents reference the child through the
    Presentation text-content contract but do not own or relay localization.
    The migration workflow now applies bindings directly to each discovered TMP
    object. Unity imported this serialization and compiled the affected runtime
    and Editor assemblies with 0 errors and 0 warnings at source hash
    `2723d8869629a8696fa930e7dd3f8f9b57c810a81d51dbf5f2a5eaa117e2df89`.
    Focused prefab/migration tests are intentionally deferred while the UI slice
    remains under visual iteration.
  - Historical validation (superseded root-binding model): nine Edit Mode
    tests passed at source hash
    `73cd4e34dcfe98602f2cd8af9c1a0174e030b39c89f33ffe648c8642858300ac`
    (request `8420890f74f645b5b27597bc2aeda95c`), including the former root ActionButton binding,
    rendered Menu labels, dropdown contrast/template state, migration apply,
    fallback-only table mutation, dynamic-text rejection, idempotence, scene
    lifetime ownership, and handoff ordering. The exact Settings pointer flow
    passed 1/1 in fresh NUnit XML written 2026-08-24 15:42:43 local time. The
    exact Gameplay pointer round trip passed 1/1 in fresh NUnit XML written
    2026-08-24 15:50:49 local time and covered rendered Gameplay copy plus the
    no-uncovered-owner-overlap invariant. Both Play Mode bridge requests timed
    out only after domain reload lost the callback; the exact fresh XML is the
    runtime evidence, not a successful terminal bridge result.
  - Verified (virtualized UGUI collection): `UGuiVirtualizedListView` provides
    fixed-height vertical recycling over `ScrollRect` with a bounded visible
    pool, overscan, explicit binding, refresh, clear, validation, and index
    scrolling APIs. `UGuiVirtualizedListViewTests` now exercises valid and
    invalid configuration, bounded pool creation and visible binding,
    mutation-safe argument rejection, `ItemCount`, visible refresh, valid and
    invalid index scrolling, clearing, empty data, and null binders. This
    reconciles all eight public records, including type construction through
    the Unity component path. The Game prefab supplies a nested localized-text
    item template without adding a Localization dependency to Presentation.
    Allocation, frame-budget, Play Mode, visual, and device validation remain
    pending and must not be inferred from the Edit Mode contract result.
  - Verified (Toggle UGUI visual states): `UGuiToggleVisualStateView` separates
    replaceable sprite, tint, and child-activation art from the native Toggle
    input/state bridge. Only the Game-owned Toggle and Switch prefabs compose
    it, and its serialized state domain is exactly Off, On, and Disabled.
    ActionButton retains dedicated motion, Slider and Dropdown use native
    transitions, and the virtualized list has no control-level state owner.
    Toggle checkmark activation is owned by the On state. The focused Inspector
    exposes only Off, On, and Disabled. Off/On preview routes through
    `UGuiToggleView` or `UGuiSwitchView`, updating bound art and the Switch
    handle position; Disabled previews its bound art directly. Preview records
    Undo and is disabled in Play Mode. `UGuiToggleVisualStateViewTests` now
    exercises the exact three-state domain, valid and invalid configuration,
    Off/On/Disabled image and object bindings, explicit refresh, native Toggle
    event subscription through the Unity lifecycle method, and integration
    through `UGuiToggleView`. This reconciles all four public records (type,
    constructor, validation, and refresh). Inspector Undo, visual inspection,
    Play Mode, and target-device input remain pending.
  - Validation (Toggle UGUI visual states): the fresh architecture manifest
    includes the runtime type, focused Editor, and Editor assembly. Architecture
    Doctor passes 9/9. Architecture evaluation now passes 6/6 after the
    evidence router was corrected to prefer implementation source over test
    source only when their lexical scores are equal. This keeps the existing
    `SceneAuthoringService.cs` in the bounded Scene Catalog authoring evidence
    set without hard-coding that path or weakening the scenario. The corrected
    renamed runtime and Editor generated projects compile sequentially with 0
    errors and 0 warnings. Authoring validation passes on all 13 extant
    approved paths with 0 errors and 0 warnings. Runtime and Editor script GUIDs
    remain unique after their paired `.cs`/`.meta` renames. Toggle and Switch
    have unique local file IDs, contain only serialized state values 0, 1, and
    2, and remain the only prefab references to the visual-state script GUID.
    The focused eight-fixture Edit Mode batch passed 47/47 with no skipped or
    inconclusive tests at source hash
    `207ce90d217ee2d57dcc02c06b22be85f46143b37a01ebc474fce5805b796b06`
    (request `f61f6004280e4dc584daff1969f6a8f7`), and Unity reported 0 compiler
    errors and 0 warnings. The runtime, Editor, and test generated projects
    also compile sequentially with 0 errors and 0 warnings. The refreshed
    public-API snapshot remains current at 94 assemblies, 694 types, and 3,670
    APIs with API-surface fingerprint
    `b711ab0a098dc53c0f67677562e58842ada524d985c902083f075b27b6c8349b`
    and evidence-map fingerprint
    `bd73b00bf41baff9ec87f15a47c00f095bbedafbb1f1b5f3bd1b8cfe2428305f`.
    Manual visual inspection, allocation and frame-budget profiling, Play Mode,
    and target-device input remain pending.
  - Verified (switch, migration, and loading ownership correction):
    `UGuiSwitchView` remains an `IToggleView` adapter over native UGUI Toggle,
    owns track/handle state and unscaled motion, applies presenter writes without
    notification, forwards one user event, survives disable/re-enable, and has
    direct contract evidence for validation, interactability, visibility, and
    state. Game owns the styled `Switch.prefab`; Settings consumes it without a
    new Foundation dependency. The Localization migration window now exposes
    explicit whole-project and selected-folder scope actions, caches scan results
    outside repaint, summarizes readiness, filters/searches rows, and disables
    apply until valid candidates are selected. The obsolete Game-only font batch
    tool was removed, leaving one reusable migration workflow.
  - Verified (visual-owner handoff): startup prepares Loading hidden, initializes
    Persistent, loads saved settings, and only then enters/reveals startup Loading,
    so saved locale and font state precede its first visible copy. Startup Loading
    and Navigation Loading are separate scene, catalog, and Addressable identities.
    Gameplay selects Navigation Loading through `GameplayConfig`; transition owns
    cover/reveal while Loading owns long-running progress, and previous/temporary
    scene owners unload under cover before the destination is revealed.
  - Verified (adaptive loading-screen composition): `LoadingView` now owns only
    shared fade, visibility, localized percentage arguments, and Filled Image
    progress. The localized Message prefab remains the sole owner of
    `ui.loading.progress`; GameFlow diagnostic text is not forwarded as a key.
    `StartupLoadingView` is a static concrete profile, while
    `NavigationLoadingView` exclusively owns its indicator transform, rotation
    speed, start, cancellation, and cleanup. Both imported scenes compose a
    reusable screen prefab as `SceneRoot/Canvas/Screen/PresentationRoot/VisualRoot`;
    Background remains edge-to-edge and `SafeArea/Content` owns Brand or
    Indicator plus Progress. Hiding VisualRoot does not disable the root
    `UnityUIScope`.
  - Verified (adaptive scaler public API): all six
    `UGuiAdaptiveCanvasScaler` records are reconciled. The component fixture
    proves construction; direct tests cover `Apply`, `Refresh`, both reference
    resolution properties, landscape and portrait switching, repeated-input
    suppression, invalid dimensions, `ScaleWithScreenSize`, and `Expand` on an
    iPad-class aspect ratio. Imported scene fixtures prove one scaler and one
    safe-area screen composition per loading scene. The changed Game loading
    surface is reconciled through imported concrete-type construction,
    `LoadingView.SetProgress` fill/key assertions, direct Navigation properties,
    and `Show`/`Hide` rotation ownership. Existing fade, visibility, cancellation,
    and flow contracts retain their earlier focused and real-Bootstrap evidence;
    the new protected shown/hidden seams are exercised by the concrete
    Navigation lifecycle test.
  - Validation (adaptive loading-screen composition): the final current-source
    filesystem bridge verified both required test assemblies with 0 compiler
    errors and 0 warnings and passed 14/14 focused Edit Mode tests with no skip
    or inconclusive result at source hash
    `47cd0a8562e928aa211c8edc51097b863a5d9f7b313b1f12968285d8a213bebc`
    (request `dc1fee7518104953aca1ced1b8e776dd`). The refreshed public-API snapshot
    contains 94 assemblies, 697 types, and 3,684 APIs with API-surface
    fingerprint
    `bfc87617d3d9b6445e2b21c38be11b29ce8e76db9b527155d66194046f1dc8d3`;
    its current candidate map has fingerprint
    `2d7a1bea05b0766f6bee27d6f663f3931dfc07efc1f2149573db9f3b98d8bc1c`.
    Portrait, landscape, and tablet visual inspection, target-device safe-area
    behavior, allocation, and frame-budget profiling remain explicit manual or
    device checkpoints; no visual or performance claim is made.
  - Validation (switch, migration, and loading ownership correction): Unity
    discovered all seven required assemblies and compiled current source with no
    error or warning. All seven generated runtime, Editor, and test projects built
    sequentially with 0 errors and 0 warnings. The final focused Edit Mode group
    passed 23/23 with no skip or inconclusive result at source hash
    `0e8a94fd7d95c0eda0ce0928c59526e45f5058a04f6c2fa45415c734dfc7f9e7`
    (request `7f1bc821737c4faabd0a68fe5b679d65`). The exact
    `GameplayEntryPlayModeTests.PointerRoundTrip_WhenApplicationRuns_PreservesOwnership`
    result passed 1/1 in fresh NUnit XML written 2026-08-24 16:48:20 local time
    and loaded `Menu -> NavigationLoading -> Gameplay -> NavigationLoading -> Menu`.
    The exact real-Bootstrap startup fixture also passed 1/1 in fresh NUnit XML
    written 2026-08-24 16:59:47 local time, reaching Menu and shutting down
    cleanly with the reordered startup pipeline. Both outer bridge calls timed
    out only after their Play Mode domain reloads. The refreshed public-API
    snapshot check and all six tool tests pass. Visual polish, glyph
    coverage, allocation, frame budget, and physical-device behavior remain
    explicit manual/device checkpoints.
  - Verified (MVP integration): the optional
    `UnityArchitect.Platforms.Unity.Presentation.MVP` assembly depends one way
    on Presentation and MVP. `UnityMvpUiScopeParticipant` adapts exactly one
    colocated `ViewRoot` to the nearest `UnityUIScope`, rejects foreign
    ownership, and requires no serialized participant list or global registry.
    Localization remains order `0`, presenters order `100`, and sensory
    feedback order `200`; exit and disposal reverse the discovered order.
    UI Navigation runtime retains no MVP or integration dependency, while its
    optional MVP authoring path adds and validates the adapter automatically.
  - Validation (MVP integration): the focused current-source group passed
    16/16 with no skipped or inconclusive tests at source hash
    `83ad4c97bffedeadabb01f5032576f584ee58beeb2a2917dd21cc2ff1215aae2`.
    The 37-package catalog is valid with 0 cycles, all 44 packaging tests pass,
    and MVP `0.1.0-beta.4`, Presentation MVP `0.1.0-beta.1`, and UI Navigation
    `0.1.0-beta.16` export deterministically and verify.
  - Verified (C1C): UGUI motion configuration validation, pointer/selection/
    submit state behavior, release motion, view listener ownership, busy tint,
    optional-indicator visibility, spinner validation, safe-area normalization and update
    suppression, and sensory-feedback lifecycle/cancellation have focused Edit
    Mode evidence.
  - Verified (C1C): the Game-owned sensory profile validates semantic cue
    mappings and the adapter routes mapped audio and optional haptics, handles
    unmapped cues, and honors cancellation with focused Edit Mode evidence.
  - Verified (C1C): `UnityLocalizedText.SetLocalizationKey` and
    `SetLiteralText` update runtime text ownership with focused Edit Mode
    evidence. Existing argument APIs remain evidence candidates rather than
    being promoted by this slice.
  - Authored proof (C1C): the imported base `ActionButton` and `LocalizedText`
    prefabs, motion and sensory configuration assets, Addressable click audio,
    and Persistent `UiSensoryFeedbackServiceInstaller` composition are present
    in a
    fresh architecture manifest. Busy is presentation-neutral, disables input,
    retains the base label without a mandatory spinner, and uses the shared
    motion tint. The Button uses transition `None`, leaving
    custom motion as the sole visual transition owner.
  - Verified (C1F correction): `ActionButton` composes its label as a nested
    instance of the shared `LocalizedText` prefab while preserving the view
    label reference, localization target and key, and button-specific layout
    and typography overrides. The first focused asset test exposed an invalid
    stripped-component reference; after correcting the prefab serialization,
    the current-source Unity bridge compiled with 0 errors/0 warnings and
    passed 7/7 ActionButton asset and view tests at source hash
    `5443d61a6d280e929d4c2bf1dfc9af27e9ab86e11755338d09df3818faa8e087`.
    Both affected generated test projects built with 0 errors/0 warnings; the
    fresh architecture manifest passed Doctor 9/9 and evaluation 6/6.
  - Validation (C1C): Unity compiled all affected assemblies with 0 errors and
    0 warnings. The first bounded 40-test run passed 37 tests and exposed three
    test-harness assertion/lifecycle issues; after correcting only those tests,
    the exact affected fixtures passed 8/8. Generated Presentation,
    Localization, and Game test projects each build with 0 errors/0 warnings.
  - Verified (sensory semantics): the provider-neutral public surface is named
    `IUiSensoryFeedbackService` and `UiSensoryFeedbackCue`, the UGUI participant
    is `UGuiButtonSensoryFeedback`, and Game owns the concrete
    `UiSensoryFeedbackProfile`, adapter, and installer. This boundary contains
    audio and optional haptics only; warning, error, success, and other visible
    notification policy remain outside the sensory profile. The profile audio
    field uses the Audio module's catalog-backed `[AudioAddress]` authoring
    contract instead of an unconstrained string field. Renamed scripts, tests,
    prefab, scene, and configuration asset retained their Unity GUIDs and
    serialized references; the complete Assets `.meta` scan found no duplicate
    GUIDs. Migration attributes preserve the former serialized type and field
    names where Unity compatibility requires them.
  - Validation (sensory semantics): the current-source Unity bridge compiled
    with 0 errors and 0 warnings and passed 17/17 focused Edit Mode tests at
    source hash
    `af08076724a03730de24772010a100e9d1d2669e19d87a5c79fc5abdb9c30ae6`
    (request `97dd991598c146c196606e8c8955bf03`).
    All five affected generated projects built with 0 errors and 0 warnings;
    the bounded authoring validator reported 0 errors and 0 warnings; and the
    refreshed architecture manifest passed Doctor 9/9 and evaluation 6/6.
    Making the existing Audio catalog picker searchable remains a separate
    Audio Editor-tool slice and is not claimed by this migration.
  - Verified (C1D): `IUiScopeParticipant` and `UnityUIScope` provide automatic
    participant discovery with declared ordering, nearest-scope isolation,
    failure rollback, reverse cleanup, and idempotent repeated lifecycle
    behavior. `UGuiButtonSensoryFeedback` participates at the sensory-feedback
    order.
  - Validation (C1D): the current-source Unity bridge compiled with 0 errors
    and 0 warnings and passed 12/12 focused Edit Mode tests at source hash
    `e158da2f6f559597a7d38b810046f74c5d03497d0fc3280f929a161f95e1209a`.
    All four affected generated projects built with 0 errors/0 warnings;
    bounded authoring checks passed, and the fresh architecture manifest passed
    Doctor 9/9 and evaluation 6/6.
  - Verified (C1E): generated UI Navigation popups create one root
    `UnityUIScope` and one navigation lifecycle bridge. The bridge preserves
    legacy participants, filters duplicate scope-owned UI participants, rolls
    back both lifecycle groups on failure, and cleans them up in reverse order.
    The runtime and Editor assemblies depend one way on generic Presentation
    contracts and do not reference UGUI Presentation, MVP, Localization, or
    Game assemblies.
  - Validation (C1E): the current-source Unity bridge compiled with 0 errors
    and 0 warnings and passed 6/6 focused Edit Mode tests at source hash
    `d470acb83cedbe2b20da6d3361339a748e7f8ef6b072147a3121552b287ea730`.
    All three affected generated projects built with 0 errors/0 warnings, and
    the fresh architecture manifest passed Doctor 9/9 and evaluation 6/6.
    Diff, `.meta`, and GUID hygiene passed. The bounded authoring validator
    still reports the pre-existing multiple-top-level-type layout of
    `UINavigationPopupAuthoringService.cs`; splitting that legacy file is a
    separate mechanical migration, not part of C1E.
  - Verified (C2A): resident scene screens now use the same optional
    `UnityUINavigationScopeLifecycleBridge` contract as dynamic popups. The
    provider initializes each resident bridge once, enters on the first lease,
    exits on the final release, rolls back failed initialization in reverse,
    and disposes all resident scope ownership in reverse declaration order.
    Duplicate leases are reference-counted, and resident targets without a
    bridge preserve the previous no-lifecycle behavior.
  - Validation (C2A): both generated UINavigation projects built with 0 errors
    and 0 warnings. The current-source Unity bridge compiled with 0 errors and
    0 warnings and passed all 12 UINavigation Edit Mode tests at source hash
    `746bf8a7f8bd785e70cc55ddfe6374ac9046108bede1ef1fdbaeb1c58d91b18a`,
    covering resident initialization, acquire/release, duplicate leases,
    enter rollback and retry, legacy targets, reverse provider cleanup, and the
    existing dynamic bridge and popup-authoring contracts. Diff, `.meta`, and
    GUID hygiene passed. The bounded authoring validator still reports the
    three pre-existing dotted partial-provider filenames; `AssemblyInfo.cs`
    also produces the expected no-primary-type warning. Neither finding is a
    new runtime or asset-authoring defect in C2A.
  - Verified (C2A integration): `UnityUINavigationInstaller` registers one
    scene lifetime that eagerly resolves the navigation service before
    `UnitySceneRoot` initializes ordinary lifecycle participants. The initial
    resident lease therefore initializes and enters its UI scope without a
    root participant being responsible for service resolution. The lifetime
    is idempotent, retryable after resolution failure, cancellation-aware, and
    does not duplicate service disposal ownership held by the scene resolver.
  - Validation (C2A integration): the current-source Unity bridge compiled
    with 0 errors and 0 warnings and passed all 16 UINavigation Edit Mode tests
    at source hash
    `a2cfeb331e8cec195cb0f50286b27d20412cbdede02c2b3f313b4f1ebaeb5f4c`.
    The integration fixture verified UI scope initialization and entry before
    ordinary scene-root participants, then exact-once reverse shutdown. Both
    generated UINavigation projects also built with 0 errors and 0 warnings.
  - Verified (C2A deferred activation): the default public
    `UINavigationService` constructor and `UINavigationModule` remain
    immediately initialized for existing and non-Unity consumers. The Unity
    installer selects deferred construction, allowing DI to cache the service
    before its scene lifetime resolves the target provider and commits the
    initial resident lease. A participant in that resident `UnityUIScope` can
    resolve the same cached `IUIScreenNavigator` without recursive service
    construction. Public `UINavigationService.Initialize()` is idempotent,
    rejects disposed instances, cleans a rejected initial lease before a
    retry, and leaves navigation operations unavailable until activation
    commits.
  - Validation (C2A deferred activation): all three affected generated
    projects built with 0 errors and 0 warnings. The current-source Unity
    bridge compiled with 0 errors and 0 warnings and passed all 21 UINavigation
    Edit Mode tests at source hash
    `d9adf3f3dc6d310c55ddf5c3b0974b8e89e368667f0a38494bc76480937ed1f3`.
    The integration fixture proves the full DI cycle closes: the deferred
    service is cached, the provider initializes and enters the initial
    resident scope, its UI participant resolves the same navigator, and the
    ordinary scene-root participant resolves that instance afterward. Focused
    service tests cover default compatibility, pre-activation rejection,
    idempotence, failure cleanup and retry, and disposal before activation.
    Diff, asset/`.meta`, GUID, and generated-project discovery checks passed;
    the refreshed architecture manifest passed Doctor 9/9 and evaluation 6/6.
    The new and normally named paths pass the bounded authoring validator with
    0 findings. Its full exact-path run reports only the existing dotted
    partial filename `UINavigationService.Operations.cs`, whose mechanical
    rename remains outside this behavior slice.
    Menu composition was deferred to and completed in the separately approved
    Campaign 1 / Slice B Game-owned slice.
  - Verified (Campaign 1 / Slice A value controls): `ISliderView` owns
    presentation-neutral `ValueChanged`, `Value`, interactable, visibility,
    and no-notify presenter-write semantics. `IToggleView` owns the equivalent
    `ValueChanged`, `IsOn`, interactable, visibility, and no-notify write
    semantics. `UGuiSliderView` and `UGuiToggleView` implement those contracts
    through native Unity Slider and Toggle state/input bridges without adding
    UGUI to the base Presentation assembly. Programmatic writes do not emit a
    user event; native user changes forward exactly once.
  - Authored proof (Campaign 1 / Slice A value controls): Game owns reusable
    `Slider.prefab` and `Toggle.prefab` atoms. Native controls own their input
    and value state; the shared visual-state view owns replaceable art. They
    contain no hard Localization, MVP,
    Audio, Haptics, UI Navigation, or Game dependency in either Presentation
    package; a later labeled Settings composite nests the shared
    `LocalizedText.prefab` instead of duplicating a text implementation.
  - Validation (Campaign 1 / Slice A value controls): Unity imported source
    hash `bb51fbe2c83d7303674de90432b4e80370c78229e7e970e0df3c47791797ed14`
    with 0 compiler errors and 0 warnings and passed 14/14 focused Edit Mode
    tests with no skip or inconclusive result (request
    `ebbf35bfd76a4cb4a98890aa0c8491bf`). The Presentation runtime, UGUI adapter,
    Presentation tests, and Game tests generated projects each built with 0
    errors and 0 warnings. Presentation and Presentation UGUI
    `0.1.0-beta.3` exported and verified as 31 and 67 files. The 37-package
    catalog has no cycle, all 44 packaging tests pass, and the refreshed
    Architecture Manifest passes Doctor 9/9 and evaluation 6/6.
  - Verified (Campaign 1 / Slice B Menu composition):
    `UnityUINavigationInstaller` automatically discovers inactive resident
    `UnityUINavigationScreen` targets under its nearest `UnitySceneRoot`, sorts
    discovered targets deterministically by route, preserves explicit
    Additional Targets first, deduplicates the same component across explicit
    and discovered sources, and rejects duplicate explicit components or route
    identities with actionable messages. Discovery does not cross the nearest
    scene-root boundary. The Editor route utility exposes the merged resident
    route set and invalidates its cache on hierarchy, project, Undo, and Play
    Mode changes.
  - Authored proof (Campaign 1 / Slice B Menu composition): the Game-owned Menu
    scene contains one local scene service scope and one UI Navigation installer
    with no manually registered resident targets. `MenuScreen.prefab` owns the
    `screens/menu` resident screen, navigation lifecycle bridge, shared UI
    scope, localization scope, and a nested instance of the common
    `LocalizedText.prefab`. At the Slice B boundary its title still used a
    literal because the localization catalog change belonged to Slice C; the
    Slice C record below supersedes that temporary content state. No Game
    runtime assembly dependency was added in Slice B.
  - Validation (Campaign 1 / Slice B Menu composition): Unity imported source
    hash `98e6d00179d55d65891f196d608115caa4ba0d0790826b06ce9e350661fe2d2f`
    with 0 compiler errors and 0 warnings and passed 9/9 focused Edit Mode tests
    with no skip or inconclusive result (request
    `92b80581d2b94fca8f899d31c871d354`). The runtime, Editor, UI Navigation tests,
    and Game tests generated projects built with 0 errors and 0 warnings. UI
    Navigation `0.1.0-beta.17` exported and verified as 106 files. All 44
    packaging tests passed, the 37-package catalog has no cycle, and the fresh
    Architecture Manifest passes Doctor 9/9 and evaluation 6/6. This is source,
    import, lifecycle, and scene-composition evidence; it does not claim visual,
    Play Mode input, target-device, allocation, or frame-budget behavior.
  - Verified (Campaign 1 / Slice C Settings popup): `MenuPresenter` serializes
    repeated Settings requests and presents route `settings` through
    `IUIPopupService`. `SettingsPresenter` binds all current values, forwards
    user-only slider and toggle events, cycles available locales and quality
    presets, resets defaults, serializes save and close operations, restores
    interaction after completion or failure, logs failures through a typed
    source, and removes listeners outside its active lifecycle.
    `IGameSettingsPersistence.Changed` reports dirty, save, load, read-only, and
    failure state transitions while isolating a throwing subscriber.
  - Authored proof (Campaign 1 / Slice C Settings popup): Menu remains the only
    resident screen. Its shared ActionButton presents a catalog-owned popup at
    route `settings` and Addressable key `ui/popups/settings`. The catalog uses
    KeepAlive with no preload. `SettingsPopup.prefab` owns one popup navigation
    target, fade transition, navigation lifecycle bridge, shared UI scope,
    Localization and MVP participants, three shared Slider prefabs, one shared
    Toggle prefab, five shared ActionButton prefabs, and shared localized text.
    The Menu title and complete Settings content provide the same keys in all
    four configured locales. No reusable Presentation or UI Navigation package
    gained a Game, Localization, MVP, Audio, or Haptics dependency.
  - Integration proof (Campaign 1 / Slice C Settings popup): the Game-owned
    Menu scene initializes through its local service scope, opens the real
    Settings popup through the catalog resource boundary, enters popup UI and
    MVP scopes, dismisses it, reopens the same KeepAlive instance without a
    second resource instantiation, then releases that instance exactly once
    when the scene scope shuts down.
  - Validation (Campaign 1 / Slice C Settings popup): Unity imported the
    complete production and test batch with 0 compiler errors and 0 warnings.
    Ten unchanged focused cases passed together; after correcting only the
    lifecycle participant-count assertion, the previously failing case passed
    1/1 at source hash
    `cb708c7787a60e33e7c9d08e372b6fa98a70a984e4d2715831f993b924dd50e1`
    (request `e8626ea2a1424040ada5f223bd3c57d6`). Generated Game runtime and
    test projects built sequentially with 0 errors and 0 warnings. The fresh
    Architecture Manifest passes Doctor 9/9 and evaluation 6/6. This does not
    establish real pointer or touch input, animation feel, font coverage,
    audio or haptic output, target-device allocation, or frame budget; those
    remain Slice D.
  - Authored proof (Campaign 1 / Slice D assurance): Game-owned prefabs retain
    their GUIDs under explicit `Controls`, `Text`, `Screens/Menu`, and
    `Popups/Settings` owners. The Settings popup uses a semantic
    `ViewRoot/Panel` hierarchy with Header, grouped Content sections, and
    Footer. `ISettingsView` now names selectable language and quality outputs
    as values and reports `SaveStatus`; serialized `SettingsView` references
    retain migration attributes. `Persistent.unity` owns the one shared
    `EventSystem` and `InputSystemUIInputModule`, with no duplicate bridge in
    the application Menu scene. Focused tests cover empty option sets,
    deactivation, cancellation/disposal, failed dismiss, read-only and provider
    failure notifications, semantic prefab composition, and a pointer-driven
    Play Mode open/change/close/KeepAlive-reopen/shutdown flow.
  - Current Slice D validation boundary: generated `UnityArchitect.Game` and
    `UnityArchitect.Game.Tests` projects compile sequentially with 0 errors and
    0 warnings, and bounded authoring validation passes with no issue. Unity
    imported source hash
    `84ad16b9213c642c9e170b39520ac1217384655d87a431f5f61b3e73a4e0bf3c`
    with no compiler diagnostic and passed 22/22 focused Edit Mode cases with
    no skip or inconclusive result (request
    `cfcd308517c94312bed8260c3e6e7f82`). The exact headless
    `PointerFlow_WhenApplicationRuns_UsesSharedInputAndKeepAlivePopup` case
    then passed 1/1 with no failure, skip, or inconclusive result. It resolves
    persistent settings through `ISharedServiceProvider`, waits on the public
    ActionButton busy contract until each Menu-local navigation operation
    commits, and verifies pointer open, language change, close, KeepAlive reuse,
    second close, and application shutdown. Earlier bridge timeouts and
    diagnostic fixture failures are not product evidence. Architecture Doctor
    passes 9/9 and evaluation passes 6/6 on fresh manifest project fingerprint
    `632590a74a3af5587c712fcdcf2288a3613edb1938b1e5913b7cbce039b005d3`.
    Physical touch and target-device behavior remain pending.
  - Current inventory boundary: the deterministic snapshot contains 3,670
    APIs, including 229 primary Presentation entries split 142 fresh-reference,
    35 passive-review, and 52 missing candidates, plus 182 primary UI Navigation
    entries split 43 fresh-reference, 40 passive-review, and 99 missing
    candidates. Candidate mapping remains
    navigation evidence rather than automatic semantic verification. The
    snapshot drift check passes; tool tests were intentionally not rerun while
    the user is still changing the UI shape. The current API-surface fingerprint
    is
    `48b0d64bd1fe75e5425aaf1c237c5a4b128179ea90147e8631a10a1d0a371e32`
    and candidate-map fingerprint
    `92867215d0b1c3a61531310bf375b8e4df6829d6371f84b56a6bc69a7867e04a`.
  - Gap: no visual-quality, frame-budget, allocation, touch, haptic, audio-device,
    locale-font, or full screen-lifecycle claim exists yet. UI Toolkit and DOTS
    remain evaluated migration options, not implemented runtime dependencies.
- **Privacy — Inventory Pending**
  - October 11 authoring addition: `PrivacyPurposeIdAttribute` is passive metadata
    consumed by public `PrivacyProviderEditor.OnInspectorGUI()`;
    `PrivacyProviderEditor.Configuration` supplies the Manager-owned context.
    Standalone inspection uses an explicit temporary catalog context. Existing
    serialized purpose IDs and runtime provider APIs remain compatible. The real
    app-owned provider Inspector callback has scoped selection, missing/duplicate
    rejection, changed-context and Undo evidence in `PrivacyProviderEditorTests`.
    Privacy follow-up request `02c2e9e3756a4626a57977eba3c2546d` passes 5/5,
    including destroyed-Inspector rejection, with zero compiler diagnostics.
    Full Inspector mouse/keyboard behavior remains pending; no module promotion.

  - Verified focused API evidence: `PrivacyPurposeReference` exposes a validated
    Catalog plus stable purpose ID, preserves an optional empty reference, and
    rejects missing Catalog purposes. Its property drawer offers a Catalog
    picker, preserves a stale serialized ID for explicit repair, and performs
    no project-wide scan during repaint.
  - Verified focused Game composition evidence: one Persistent installer owns
    `PrivacyConfiguration`; a sequential startup step precedes Analytics and
    Advertising; the App-Owned provider owns only `analytics`; Consent Flow is
    initially disabled and therefore preserves the provider while resolving
    the purpose as `NotRequired`. Analytics consumes the purpose through the
    typed reference. Advertising consent remains a separate provider-owned
    decision.
  - Campaign 5A2 verified composition evidence: the Game configuration enables consent
    flow for the app-owned `analytics` purpose, while Analytics independently
    owns whether the corresponding consent popup and blocking startup step are
    active. With no Analytics consent presentation config, the registered
    requirement is a no-op; Privacy itself, Advertising CMP, tracking
    authorization, age or parental policy, and account-data rights remain
    separately optional. Allow and Decline use the existing typed decision
    service rather than a generic application privacy controller. The
    current-source Game suite passed its requirement, cancellation, shutdown,
    startup-order, policy, prefab, and localization checks under request
    `a5486755b21b47db9bbae9381ecdf020`.
  - Package evidence: base Privacy `0.1.0-beta.5` exported and verified with 62
    files, catalog validation passed, and exact-path authoring validation found
    no issue. Privacy runtime, Editor, tests, Game, and Game Tests compile with
    zero source errors and warnings.
  - Unity validation: exact source hash
    `ba2e21bbd39b895a0b1fe847d725b81c256c59ae5dfd513402f352e2f6d0a39f`
    discovered the two required test assemblies and passed 18/18 focused Edit
    Mode tests in 9.015 seconds under request
    `158bdd4b999b49a59549f78f2c846a22`, with zero compiler errors, warnings,
    failures, skips, or inconclusive results.
  - Pending evidence: unexpected provider submission failure, App-Owned
    persistence and policy-version invalidation, revocation, regions/age
    rules, visual device behavior, and target-device provider behavior remain
    later Campaign 5 checkpoints.
- **Quality — Inventory Pending**
  - Evidence candidate: Game applies saved quality during startup.
  - Gap: preset validation, apply results, fallback, and platform behavior.
- **RemoteConfig — Evidence Mapping**
  - R6I (2026-10-05): the real RemoteConfigConfig.cacheKey consumer persists
    generated/renamed values and Undo/Redo outcomes through per-asset save,
    unload and synchronous reimport. Four new isolated-asset cases pass; see
    the dated consumer record below. Native Inspector/provider gates remain open.
  - Verified (provider-neutral domain/config): typed String, Boolean, Integer,
    Number, and validated compact JSON values preserve their declared schema;
    missing and mismatched typed access fails explicitly. Provider results are
    reconciled against declared defaults, invalid types retain fallback state,
    identical refreshes suppress change notification while reapplying outputs,
    persisted JSON round-trips through cache, schema changes reconcile cached
    entries, and disposal cancels an active refresh without committing it.
  - Verified (Unity configuration boundary): normalized duplicate logical keys,
    duplicate resolved Android/iOS provider keys, mismatched Variable types,
    and out-of-range Integer-to-`IntVariable` writes fail validation. Platform
    provider keys map back to stable logical snapshot/cache keys. Variable
    output is explicit and optional: disabled output preserves its assigned
    asset without writing, enabled JSON writes compact text to `StringVariable`,
    and legacy assigned outputs migrate to enabled writing.
  - Verified (optional cache slice): disabling persisted cache allows provider
    refresh with no `ISaveService`, skips `SaveModule` in the Unity module
    dependency list, and does not require a cache key. Cache-enabled defaults
    remain backward compatible and continue through the existing persisted
    snapshot contract.
  - Verified (Firebase local adapter boundary): production, development, and
    custom fetch policies validate; a valid source constructs without starting
    Firebase; provider defaults cover Firebase String, Boolean, Number, and
    JSON formats. Actual SDK initialization, fetch/activate, console values,
    transport behavior, and device lifecycle remain provider checkpoints.
  - Validation: Unity imported the current runtime/Editor/test source with zero
    compiler errors and warnings. The optional-cache and authoring slice passed
    20/20 focused base Edit Mode tests at source hash
    `454aaf00ccb77d30661fd170697361c23e40931a07903bff41a6b2dba27139bc`
    (request `9c7fdf3f4c96439abb96af81262f3766`). Systems Save,
    Platforms Unity Save, Save Editor, Systems Remote Config, Platforms Unity
    Remote Config, Remote Config Editor, and Remote Config Tests then compiled
    sequentially with zero warnings/errors. The earlier combined behavioral
    run passed 22/22 focused base and Firebase Edit Mode tests at source hash
    `8b01a20f251896af2366bbbe49f19418063aadf6324aabab81a9ea63ead363e8`
    (request `2d425dd4e5634f3e811ec981d1d4fede`); the subsequent current-source compile
    for documentation and private naming cleanup passed at hash
    `f910369b6e6367e94865f36f45d6d1ace7f8e6c585ff48e97ffdc59b49ce0a69`.
    Package catalog validation passes; base beta.2 exports/verifies 60 files
    and Firebase beta.2 exports/verifies 28 files.
  - Adoption status: configured system. The Manager is justified because setup
    repeatedly crosses a config asset, typed defaults, optional platform keys,
    provider asset, cache policy, and optional standard Variable assets. It
    caches discovery outside `OnGUI`, disables mutation while Unity is busy,
    validates/compacts JSON, exposes provider/cache fields as advanced setup,
    and owns create/edit/confirmed-remove plus drag reorder when search is
    clear. The config Inspector provides clickable navigation rather than a
    second mutation workflow. Manual caret, drag, layout/reopen review and a
    fresh consumer import are pending; no permanent Runtime Debug page is
    justified for asset authoring.
  - Current inventory boundary: 117 owned public/protected APIs are mapped as
    11 fresh reference candidates, 34 stale reference candidates, 10 passive
    owning-contract reviews, 15 stale passive reviews, 3 provider-pending, and
    44 missing candidates. Candidate mapping is navigation evidence, not a
    semantic completion claim. The current API-surface fingerprint is
    `bf2cb0e937a62ddafa5a8bb8afffa46869d5fcb4d0b3b860568c8e3c2b295f5c`
    and candidate-map fingerprint is
    `5b880323469dd4b7df8da8b9c1f1719e8ce948ca1822e7b9a9f032100ea4735a`.
  - Verified Game consumer: `analytics_collection_enabled` uses a stable
    logical Boolean key, enabled default, and explicit output Variable. The
    Game-owned Analytics policy coordinator consumes that typed output and
    refreshes on a stable offline-to-online transition without adding an
    Analytics dependency to RemoteConfig.
  - Gap: full member-level semantic reconciliation, refresh variants beyond
    the covered lifecycle, manual Editor UX, fresh-project adoption, real
    Firebase, and target-device checkpoints remain pending.
- **Resource — Evidence Mapping**
  - Refactor Batch 5 (2026-11-29): added `IUnityAssetMemory`
    (`UnloadUnusedAssetsAsync`) and a throttled low-memory unloader; the Game
    route navigator unloads unused assets in its covered cleanup stage. Unity
    bridge `55819edc6c7d41758346f0a2afa7d652` passed 377/377 focused tests.
    Inventory regeneration deferred (needs the .NET 9 SDK).
  - Verified (CF15–CF16 Editor freshness, 2026-10-11): request
    `8291252834a54ee5b02fecf2f59cb8f5`, source hash
    `45d25b145a7789cbf03502023b9124470c53e6ba3ee8c1db4daf967c55d9c5d5`,
    passed 44/44 combined Resource/LocalNotifications Edit Mode tests with zero
    compiler diagnostics. New cases cover source identity/removal/duplicates,
    changed targets, multi-object Resource Undo, notification assignment Undo,
    replacement-reference preservation, invalid paths and destroyed owners.
    Native popup/menu/file-dialog, collection-reorder interaction and busy-state
    interaction remain unverified; this does not establish device behavior.
  - Evidence candidate: startup scene loading uses resource contracts.
  - Verified (C2A consumer slice): the entry flow preloads a catalog-backed
    level address, releases the preload handle, instantiates one owned level
    under the Gameplay content root, transfers that instance only after scene
    commit, and releases it on return. Contract tests cover resource-load
    failure rollback and no leaked instance; Play Mode observes one live
    instance in Gameplay and zero after return.
  - Verified (C2B local assurance): the domain service validates keys before
    provider access, rejects null or already-released handles, returns owned
    handles unchanged, releases exactly once when cancellation arrives after
    acquisition, and composes through `ResourceModule`. Legacy GameObject
    extension overloads forward stable parent/world-space defaults and component
    release to the owning service.
  - Validation (C2B): the dedicated Resource test assembly builds with zero
    warnings/errors and is part of the 35/35 current-source Edit Mode result.
    Its candidate split is 30 fresh, 3 passive, and 3 missing.
  - Verified (authoring picker slice): `ResourceAddressAttribute` constrains an
    ordinary serialized string field to catalog entries matching its Unity
    asset type and optional address prefix. The shared picker caches the
    Addressables snapshot, invalidates on Addressables or project changes,
    surfaces missing or duplicate addresses, and applies selection through
    serialized properties with Undo. The Game level field accepts only
    `GameObject` entries under `gameplay/levels/`; the picker does not create or
    register Addressables content.
  - Validation (authoring picker slice): the Resource runtime and Resource
    Editor assemblies compile with 0 errors and 0 warnings, and their focused
    authoring fixtures are included in the 8/8 current-source result at
    `90d328bfbf885e4af4110b3b35c558fcf522569ef5ad38fc371e53ccca43611e`.
  - Gap: the raw legacy Addressables GameObject success/release provider path,
    wider cache and warm-instance APIs, retry/provider failures, and the full
    cancellation timing matrix remain pending.
- **Save — Evidence Mapping**
  - CF17–CF18 (2026-10-11): Editor config discovery auto-selects only a unique
    asset; ambiguous projects choose an explicit typed config in Save Manager.
    Destructive callbacks recheck busy state and the confirmed directory before
    mutation. Request `65744efb9bf54be88fc3b3e73d859453`, source hash
    `38fdb93cd13acfc49acfc8ebd173ea63cf757a5edb300b0a61c935b57826d043`,
    passed 40/40 deletion/import tests with zero compiler diagnostics. Tests use
    isolated files and synthetic busy/deletion callbacks; real PlayerPrefs clearing
    and native confirmation interaction are not claimed.
  - Evidence candidate: settings persistence uses versioned save.
  - Verified (shared key authoring slice): `[SaveKey]` marks a serialized
    string without module-specific arguments. The Save-owned PropertyDrawer
    keeps assigned keys read-only, exposes the common asset-name Generate
    action only while a single selected value is empty, and moves an existing
    key into an explicit Rename draft. Only Save validates and commits through
    `SaveKeyValidator`; Cancel preserves the original. Generation normalizes
    the owning asset name to lowercase hyphen form; the resulting key remains
    stable across later asset renames.
    Systems Save, Platforms Unity Save, and Save Editor compile with zero
    warnings/errors at the current Remote Config slice hash
    `454aaf00ccb77d30661fd170697361c23e40931a07903bff41a6b2dba27139bc`.
    The immediate Apply/Repaint and asset-name generator correction imported
    with zero compiler errors/warnings at source hash
    `db0c7fa4759a9da43b6b948b94a37ff7954fc560dd7880cbab6ede0d2682fea3`.
    Visual focus, generated-value rendering, and multi-Inspector interaction
    remain a manual Editor check.
  - Verified (bounded R6A-D slices, 2026-10-05): read/cancellation, recoverable-key
    inspection, migration bounds/chains, storage shutdown/write-error recovery,
    service/Unity serializer and envelope corruption workflows. See the dated
    member mappings below; final focused group passes 173/173.
  - Inventory reconciled (R6G, 2026-10-05): 88 current entries across 19 public
    types and three assemblies, each classified in the exact mapping below.
    R6E-F adds deletion/import method-level regression evidence (207/207 in R6F).
  - R6H verifies generator behavior and actual drawer mouse/key/Undo workflows
    in an isolated EditorWindow host (222/222 current-source cases).
  - Gap: legacy result-constructor semantics, production Inspector/asset-authoring
    interaction, active native commit/fallback fault
    injection, power-loss and target-device durability. Historical snapshot
    counts remain navigation only; inventory completion is not module completion.
- **Scene — Evidence Mapping**
  - B2 ownership continuation (2026-09-23), focused lifecycle verified:
    `SceneService.ShutdownAsync` now preserves earlier scenes while an unload
    remains owned, including rejected loader results. `UnitySceneOperation`
    retains pending roots and refuses unload after success-but-pending shutdown;
    `UnitySceneRoot.ShutdownAsync` retains pending scopes without repeating
    completed participant disposal. Internal scope shutdown preserves earlier
    lifetimes/resolver and initialization rejects a closing scope. Public
    signatures are unchanged. Updated SceneDomain and UnitySceneServiceScope
    cases plus the UnitySceneRoot/UnitySceneOperation cases cover the changed
    lifecycle contracts. Historical tests of continuing past failed scene
    unloads are superseded.
    Scene.Tests and Game.Tests sequential builds passed with zero errors and
    warnings; ten-path authoring and diff hygiene passed (static evidence only).
    Unity request `2212f5dcc187465da062a49c2550d3a1`, source hash
    `5b93a29b36350fa133b07798ca3d4156b98af85acb63359dbf32676b43835cef`,
    reached RunStarted with no compiler diagnostics or missing requested test
    assembly but returned pending after 300 seconds without NUnit XML. The
    owned Editor was stopped. An approved diagnostic continuation added leaf
    start/finish logs and the bridge expired that old token on restart.
    Request `b0cf3ac295ab4b7988ed49bd5a260582`, hash
    `b2718491d669e436c63673d9058390ee373f3826ae372445bb4f64aa9642d0da`,
    recorded 20 SceneDomain Passed callbacks, then an unmatched start for
    `UnitySceneOperationTests.UnloadAsync_WhenRootCleanupIsPending_RetainsRootForRetry`.
    The 120-second diagnostic bound returned pending without XML; the owned
    Editor was stopped and this newer token remains active. These are partial
    callbacks, not a successful suite result. Converting the two synchronous
    async-assertion waits to async Task direct-await tests preserved runtime
    threading and assertions. Corrective Unity request
    `5e9f3930dddb4095b253124faf706611`, source hash
    `fe745c93d305d66b2d30663c0b091c9b49eeb4b57772ebeddde88fad2ad19f1c`,
    passed the four Scene fixtures 33/33 with zero compiler warnings/errors,
    skipped or inconclusive tests, verified discovery and request-named XML.
    This closes the bounded B2 lifecycle gate.
    The subsequent real-loader Play Mode request
    `b3723869436f4c3f8c548bdd912f57c5`, source hash
    `049404003027d7d5a308a56f97e14f56f66542f24da855a5a3982747fee27fb9`,
    passed 3/3 cancellation-at-start, cancellation-at-completion and missing-key
    workflows. Each left no loading scene owned and successfully completed a
    real follow-up load/activate/unload. Unity reported zero compiler
    errors/warnings and produced the request-named XML. This closes the bounded
    Editor Addressables failure/retry checkpoint; device, OS-termination,
    visual continuity and performance behavior remain unverified. Module status
    is unchanged. See startup-loading-boundary.md, B2 and P0 Addressables.
  - P0.1B local evidence (2026-09-23): SceneService implements the Core opt-in
    cleanup-state contract. The Application-to-Scene failure/retry case proves
    retained ownership and no duplicate successful unload locally. The direct
    SceneDomain fixture passed 20/20. An existing queued-load cancellation test
    intermittently failed; checking cancellation after gate acquisition fixed
    that observed path, followed by 200 passing bounded repetitions with the
    original assertions. Unity `nunit-contract` subsequently passed the Core
    and Scene fixtures 30/30 with zero compiler diagnostics. These remain
    controlled operations, not real Addressables teardown. Exact hashes and earlier failed evidence
    are recorded in `startup-loading-boundary.md`, P0.1B.
  - Evidence candidate: the startup and shutdown Play Mode proof exists.
  - Verified lifecycle slice: `UnitySceneRoot.EnterAsync` rolls back the
    currently failing participant and earlier attempts in reverse for exception
    or cancellation, continues after exit failures, keeps the original failure
    first, and supports retry after successful rollback. The owning focused
    fixture is included in the 12/12 current-source activation suite dated
    2026-08-23.
  - Verified (Game application-routing consumer): direct `ApplicationRoute`
    assets identify Menu and Gameplay without scene-address strings, while
    `ApplicationRoutingConfig` selects the initial route and both loading
    owners. `IApplicationRouteNavigator` owns startup entry and later route
    handoffs; ordered `IApplicationRouteContributor` registrations return
    reverse-released leases for feature content. Focused tests verify config
    snapshots and registration, initial-route entry, release-on-exit,
    retain-until-shutdown, contributor ownership, failed-target rollback, and
    Gameplay content release. The real pointer round trip verifies Menu ->
    Navigation Loading -> Gameplay -> Navigation Loading -> Menu with one
    EventSystem, correct input-map ownership, no uncovered UI overlap, and one
    Addressable instance released on return.
  - Verified (C2B local assurance): definitions, registry identity/order,
    request building, progress-loader selection, repeated load reuse,
    activation/prepare/active-scene operations, unload, failed-enter cleanup and
    retry, registry sealing, in-memory GameScene/SceneCatalog authoring, and
    configured Bootstrap/catalog discovery have focused evidence. Existing root
    and scope fixtures remain the owning evidence for interface lifecycle calls.
  - Verified (2026-09-23 failure containment): an uncommitted failed
    Addressables scene handle calls release exactly once; a previous scene whose
    exit fails is re-entered before the active identity can change; and a route
    recovery failure clears the claimed current route while retaining Navigation
    Loading and the protective transition cover. The SceneService and route
    cases passed in request `ca8d9c9dc2a34338a1874c31679eddd8`; the superseding
    failed-handle ownership case passed in request
    `d21074ed6ac64de7a4b087b951a8eee7`. Visual handoff and actual Addressables
    provider behavior remain outside these focused Edit Mode results.
  - Validation (C2B): the expanded Scene test assembly builds with zero
    warnings/errors and is part of the 35/35 current-source Edit Mode result.
    Its candidate split is 74 fresh, 6 passive, and 30 missing.
  - Verified (2026-09-23 cancellation and compound failure): SceneService rejects
    a loader result delivered after caller cancellation or shutdown and unloads
    it exactly once with a non-cancelable token. Entry, source rollback, and
    failed unload errors survive aggregation; the failed target remains owned
    until an explicit unload retry succeeds. The SceneDomain fixture plus three
    route regressions passed 19/19 in request
    `30d5b53119bd4778b25991ffc9e44ffa`, source hash
    `473d97036f565b1bdb70227d22c26eeaf2edc5882f882a4ca45803e73de34721`.
    The expanded cases verify overlapping same-scene loads reuse one operation,
    queued-load cancellation, reverse-order shutdown despite multiple unload
    failures, disposal rejection while ownership remains, and retry of only
    failed scenes without repeating successful unloads.
    Five cross-scene cases verify load, activate, prepare, set-active, and unload
    wait behind an in-progress preparation and preserve the subsequent target
    entry. This is representative async serialization, not exhaustive stress.
    Controlled operations establish service decisions, not real provider or
    scene teardown behavior.
  - Verified (2026-09-23 startup integration): the existing Enter/Exit Play Mode
    test passed 1/1 in request `895fd4c238c84a9597ef25d01b3de9db`, source hash
    `5c8bd59d27d41e5995a1172b4d6a5369439603b31c6fd204a67fba459868bfa0`.
    Real Editor scenes reached the Menu route with Menu/Persistent initialized,
    Startup Loading/Splash/Bootstrap released and the transition revealed;
    shutdown cleared the application and unloaded Menu/Persistent. This verifies
    the normal path under Editor Addressables configuration, not injected
    provider failure, visual continuity, or mobile builds.
  - Verified (2026-09-23 Editor Addressables failure/cancellation): the expanded
    startup fixture passed 4/4 in request `91bdefd2d6cf4805976a6c2880206270`, hash
    `be5dc3028ad01eecbb7caad94223dc72fe97ec699046326b8efc9940c8c2acfe`.
    Direct real-loader calls reject a missing temporary address, clean up after
    cancellation at load start or completion, leave no Navigation Loading scene,
    and allow a subsequent load/init/unload with Menu still active. Assertions
    verify baseline scene counts, not total memory or handle reference counts.
    These are Editor provider results, not route visual/input recovery evidence.
  - Gap: forced real-provider unload errors, remote bundle/network failure,
    route visual/input recovery, and packaged mobile scene behavior,
    mutating Editor create/open/Addressables setup, and target-device scene
    timing remain pending.
- **Scheduling — Inventory Pending**
  - Verified (Campaign 3 consumer): scaled delayed work owns mission orb
    respawn, removes its handle when invoked, is canceled at completion or
    stop, and cannot respawn after the route lease releases. Mission pause
    leaves scaled work stopped while presentation remains responsive through
    the unscaled application UI path.
  - Validation: the scheduler consumer is included in the 22/22
    current-source Gameplay/Mission result at source hash
    `2ae63540dcd43125929173385885a06ff86864473797d22ddf83942dc554ca80`;
    the 1/1 Play Mode round trip exits Gameplay and releases every owned
    instance.
  - Gap: constructor/options validation, repeated scheduling, unscaled and
    realtime modes, callback budget, failure policies, cancellation races,
    service disposal, and the complete public surface remain unreconciled.
- **Threading — Inventory Pending**
  - Verified (Campaign 3 consumer): mission spawn planning is pure background
    work and crosses `IMainThreadDispatcher.InvokeAsync` before touching Unity
    scene objects. The real route flow uses the composed dispatcher and reaches
    active Gameplay; cancellation and prepare failure retain route-owned
    cleanup.
  - Validation: factory and route integration are included in the 22/22
    current-source Gameplay/Mission result at source hash
    `2ae63540dcd43125929173385885a06ff86864473797d22ddf83942dc554ca80`;
    the scene round trip passed 1/1 through shutdown.
  - Gap: immediate main-thread execution, `TryPost`, generic invoke, queue
    limits, cancellation before dispatch, pending work during disposal,
    callback failure, backpressure, and the complete public surface remain
    unreconciled.
- **Time — Inventory Pending**
  - Verified (Campaign 3 consumer): movement and the mission timer consume the
    game clock; focus, Unity pause, and manual pause own independent nested
    handles; scaled respawn cooperates with that pause policy; releasing the
    mission disposes all handles before scene-owned objects are released.
  - Validation: pause, timeout, movement, scheduling interaction, and cleanup
    are included in the 22/22 current-source Gameplay/Mission result at source
    hash
    `2ae63540dcd43125929173385885a06ff86864473797d22ddf83942dc554ca80`;
    the Play Mode scene round trip passed 1/1 in 20.70 seconds.
  - Gap: `SystemClock`, realtime and unscaled observations, time-scale change
    events, invalid scale values, repeated disposal, fixed-delta behavior, and
    physical focus/background timing remain unreconciled or device pending.
- **Transition — Evidence Mapping**
  - Evidence candidate: startup verifies transition handoff.
  - Verified (Game application-routing consumer): a source route remains owned
    until Navigation Loading is visible, and Navigation Loading remains the
    visual owner while the target route loads and prepares. The navigator
    covers before active-scene commit, releases the exited route only after the
    target commits, unloads Navigation Loading, then reveals. Pre-commit failure
    restores the source route and releases partial target ownership. When
    Navigation Loading is omitted, the source remains visible through inactive
    target loading, then the shared transition covers target activation,
    preparation, commit, and source release. The real pointer Play Mode round
    trip completes both transitions without uncovered Menu/Gameplay overlap.
  - Verified (C2B local assurance): cover/reveal failure and cancellation restore
    presentation state and release the operation gate; repeated interface calls
    and immediate calls preserve requested covered/blocking state. The concrete
    CanvasGroup visual validates ownership, covers/reveals at zero duration, and
    rejects invalid duration; config and blocker validation are exercised.
  - Validation (C2B): the expanded Transition test assembly builds with zero
    warnings/errors and is part of the 35/35 current-source Edit Mode result.
    Its candidate split is 31 fresh, 5 passive, and 16 missing.
  - Gap: Inspector authoring behavior, queued concurrent calls, visible timed
    animation quality, allocation, frame budget, and target-device timing remain
    pending.
- **UINavigation — Inventory Pending**
  - October 11 owner-context authoring: existing public ScreenRoute/PopupRoute
    drawers now use a temporary selected scene installer. The new internal
    context resolves that installer's screens and multiple catalogs and guards
    delayed writes; no runtime/public contract or stored identifier changes.
    Two assemblies compile; request `cba714ba70ff446fae3c5c854f1ba90a` passed
    14/14 owning Edit Mode cases with zero compiler diagnostics. Source identity,
    exact new cases and acceptance limits are recorded in ProjectReview's
    owner-context section. Native Inspector interaction and actual consumer
    service resolution are not established by this authoring test group.
  - Evidence candidate: scope lifecycle tests exist.
  - Verified shutdown drain (2026-09-22): `UINavigationService.ShutdownAsync`
    cancels pending navigation and shares a terminal task that completes only
    after operation cleanup and owned-entry release. The Unity scene lifetime
    awaits this drain before its provider and targets are destroyed. The six
    scene-lifetime cases, including delayed acquisition/cancellation cleanup,
    passed in the 10/10 Gameplay and navigation run recorded below. This is a
    bounded lifecycle proof, not complete navigation API coverage.
  - Verified lifecycle slice: the navigation scope bridge applies the same
    failure-atomic boundary to legacy Core participants before entering its
    already failure-atomic `UnityUIScope`. The owning focused fixture is
    included in the 12/12 current-source activation suite dated 2026-08-23.
  - Verified authoring integration: MVP popup creation detects the optional
    Presentation MVP assembly, adds one adapter beside the generated
    `ViewRoot`, assigns that root, and leaves the legacy bridge participant list
    empty. Navigation Only retains only the generic UI scope and bridge. The
    focused current-source authoring and bridge fixtures are included in the
    16/16 result above.
  - Gap: navigation, popup ownership, history, cancellation, and handle release.

### Game Application Shell

- **Application shell — Evidence Mapping**
  - September 30 route-pair loading overrides: authored `ApplicationRouteTransition`
    configuration data with an optional GameScene override, directional resolution
    and validation, plus Inspector route pickers. Default navigation loading is
    preserved for unlisted pairs; assigned and null scenes reuse existing navigation
    and cleanup without a separate loading-mode API. Simplified-source Unity test
    request `476101e9818b4123b9ae5ab561e5c783` timed out before producing NUnit
    evidence; the earlier 42-case result does not verify this revision.
    Affected Game/Editor/test C# compilation passed with zero warnings/errors;
    authoring validation passed and the timed-out request left no active marker.
    Inspector interaction and phone presentation remain unverified.
  - Verified: composition, startup and shutdown, and Phase C0 order contracts.
  - Current source reaches the configured initial route after saved settings
    and quality are applied. Menu is the current configuration, not a hard-coded
    Bootstrap or GameFlow destination.
  - Verified (P1 optional-provider composition, 2026-09-23): the Game-owned
    optional-service coordinator is required, while Analytics, Advertising,
    and IAP registrations remain independently optional. The post-route
    GameFlow step resolves only that coordinator; absent providers are skipped,
    and present providers retain independent failure handling with pending IAP
    recovery ordered after initialization. Current-source Unity Test Runner
    request `5c1d9b8ef5d543b398cff4da6cda8ca2` passed the six coordinator/module
    cases plus the exact Bootstrap-to-Menu workflow, 7/7, with zero compiler
    diagnostics at source hash
    `8f29ed363a36e3d61ebeb0145cabd29e03e000b60542956feacf9b5812788363`.
    This does not verify external SDK success, store recovery, mobile behavior,
    or target-device performance.
  - Verified (P2 explicit startup scope, 2026-09-23): GameFlow startup consumers
    select application or shared scene services according to their registration
    owner. Persistent-owned capabilities use explicit shared resolution;
    application modules retain Splash/Loading flow objects, scene mechanics,
    transitions, routing, and the optional-provider coordinator. Request
    `4aff3f6f10234b5094a332be2e954f2e` passed the focused composition, startup
    step, and exact Bootstrap-to-Menu group, 17/17, with zero compiler
    diagnostics at source hash
    `c7c8fe86e1932da0056efe495f66fd6dff4efefeb5df480832217a4a068ab166`.
    The P2B follow-up makes the shared-provider dependency explicit at context
    construction and leaves the one-argument context application-only. The
    affected composition contracts passed 6/6, startup-step contracts passed
    10/10, and the exact Bootstrap-to-Menu workflow passed 1/1 in requests
    `96d3322cee4a4f5f9e405efcaeab0c6b`,
    `2d158a07aecc456a9a7c63df92c423e2`, and
    `de59597722364dc0bacf5d5dbaa7ab19`, respectively, with zero compiler
    diagnostics.
  - Verified (C1C authoring): Persistent composition registers the Game-owned
    presentation feedback adapter after Audio; Haptics remains optional. Base
    localized text and action-button prefabs provide reusable project-owned UI
    authoring assets without moving product policy into Foundation.
  - Verified (C2A): Bootstrap composes Application Routing before feature route
    contributors. GameFlow loads, prepares, and enters only the configured
    initial route. Menu requests its selected start route; Gameplay contributes
    level content and requests its configured return route without owning scene,
    transition, loading, or input-suspension orchestration. UI Navigation
    screen/popup flow remains nested within each route, while Persistent
    Application UI remains outside route lifetime.
  - Current Gameplay result-ownership slice: the public immutable
    `MissionResult` carries one completed mission snapshot and its persisted
    best remaining time. `GameplaySceneServiceInstaller` composes the internal
    repository in the Gameplay local scene scope, and
    `ResultPopupNavigationTarget` consumes the result through the existing
    typed UI Navigation payload contract. The popup no longer resolves a
    mutable repository or reads a cross-request `Latest` value. The
    current-source contract, scene-composition, and typed-target group passed
    8/8 with zero compiler diagnostics on 2026-08-26 at source hash
    `8a0a444dafb5096d4c4ab281f85c1b96e7337d102210a2c9e2bc92e1bc6431ce`
    (request `b4b51ed51a3040d290755bf801942567`). Generated Game runtime
    and test projects compile with zero warnings and errors. `MissionSession`
    now retains the rented `GameObject` handle independently from its optional
    live `EnergyOrbView`, so route cleanup can return pool ownership after
    Unity destroys scene views. The focused mission lifecycle fixture passed
    3/3 with zero compiler diagnostics at source hash
    `0538a6d0793fefd65275ed870abc239eb036e08cb75f8e1aed05939f2a87cfde`
    (request `8eabe9f5d8e34cee8183b7ee5e67a524`), including destroyed-view cleanup and
    repeated stop. The expanded Menu-to-Gameplay-to-Result-to-Menu Play Mode
    request `02b8d2f673904b09a3613577a4ad85a4` timed out after 180 seconds without
    writing NUnit XML. Its forced teardown no longer logged the former
    `MissingReferenceException`, but exposed a separate application-shutdown
    ordering gap: module services register their shutdown handlers during
    `ApplicationBuilder.Build`, after feature-owned handlers, so reverse-order
    shutdown can stop the global GameObject pool before Application Routing
    releases active route leases. Live Result popup preparation and visual
    handoff therefore remain explicitly pending, and shutdown ordering requires
    its own approved architecture slice rather than a Mission-level catch.
  - Implementation checkpoint (2026-09-06, shutdown and failure cleanup):
    the internal Game-owned `ApplicationRoutingModule` registers the route
    shutdown handler through the existing module dependency graph after Scene
    and the global GameObject pool. Core shutdown contracts and serialized Game
    configuration are unchanged. Gameplay preparation and lease release attempt
    every owned cleanup step and aggregate failures. Mission stop and route
    shutdown retain failed completion instead of reporting success on a later
    call or repeating an uncertain resource release. Route cleanup failures,
    including failed rollback, remain visible at application shutdown.
    Regression cases have been added to `GameApplicationCompositionRootTests`,
    `ApplicationRouteNavigatorTests`, `GameplayRouteContributorTests`, and
    `MissionRuntimeIntegrationTests`. `GameplayEntryPlayModeTests` adds shutdown
    from active Gameplay, paused Gameplay, and in-flight return navigation.
    Current-source Unity import and compilation passed on 2026-09-06 at source
    hash `cd2cb1ba38f097ed5ac101e76ad226fe6ceddd267f6b32f866f3e27a06e25c9e`
    (request `a7eb257fb6bf41be974eab943f86503b`): both required Game assemblies
    were present among 257 discovered assemblies with zero compiler errors or
    warnings. The final generated `UnityArchitect.Game` and
    `UnityArchitect.Game.Tests` projects also compiled sequentially with zero
    errors and warnings. Exact-path authoring and diff hygiene passed, and the
    new module has a paired unique meta GUID.

    A diagnostic direct-NUnit run at preceding source hash
    `117d81c3e2387bfb65a73c179936260ea50c6950f0953f60ad931f180a97aed2`
    (request `0a69511a317e469592c475b86f38a7a6`) discovered 29 tests, passing
    22 and failing seven. That backend detaches Unity's
    synchronization context; the failures include Unity object access after
    incomplete asynchronous awaits and an already-loaded Editor scene, so the
    result is not valid lifecycle evidence and does not establish product
    regressions or passes. The Unity Test Runner path required by these tests
    was historically observed to time out before `RunStarted`; the nearby
    Performance Testing log did not establish a prebuild root cause. The
    September 22 callback recovery and lifecycle evidence below supersede that
    execution blocker. A 2026-09-06 A/B removed the unused direct `3.2.1`
    declaration and resolved transitive `3.2.0`; compile request
    `fd4fef5ae5e2481cbacfb5f41c6a8557` passed with zero diagnostics, but exact
    fixture request `ccfd736ea74e472dbe334802c6a1a899` timed out after 300
    seconds with zero tests and no XML at the same source hash
    `01301788f3b2c94fb3131fc9ade604cc3213b035aaaafe8378ef8992c24977fb`.
    The Editor log again stopped in
    `Unity.PerformanceTesting.Editor.TestRunBuilder`, so the original `3.2.1`
    graph was restored. Final restored-graph compile request
    `220b4b99ff3c40149f042a47776989bc` passed both Game assemblies with zero
    diagnostics at source hash
    `2ae5f7e5f1d305293cec5721ad31d9f9b84eec6cdbf334d8ed7180f40dfbbde2`.
    The historical shutdown gap required those exact host workflows to pass;
    existing dated results above did not verify this change.
  - Verified Gameplay shutdown follow-up (2026-09-22): Unity Test Runner request
    `2a48a682946e42059c50821ec3dde4eb` passed 10/10 tests at source hash
    `7e7943f22c7d743ca7dcd610ff7fcf18da5dbced8f2d04219cb3ab8b2bf6b045`,
    with zero compiler errors/warnings, skipped, or inconclusive tests. Four
    real Play Mode workflows cover the pointer-driven Menu -> Gameplay ->
    Pause/Resume -> Result -> Menu round trip, shutdown during active Gameplay,
    shutdown during pause, and shutdown during return navigation. Six cases
    cover the navigation scene lifetime. Standby Addressable scenes are
    activated before their cancellation unload so they do not block Unity's
    scene queue. Assertions follow ownership: KeepAlive popups hide on dismiss;
    notification services resolve through shared scene services; cancellation
    is accepted only for the navigation intentionally interrupted by shutdown;
    returned orbs remain inactive in the application pool on Menu and all
    tracked assets, instances, and pooled objects reach zero at shutdown.
    These results do not establish target-device performance or the unresolved
    IAP/Localization production Editor input behavior.
  - Verified (application-routing public surface):
    `ApplicationRoute.Id`, `Scene`, `LoadingMessageKey`, `Retention`, and
    `Validate` expose validated immutable route authoring data. Route ids are
    stable lowercase slash paths while consumers continue selecting direct
    route assets; duplicate and malformed ids fail configuration validation.
    `ApplicationRouteRetention.ReleaseOnExit` and `RetainUntilShutdown` are the
    two explicit lifetime policies. `ApplicationRoutingConfig.StartupLoadingScene`,
    `NavigationLoadingScene`, `InitialRoute`, `GetRoutes`, `Contains`, and
    `Validate` expose validated direct references and a detached route-list
    snapshot. `IApplicationRouteNavigator.CurrentRoute`, `IsNavigating`, and
    `NavigateAsync` are the consumer navigation boundary.
    `IApplicationRouteContributor.Order`, `AppliesTo`, and `PrepareAsync`, plus
    `IApplicationRouteLease.ReleaseAsync`, are the ordered feature-content
    extension and ownership boundary. Focused tests exercise every one of these
    members through valid, rejected, rollback, release, retained, and shutdown
    paths. Navigation progress uses normalized project-configured weights for
    scene loading, route preparation, and final ownership commit instead of
    navigator-owned milestones. Navigation without a loading scene uses the
    shared transition as the visual owner before target preparation, preventing
    source and target UI from being exposed together. The public initial-route
    GameFlow steps are covered by the authored pipeline contract and the exact
    startup lifecycle.
    `GameplayConfig` route, return-route, level-address, input identifiers, and
    `Validate` are covered by config/composition, presenter, contributor, and
    real round-trip evidence.
  - Validation (C2A): Unity imported source hash
    `d124a36a3609ad2075ea37223bd26e84ebe1df06e7c7c4c0f1c5045b900aa836`
    with zero compiler errors and warnings. The route/config/contributor and
    affected consumer group passed 24/24 focused Edit Mode tests with no skip or
    inconclusive result (request `cfc37333b0fc4da5ae8ebe775e0d3d3e`).
    The exact startup lifecycle passed 1/1 from Bootstrap through the configured
    Menu route and clean shutdown, and the exact pointer-driven route round trip
    passed 1/1 with ownership checks. Both Play Mode fixtures produced fresh
    exact NUnit results after their filesystem bridge callbacks were lost to
    the documented domain-reload boundary (requests
    `6cb35c85b441428db20aeb89f01704a2` and
    `238cc657f5844a9484c717e781fd452a`). Generated Game runtime and test projects
    build with zero errors and warnings.
  - Validation (application-routing progress and identifiers, 2026-08-25):
    Unity imported source hash
    `473c7cc45cd89b14350caf86849a8725b88ef356a038c6fd30625349627a160b`
    with zero compiler errors and warnings. The 16/16 focused Edit Mode result
    verifies project config import, stable and rejected route identifiers,
    invalid progress weights, normalized custom weights, and monotonic immediate
    progress delivery through navigation (request
    `3a812944ea224d68858dde1fdb271f3f`). Generated Game runtime and test projects
    both build with zero errors and warnings. The refreshed architecture
    manifest passes Doctor 9/9 with no stale input.
  - Validation (optional-loading visual ownership, 2026-08-25): Unity imported
    source hash
    `3f19be564dd2309acce0d9f2df9dfa5ac33038ecec371b81127a2210b40984c0`
    with zero compiler errors and warnings, and the focused navigator lifecycle
    fixture passed 7/7 (request `7e0f23dabd504f9ea447405d084f7d6f`).
    The exact pointer-driven Menu -> Gameplay -> Menu proof passed 1/1 with
    Navigation Loading omitted and its uncovered-overlap guard active. Its
    current NUnit result ran from `2026-08-25T17:05:29Z` to
    `2026-08-25T17:05:48Z`; the outer bridge request
    `1cddcd575d0b44beb7f152f6758b04b4` separately timed out after Play Mode
    domain reload, matching the documented automation boundary. Generated Game
    runtime and test projects both build with zero errors and warnings.
  - Current inventory boundary: the drift tool sees 714 types and 3,757 APIs
    at API-surface fingerprint
    `1b8cdef251aed0544f9ce874fb6f41900cbfe15933584690d5ab612d205e94b2`.
    The current snapshot check and all six public-API tool tests pass. This row
    remains Evidence Mapping because candidate counts are navigation evidence,
    not semantic proof, and therefore do not promote module status.
  - Gap: physical touch/controller, visual quality, allocation, frame budget,
    target-device transition behavior, privacy, provider interactions, and
    remaining feature flows are pending.

## PlayerProgress local Load / application-route restart — Evidence Mapping (2026-09-30)

Scope: Game-owned local checkpoint reload and scene/session consumers, not Identity,
cloud or a new module-level restore protocol. Public shell capability
IApplicationRouteRestart exposes RestartAsync(prepare, replaceSession, token),
RetryRestartAsync(token) and IsRestartPending. The existing navigator owns it;
callbacks run inside its navigation gate and must not reenter route operations.
It uses existing InitialRoute/loading configuration, not a hard-coded scene or
separate post-load setting. Input and IGameClock pause ownership extend through
pending recovery and are released on success/shutdown without canceling other pauses.

GamePlayerProgressLoadFlow.LoadSavedAsync/RetryAsync and IsBusy/HasPendingReload
coordinate the Persistent progress owner, not cloud/account policy. Preparation
drains acquired operations, retains a profile-keyed backup and stops old Data
editors. Replacement commits then closes/reopens the session. Route rebuilding
releases retained scenes too. Data scalar edits keep their existing direct path.
Notifications are deferred during reload/shutdown to avoid old-view reentrancy.

Request `aff5b13ef74945a1a4f9c4841926d2b1` passed 48/48 current-source cases,
zero compiler errors/warnings, failed/skipped/inconclusive cases, at source hash
`80b42adf3a4bfe4fa7107c54fa9dd206b1a3b8afc2744ae394c514760afeeb98`.
Routing (28) includes same-route rebuild, custom initial-route selection, retained
route release, preparation failure, retry without a second replacement, cancellation
after teardown and preserving another pause owner. Load (7), Data (10) and real-file
consumer (2) cases cover stale owners, backup failure, active-operation drain,
pre-teardown cancellation, replacement failure/retry and shutdown during recovery.
One real Play Mode startup case exercises Load from both Menu and Gameplay, returns
to configured InitialRoute, verifies new session/scene identity with the same shared
services, then shuts down and exits Play Mode. Generated Game and Game.Tests build
with zero diagnostics. An earlier 45/47 run's redundant loading-scene activation and
incorrect synchronous-exception assertion are superseded by this exact passing run.

Reward regression request `e2c2a0129fb54c1f9bc45f166e1b953f` also passed
10/10 MissionRewardedAdClaimService cases at the same source hash with zero
compiler diagnostics, failed/skipped/inconclusive cases. Current evidence totals
58 passing cases across the two runs; automation markers cleared.

The local action selects the active owner's known durable checkpoint, not arbitrary
disk imports. Physical phone input, backup restore UI, OS termination, performance,
Identity transitions, autosync and UGS remain pending. No module-status promotion.

## PlayerProgress Diagnostics placement and manual Save — Evidence Mapping (2026-09-30)

GamePlayerProgressService.SaveAsync(CancellationToken) flushes the active session
under the existing operation lease. It rejects busy/reloading/stopping owners,
preserves dirty runtime on a cancelled/failed write, and releases the lease for
retry. It does not replace the profile/session, serialize a second copy, or apply
an unsubmitted Diagnostics draft. Internal PlayerProgressDebugPageProvider owns
the Modules page, action/result presentation and reentry guard; Data retains
per-key editing. Load/retry/import delegate to their unchanged existing owners.

Request `b2dd40a8a65648e5b1c2f6a43f687e47`, source hash
`b023784eb1994975d1e8f4e2fbc67e6949e734964d442caf0620063e4703c4d1`, passed
36/36 Unity Edit Mode cases: 5 PlayerProgressDebugPageProviderTests,
4 GamePlayerProgressIntegrationTests, 7 GamePlayerProgressLoadFlowTests,
10 PlayerProgressDebugDataEditorTests, 7 Diagnostics composition cases and
3 existing Data page action cases. Compiler errors/warnings, failed/skipped and
inconclusive counts are zero. Local Game/Game.Tests compilation also passed.
Page actions prove save/reopen, production rejection, storage failure/retry and
reload exclusion; owner tests cover cancellation, active-operation and stopped
rejection. Existing Load/retry regressions remain passing after relocation.

This is programmatic page-action/composition and real-file evidence, not touch,
phone layout, performance, cloud/account or new Play Mode evidence. Prior route
restart implementation is unchanged. P2 and module-level completion remain open.

## PlayerProgress existing-local-profile handoff — Evidence Mapping (2026-09-30)

Game-owned GamePlayerProgressLoadFlow.SwitchProfileAsync(routes, targetProfile,
token) coordinates the existing route restart and Persistent owner. It is not
authentication or cloud authorization. Targets must be existing local profiles
in the same environment and differ from the active profile. Preparation drains
operations, validates/stages the target without default creation, then flushes A.
Supported target schema migrations retain ordinary Open checkpoint semantics.
The target is not exposed to consumers until old scene teardown and owner close.
Retry retains the new owner; cancellation before teardown resumes A; shutdown
closes staged and active owners. Data is never copied into another profile's file.

Request `6286276872d146dea824200f824e7b91` passed 39/39, source hash
`4023da09f0b81761ce3e3dbe984845b0f8467147e0e56ddfe3077c69e4353bb9`, with zero
compiler errors/warnings, failed/skipped/inconclusive cases. The 12 new
GamePlayerProgressProfileSwitchTests use real isolated files and a recording route
boundary to cover A/B isolation, stale owners/drafts, invalid/missing targets,
same-profile/environment rejection, save failure, cancellation, operation drain,
retry and shutdown. Existing regressions: 7 Load, 4 file integration, 10 Data
adapter, 5 page-action and 1 actual startup/same-profile Load/shutdown case.
Local Game/Game.Tests compilation, authoring/meta/GUID/diff checks passed;
automation markers cleared. No reusable module status is promoted.

The real startup regression is not a production authenticated A/B interaction test.
Identity coordination, provider-session binding, external target authorization,
cloud import, phone interaction, OS-kill and performance remain open boundaries.

## Identity real UGS sandbox probe — Evidence Mapping (2026-09-30)

The explicitly selected UnityAuthenticationSandboxTests external integration probe
uses the authorized Game Architecture project and sandbox environment. It is not a
new production Identity API or evidence of player-facing login integration.
The test verifies environment existence, explicit UGS initialization, distinct
SDK credential profiles A/B, sign-in, authorization, logout retaining credentials,
and restoration with account creation disabled. It uses an empty Play Mode scene,
restores the play-start scene and returns to the Test Runner staging scene.

Request `e9c629b2094d4543b9dcf382de27b903`, source hash
`70e8bc1b53a6e729864cec75e424b7036eaf00c4d328564b3e33187fdc84c207`, passed
1/1 exact explicit test through Unity Test Runner; no failures/skips/inconclusive
cases or compiler errors/warnings. Local test-assembly compilation and source,
meta/GUID checks passed. Test SDK credentials and non-secret creation-intent
markers are retained deliberately; no credential reset, account deletion or
Cloud Save operation was performed. Tokens and account IDs are not captured here.

Missing proof: Cloud Save/environment isolation, first-write atomicity, concurrent
cloud operations during auth changes, expiry/timeout, native providers, mobile,
normal-game Identity coordination and end-to-end authenticated profile handoff.
No module is promoted complete and no fake-provider result substitutes for these gaps.

## PlayerProgress real Cloud Save sandbox probe — Evidence Mapping (2026-09-30)

Explicit UnityCloudSaveSandboxTests uses the authorized Game Architecture project,
sandbox environment and restored A/B test credentials. It writes only A's two
synthetic default-access keys `ua_p1_progress_cas` and
`ua_p1_progress_create_probe`; B reads only those names. Existing key detection
refuses a rerun before mutation. Artifacts remain; no deletion or account creation
is part of the test. This is provider feasibility evidence, not a production
PlayerProgress cloud adapter or complete module API reconciliation.

Request `64783eafd36a4f66a18075a8c23c31f4`, source hash
`1ee4ce3d0d7a03bea82fe85b92553da04f4b0bd9f2dd2edef68a83f6b3e0d3d6`, passed
1/1 exact explicit Unity Test Runner case with zero compiler errors/warnings and
zero failed/skipped/inconclusive cases. Local test-assembly compilation and
authoring/meta/GUID/diff checks passed; request and active markers cleared.

Verified in this run: SaveItem lock-based update, stale-lock conflict with unchanged
read-back, exactly one winner among two concurrent same-revision writes, B not
seeing A's keys, and A read-back after restored Authentication. Also verified:
a second null-lock write overwrites an existing key. The omitted-lock API is not
a create-if-absent primitive; reading absence first cannot close that race.

Remaining boundaries: verified safe initial creation, forced timeout/lost response,
in-flight cloud/auth switch binding, cross-environment isolation, two-device/mobile
behavior and actual game snapshot integration. No claim of a complete cloud
module or permission for production uploads follows from this probe.

## PlayerProgress candidate preservation probe — Evidence Mapping (2026-10-02)

Approved scope `0b96ec398e686e5ccfe07269f883b7c4c40bb19b8cc77568503397db8adb2eb7`
adds one separately selected explicit method to UnityCloudSaveSandboxTests.
It restores test A only, concurrently creates two new named synthetic candidate
keys, discovers both through metadata, and reads only their allowlisted payloads.
Locked left-candidate update and stale rejection must preserve the right value
and lock. The earlier probe keys are not read or written by this new test.

Discarded successful response values followed by exact identity/content read-back
exercise only reconciliation feasibility, not actual network loss or a production
retry journal. Fixture cleanup drains SDK work before auth cleanup and restores
the Editor runner state. Artifacts remain; an unchanged rerun refuses preexisting
keys. Initial Game.Tests compilation and bounded authoring checks passed.
After authorized Editor launch and declining scene backup recovery, request
`be8574781ca94494b9a43a75fd08ef1d` at hash
`57a4349a6a5c15826e447bffec2e7a7ae82d40c63f2f71c0f291ea7e0426f233` failed
0/1 in SetUp: environment enumeration received null after Editor RefreshAsync.
Compiler errors/warnings were zero; request/active markers cleared. No player
sign-in or candidate writes occurred. A subsequent source correction rejects
null explicitly and retains the environment safety gate; corrected Game.Tests
compilation passed with zero errors/warnings and authoring checks passed.
After the user reported sandbox visible, October 3 request
`a8d62b2fc8414e679e27f9758b0f1435`, hash
`940eabbc8058799f21c790bafbd8edebbd6c6e8289a4eb00852d6051035af0c6`, again
failed 0/1 in SetUp, now with the actionable null-list assertion. Compiler
errors/warnings were zero. No player sign-in or cloud candidate writes occurred.
Real-provider candidate evidence remains absent; do not retry unchanged or infer
working Editor Services credentials from the user's environment visibility.

No runtime module API changes or completion promotion. Candidate conflict UX,
lineage, concurrent discovery, bounded retention, cloned/reinstalled clients,
real two-device behavior and full cloud Save/Load remain unverified.

## Phase C0 Evidence Target

Phase C0 protects the application-shell ordering invariant:

    Persistent services
    -> Load saved settings
    -> Apply saved quality
    -> Refresh remote configuration and preload the configured initial route
    -> Prepare and enter the configured initial route
    -> Launch optional Analytics, Advertising, and IAP work after route commit

The focused contract test must load the authored pipeline asset, validate it,
and assert the phase execution modes and step types. The existing Play Mode
startup test remains the runtime proof that the reordered pipeline reaches the
configured initial route, preserves transition ownership, and shuts down
cleanly.

Do not promote the Application shell or any participating module to Runtime
Verified from this ordering test alone.

## Phase C0 Validation Evidence

Verified on 2026-08-22 against the current imported source:

- Unity compile discovered UnityArchitect.Game.Tests with zero errors and zero
  warnings.
- ApplicationStartupPipelineContractTests passed 1/1 and proved the authored
  phase names, execution modes, and concrete step ordering.
- The generated UnityArchitect.Game.Tests project compiled with zero errors and
  zero warnings.
- ApplicationStartupFlowTests passed 1/1 through Bootstrap, Splash, Loading,
  Persistent, and Menu, then shut the application down cleanly.
- The Play Mode run used the documented domain-reload boundary: its NUnit XML
  was fresh and exact while the outer filesystem callback timed out.
- Architecture Doctor passed 9/9 and architecture evaluation passed 6/6 on a
  fresh manifest.
- Firebase still reports the previously known missing Database URL warning.
  Provider configuration remains explicitly deferred to the provider phase.
- Reconciled on 2026-09-23: the current pipeline launches optional providers
  only after the initial route commits. Request
  `5c1d9b8ef5d543b398cff4da6cda8ca2` passed 7/7 coordinator and exact startup
  cases with zero compiler diagnostics at source hash
  `8f29ed363a36e3d61ebeb0145cabd29e03e000b60542956feacf9b5812788363`.


## PlayerProgress cloud read/session boundary - Evidence Mapping (2026-10-03)

Scope: additive public API in `UnityArchitect.Systems.PlayerProgress` and
`UnityArchitect.Platforms.Unity.PlayerProgress`. Current-source validation passed for this slice: six assemblies compiled, and
188/188 Unity Edit Mode tests passed (24 domain, 29 adapter, 135 regressions), with
zero compiler errors/warnings. Token `46feb60231494dc48c1b3433582d179f`, source hash
`f2b1c570aba12679dcf8eeebb0c340231b30f0e7c071858dc8f3025bcdc1488f`.
This record does not promote the overall module or production workflow.

| Public API | Evidence owner and boundary |
| --- | --- |
| IPlayerProgressCloudSession.TryCapture(out IPlayerProgressCloudReadOperation), StopAndDrainAsync(), Resume(), CloseAsync() | UnityCloudSaveProgressSessionTests: identity binding, unauthorized capture, drain, resume, permanent close, repeated cleanup and thread rejection; synthetic consumer in domain fixture establishes replacement seam. |
| IPlayerProgressCloudReadOperation.Profile, IsCurrent, ReadAsync(CancellationToken), CloseAsync() | Adapter fixture: one attempt, captured immutable profile, invalidation after read and during transport, cancellation/closure retain ownership, close before read. |
| PlayerProgressCloudCandidate constructor(reference, operationId, snapshot, parents, selections); Reference, OperationId, Snapshot, Parents, Selections | PlayerProgressCloudReadResultTests: snapshot/reference agreement, bounded unique same-profile history, immutable capture; adapter fixture verifies decoded snapshot and exact hash/version. Hash verification belongs to adapter, not this semantic constructor. |
| PlayerProgressCloudReadResult constructor(profile, status, candidates); Profile, Status, Candidates | Domain fixture: successful observation versus empty/failure, no partial/foreign/duplicate candidates, invalid profile/status/input, defensive collection capture. |
| PlayerProgressCloudReadStatus enum: ObservedEmpty, ObservedCandidates, Incomplete, InvalidData, UnsupportedVersion, IdentityMismatch, LimitExceeded, StaleSession, Canceled, Timeout | Owning result and adapter failure-mapping tests. |
| UnityCloudSaveProgressSession constructor(IAuthenticationService, IMainThreadDispatcher, string projectId, string environmentId, int maximumDecodedBytes); TryCapture, StopAndDrainAsync, Resume, CloseAsync | Public constructor setup/teardown and invalid configuration checks; SDK proxy and controlled transport exercise the same adapter implementation. No initialization, network login or cloud write is performed. |

Existing reader/codec/session-owner fixtures remain supporting regression evidence.
Remaining checkpoints: real UGS configuration binding, Editor login/logout, Game
composition/route loading, device account switching, custom-server implementation,
and provider-neutral authentication/write commands. Fake dispatcher/provider tests
are lifecycle simulation, not proof of Unity PlayerLoop or network behavior.


## Authentication - Evidence Mapping (2026-10-03)

New bounded module inventory. Three assemblies compiled sequentially and 49/49
Unity Edit Mode tests passed with zero compiler errors/warnings on 2026-10-03.
Token `f1a028ad44de45d48f2aa63eb67c760f`; source hash
`28feec2765b524c897bc31dd2d37078184e55b37d6d9c4cb65e3cc436f0d0608`.
Current source and marker cleanup were verified. Real Editor/Game integration
and provider/device checkpoints remain open; module status stays Evidence Mapping.

| Public API | Evidence mapping |
| --- | --- |
| IPlayerAuthenticationService.ProviderIds, CurrentSession, IsBusy, RequiresRecovery; SignInAsync(string, CancellationToken), SignOutAsync(CancellationToken), CloseAsync() | UnityPlayerAuthenticationServiceTests covers registry, confirmed identity, overlap/cancellation, explicit logout, invalidation, thread ownership and shutdown. UPA fixture covers the full composed SDK simulation. |
| PlayerAuthenticationSession constructor(authority, environmentId, subjectId, providerId); Authority, EnvironmentId, SubjectId, ProviderId | Domain input rejection, captured account/context and historical identity across account changes in the service fixture. No tokens or SDK objects are public. |
| PlayerAuthenticationResult constructor(outcome, session); Outcome, Session; PlayerAuthenticationOutcome enum SignedIn, SignedOut, Canceled, CleanupPending, Busy, Failed, RecoveryRequired, RequiresSignOut, Closed | Valid result/identity combinations and operational service/provider paths. CleanupPending is retained ownership, not completed cancellation. |
| IUnityAuthenticationSignInProvider.Id, HasPendingWork, RequiresRecovery; SignInAsync(IAuthenticationService, CancellationToken), SignOutAsync(), CloseAsync() | Unique provider addition and pending-work quarantine in service fixture; concrete UPA fixture covers callback/task ordering and teardown. Implementers must honor settlement and exclusive SDK ownership. |
| UnityPlayerAuthenticationService constructor(IAuthenticationService, IMainThreadDispatcher, projectId, environmentId, providers); all implemented service members | Constructor validation and SDK proxy contract/lifecycle tests. Context IDs must match initialization owned by future Game composition. |
| UnityPlayerAccountsSignInProvider constructor(IPlayerAccountService, IMainThreadDispatcher, clientId); all implemented provider members | Callback-before-task, task-before-callback, duplicate/late callback, canceled browser/exchange, failures, sign-out confirmation and pending/repeated close. Required Client ID is validated but not independently attested against SDK settings. |

Assembly boundary: engine-independent Systems.Authentication, Unity SDK adapters
in Platforms.Unity.Authentication, one Editor-only test assembly. No consumer
assembly dependency is changed. Device performance is not claimed.

Remaining checkpoints: real configured Editor login/logout, browser account picker,
SDK cancellation recovery without a callback, GameFlow registration and progress/
cloud draining, mobile SDK behavior, other providers and custom-server auth.
Synthetic SDK/dispatcher tests do not establish real Unity PlayerLoop or network
behavior. The installed UPA cancellation limitation is retained in module README
and PlayerProgressPlan; no timeout-based release or automatic retry is approved.


### Authentication / Game account UI extension (2026-10-03)

Status remains **Evidence Mapping**. The Game integration supersedes the earlier
statement that no Game entry point exists; real OAuth and cloud progress switching
remain open. Current-source test results are recorded below.

| Public API / owner | Proportionate evidence and remaining boundary |
| --- | --- |
| UnityPlayerAuthenticationConfig.EnvironmentName; GetUnavailableReason(); SetHostValidationError(string) | Configuration rejection and initialization suppression in runtime tests. Duplicate serialized IDs/getters removed in the approved configuration simplification. Game Editor validator checks linked project/name and SDK Client ID; serialized Inspector fixture proves only environment input remains. Host validation is diagnostic, never an authentication grant. Real dashboard configuration remains external. |
| UnityPlayerAuthenticationRuntime constructors(config, dispatcher, provider factory) and (config, dispatcher, IHost); InitializeAsync(), UnavailableReason, IsReady; inherited IPlayerAuthenticationService surface | Controlled initialization, foreign context, missing config, single pending start, close during start, context mismatch cleanup, sequential identities and pre-cancellation in UnityPlayerAuthenticationRuntimeTests. Production SDK factory still needs real OAuth acceptance. |
| UnityPlayerAuthenticationRuntime.IHost.IsInitializedOrInitializing, ProjectId, EnvironmentId, InitializeAsync(string), CreateService(string) | Explicit host/lifecycle seam exercised through controlled runtime tests; SDK component dependency remains installed-version-bound. |
| PlayerAccountInstaller.Dependencies, ConfigureServices(ServiceCollection); EditorConfigurationValidation (Editor only); InitializePlayerAccountGameFlowStep.ExecuteAsync | Persistent scene and pipeline composition plus the production Settings popup fixture; first startup proof does not exercise real OAuth with blank Client ID. Installer supplies replaceable domain authentication to internal Game coordination. |
| IAccountSettingsView events OpenRequested, BackRequested, SignOutRequested, SignInRequested; SetPanelOpen, SetStatus, SetSignOut, ClearProviders, SetProvider; AccountSettingsView implementations and ValidateConfiguration | AccountSettingsPresenterTests covers clicks, lifecycle, cancellation/disposal, reactivation and identity rendering; prefab validation and production popup interaction cover serialized controls. Dynamic rows reuse shared controls and release handlers on clear/destroy. |
| AccountSettingsPresenterBinder.CreatePresenter(IServiceProvider) | Settings prefab/MVP composition including the explicit ViewRoot binder list; optional absent account service yields unavailable UI. |
| PlayerAccountConfigurationValidator.Validate(config, sdkClientId, projectId), callbackOrder, OnPreprocessBuild(BuildReport) | Focused config comparison tests; actual build pipeline and provider dashboard validation remain separate. |

Internal Game owner evidence covers failed local checkpoint blocking account change,
no overlapping transition, cancellation during checkpoint, sign-out before identity
replacement, SDK cleanup still pending, and repeated shutdown. No progress profile
switch, provider network write, linking or arbitrary-player retrieval is claimed.

The Edit Mode prefab flow explicitly invokes activation callbacks before exercising
buttons, because ordinary MonoBehaviour callbacks are not delivered by that host.
It verifies serialized references, presenter registration, event-to-service wiring,
identity display and cleanup under simulated activation; it does not establish real
pointer input or Game-view rendering. The catalog-owner assertion first prepares
the documented popup snapshot because the owner lookup itself is cache-only.
The separate SettingsPopupPlayModeTests attempt timed out during the Play Mode
transition without a complete NUnit result; its pointer/production-host acceptance
remains open. There is no verified claim about the cause of that timeout.


Final focused evidence (2026-10-03): **100/100 Edit Mode tests passed**, zero failed,
skipped or inconclusive cases and zero compiler errors/warnings. Five affected
assemblies also compiled locally in dependency order before import. Token
`d7c01d0afc6240b688145af2a4134b92`; source hash
`5c07f4737bcc8e2c51e4f41832c89c671b77aa2c80140de9b71cb07e4215bdc8`.
The source hash was rechecked after completion; request/active markers are absent.
All 52 changed files (plus two created folders) stay within the approved list;
20 new metadata GUIDs are unique. Authoring and diff hygiene checks passed.
This includes explicit-activation prefab integration, not a passing real Play Mode
or OAuth run. The earlier Play Mode timeout remains a separate open checkpoint.


### Authentication configuration simplification (2026-10-03)

| API | Focused evidence and boundary |
| --- | --- |
| UnityPlayerAccountsSignInProvider.GetConfiguredClientId() | Reads the SDK-owned Resources object with Unity serialization; Editor fixture compares the result with the SDK asset's serialized field. Current asset is blank; real configured-provider login remains unverified. No SDK mutation or reflected SDK member access. |
| UnityPlayerAuthenticationService constructor with Func<string> environment resolver | Resolver is deferred until authorization. Tests cover missing/invalid environment, pinning between identities, final commit recheck and invalidation of an exposed session. The explicit string constructor and prior lifecycle tests remain regression coverage. |
| UnityPlayerAuthenticationRuntime linked project capture / IHost.CreateService(string) | Tests cover a newly linked project, change during initialization and environment availability only after login. Runtime compares authority/environment with actual host context before returning success. |
| PlayerAccountConfigurationValidator.Validate(config, sdkClientId, projectId), build validation | Editor tests exercise actionable missing project/provider/environment reasons and a single-input config. Dashboard environment existence is not established by local format checks. |

These checks cover local configuration and controlled SDK lifecycles. They do not
close the prior Play Mode timeout, real OAuth or cloud save/load acceptance gates.


Configuration simplification validation (2026-10-03): **114/114 Unity Edit Mode
tests passed**, zero failures, skipped/inconclusive cases, compiler errors or
warnings. Five affected assemblies compiled sequentially before the single import/test
batch. Token `be89ad40eb5c4a2f9c2673ba3e6437c8`; source hash
`b424b043ccba3b325322f8fc48f433b2ae7e93fcfdeea9e7e0e2a375a057b18c`.
Source identity was rechecked and request/active markers are absent. All 13 modified
files remain within this slice; metadata is preserved and unrelated work is unchanged.
Authoring and diff checks passed. This is local configuration and simulated lifecycle
evidence, not a real Dashboard refresh, nonempty provider login or Play Mode proof.


### Persistent account registration repair (2026-10-03)

The user's Play Mode failure reopened the application-startup conclusion. The
Editor log showed GameFlow failing because GamePlayerAccountService was absent.
Persistent.unity referenced component file ID 2045631232, but its MonoBehaviour
document was missing; the provider/config references were incorrectly attached to
the preceding Transform document. Restore the PlayerAccountInstaller document with
its existing script GUID and move those fields under their actual owner.

The earlier 100/114 passing Edit Mode cases did not prove Persistent scene
registration. A new preview-scene regression checks all component references, the
single enabled account installer, shared-scope placement, dependency and asset
references. A separate Play Mode startup case checks Bootstrap completion, shared
account resolution and the active Menu. Compiler and YAML-reference checks pass;
the automated Unity run is pending while the Editor is busy. Fresh runtime logs
show Persistent and Menu activation after the repair, which is narrower than a
completed automated startup test. The SDK settings changed by the user are retained.

The previous full Settings pointer-flow timeout remains open; startup verification
does not establish that separate UI flow, real OAuth or cloud save/load.


### Cloud-owned login assets and neutral credentials (2026-10-04)

| API surface | Acceptance and evidence boundary |
| --- | --- |
| IPlayerLoginProvider; PlayerLoginCredential constructor/ProviderId/Kind/Secret/Dispose/ToString | Neutral provider contract, scoped transient credential, redacted display and disposal after exchange; synthetic credential tests. No persistence or SDK token erasure claim. |
| UnityPlayerAccountsLoginProvider; UnityAuthenticationLoginAdapter | UPA acquisition separated from authority exchange. Existing UPA lifecycle fixtures exercise the compatibility wrapper; adapter fixtures cover exchange failure, wrong-provider admission, retained close and credential disposal. Real OAuth remains external. |
| PlayerLoginProviderConfig; UnityPlayerAccountsLoginConfig | Reusable asset, host validation and isolated runtime provider creation. The installed UPA remains the only shipped login implementation. |
| PlayerProgressCloudConfig; UnityPlayerProgressCloudConfig; PlayerProgressCloudSelectionConfig | Selected cloud owns login references, supported credential exchanges, auth/environment and backend factory. Synthetic two-cloud test reuses one login asset and verifies authority/backend isolation; authoring tests reject invalid pairs/references/hosts. |
| PlayerCloudRuntime authentication/session lifecycle | No reader creation on sign-in; lazy selected backend; cloud drain before logout/switch/close; failed drain blocks mutation. No actual network write or progress application is established. |
| PlayerProgressCloudConfigEditor; PlayerAccountConfigurationValidator | Serialized default Inspector plus read-only compatibility errors; build validates selected configuration. No editor asset auto-mutation, dashboard writes or live backend migration. |

The former global login asset is removed. GameLoginProviderConfig's legacy public
API stays for existing callers/tests until migration; it is absent from the authoring
menu and new production composition. The old installer EditorConfigurationValidation
callback is removed with the independent auth field. No new runtime code depends on
that callback. Account GameFlow/scene ownership and local progress checkpoints remain.


Cloud configuration migration validation (2026-10-04): **181/181 Unity Edit Mode
tests passed**, zero compiler errors/warnings and zero failed/skipped/inconclusive
cases. Six affected assemblies compiled in dependency order. Token
`6984d78d398440fba44bb3eaebf1f3b1`; source hash
`24ad30b46c6df9f78bd457bc1ed83540e34e2475dac4411264c24dfc7ddad18f`.
The source identity was rechecked. This includes the actual imported Persistent
scene, two synthetic cloud consumers sharing a login asset, rejected unsupported
configuration, account/drain ordering, canceled and reentrant close, and existing
authentication/UI regressions. All 46 changed paths stay within scope; all 16 new
metadata identities are unique, and user SDK settings are preserved. Authoring
and diff hygiene checks pass without warnings. Actual browser login and cloud
save/load remain outside this proof.


Production startup verification (2026-10-04): the focused UnityTest
`Startup_WhenAccountInstallerComposed_ReachesMenuWithSharedAccountService` passed
**1/1**. It entered Play Mode, awaited actual Bootstrap startup, resolved the shared
GamePlayerAccountService, found the active Menu and completed teardown/ExitPlayMode.
Token `5a87dffaf688452790a0822c1a258efc`; current source hash
`0dbedad3062f006297d5ae66937031ae21ed30058a9a20fa170d549fb8bc21f5`.
Compiler diagnostics are zero; fresh exact NUnit XML and cleared automation markers
were verified. This closes the account-registration/startup host checkpoint for the
new cloud composition. Full Settings pointer interaction, real OAuth and cloud
save/load remain separate unverified workflows.

### Player cloud workflow update — 2026-10-04, automated checks verified

Approved scope: `6f64a13c6f3fcaee9685a966e7bf45922ffb714c5b3815a4f5bb4aabcb7f83ca`.
New domain public surfaces: IPlayerProgressCloudWriter, IPlayerProgressCloudWriteOperation,
PlayerProgressCloudWriteResult/Status, PlayerProgressSession.PrepareImport/ImportAsync
and PlayerProgressLocalSession.ImportAsync. UnityCloudSaveProgressSession and the
Game PlayerCloudRuntime expose captured write ownership alongside existing reads.
Game public configuration adds PlayerCloudLoginConfig/PlayerCloudAutoSaveConfig and
renames the root to PlayerCloudConfig, preserving original Unity GUIDs.

The Game consumer now coordinates confirmation, persistent deferral, exact-base
manual/automatic writes, unique local backup, account separation and restart via
the configured InitialRoute. IAccountSettingsView adds cloud action rendering and
provider visibility. New regression fixtures cover real isolated local files with
controlled cloud observations/writes, UI decisions, Editor config and writer results.

Nine affected assemblies compiled with no compiler diagnostics. The first Unity
run (`ebb4f240283e4a71ae77988fd2460457`) timed out after individual progress logs
reported 102 passing cases, before producing a complete NUnit result. This is NOT
a passing group gate. Subsequent source fixes additionally block account changes
during accepted reload/local-ack recovery and add coverage for that boundary.
The resumed Unity regression group passed 426/426 cases with zero compiler
errors/warnings, failures, skipped or inconclusive cases. Token
`70ce80cdd0b64d5fb1b679478551c2d2`; source hash
`906132bc8d560756bb01752ae8a2fa0b8627cb1d7e126b496be6223f6bcaade4`.
This includes 26 cloud-coordinator cases, 4 auto-save cases, 10 writer cases and
existing authentication, journal, transport, session, configuration and presenter
regressions. Fresh NUnit XML confirms the result. The first resumed Play Mode
run passed startup but failed its pointer test on a stale Menu button lookup;
that test now follows MenuView's serialized button reference. Subsequent pointer
failures showed Canvas pixelRect 2560x1440 while the Edit Mode test continuation
observed Screen 914x910. Opening Game View and waiting a frame did not fix that
boundary. Dispatching the synthetic pointer through the actual player Update loop
passed the complete Settings flow, retaining EventSystem raycast assertions.
This is a source/version-bound test-host observation, not a general Canvas defect
or a device guarantee. Recheck after Unity/Test Framework/UGUI or test-host changes.

Final focused Play Mode verification passed **2/2**, no compiler diagnostics,
failures, skipped or inconclusive cases. Token
`658b8ccc84dd47608ba67928c8a163fc`; source hash
`794f14b0553694f38d8e638b3d1c243969b6cbb3ac1ccefda34839278e1d7e48`.
Fresh exact NUnit XML verifies startup and the Settings/account-panel pointer flow,
localization change, popup reuse and shutdown cleanup. Current source identity and
cleared automation markers were verified. Only the Play Mode fixture changed
since the 426-case regression run; the 19 passing fixtures and runtime sources are
unchanged. Direct desktop UI inspection remains unavailable because Computer Use
permissions are not granted. This is automated EventSystem interaction, not manual
OS input or real authenticated cloud round-trip evidence.

Real UPA browser cancellation, cross-device cloud writes, process termination,
backup retention and explicit conflict/uncertain-operation recovery remain
unverified release boundaries. Do not infer complete player-data safety from
compilation or helper tests.


### Remembered sign-in correction — 2026-10-04

The user reported that signing in, stopping the game and opening it again showed
login buttons. Source confirmed that shutdown used SignOut(true), erasing the SDK
session token, and startup had no restore command. Earlier passing startup/UI
tests did not verify this restart workflow; their narrower results remain valid.

Approved scope: `1af1d9fe811566d86ea4ff083be3b156ca4187ceefc54a9ad7ad53360e142918`.
Game's Unity runtime now supplies a non-secret session context store and implements
the optional IPlayerAuthenticationSessionRestorer capability. A settled shutdown
preserves resumable SDK credentials; explicit logout clears credentials and context.
Cached-token restoration forbids account creation and validates account, authority,
environment and provider before publishing a session. Network failure retains local
play and offers restore retry/logout while cloud operations remain unavailable.
After restore, cloud is checked but applying/uploading progress still requires the
existing decisions; persistent deferral is honored. Existing constructor signatures
remain available. Direct non-resumable consumers without a store retain their
previous close semantics. Tokens already erased by the old code require one fresh
interactive sign-in; this update cannot recover them.

Automated verification: **480/480** regression cases passed, token `ce94b6db5a7e464eb0a43d3c8b4781c4`;
**2/2** Play Mode startup and Settings pointer-flow cases passed, token
`8dc298147fa4496189d0cd6cc01fecb1`. Both bind final source hash
`928ca35aa4a9698693f24e60542068c0fa6859c65722e5c963f58f8ddf8b6b10`. Nine affected/dependent assemblies compile with zero
diagnostics. Exact NUnit XML, source identity and marker cleanup were verified.
Regression coverage includes recreated SDK/owner state, persisted context across
store instances, explicit logout, A-to-B account switch, no-token/no-receipt paths,
rejected/expired credentials, network retry, cancellation/late completion, context
mismatch before publication, and restored authentication preserving cloud consent.

This verifies implementation and controlled automated workflows. The Play Mode
checks verify real startup/Settings composition, not a real authenticated process
restart. Live UPA/provider token renewal across a full process restart, OS termination,
browser cancellation and physical-device behavior remain unverified. No external
provider configuration or real player cloud writes were performed. Recheck this
evidence when the owning source, SDK/package version, runtime host or stored-session
policy changes.


### Cloud progress selection and Settings refinement — 2026-10-04

Approved scope: `b77aad61e758530ed4b170c116838b12fc10ac39dfea0969ee7f673dd813481f`.
The user reported repeated load choices after an accepted cloud download and an
Environment-unavailable warning despite existing project configuration. The startup
step always opened the installation guest, while the imported account journal was
already durable. The Inspector enumerated a nullable SDK list and retained stale
errors. These source defects reopen the corresponding workflow conclusions.

GamePlayerProgressSelectionStore now remembers the exact local profile selected by
a durable import/switch, scoped by installation guest and runtime mode. Startup opens
that local journal, including offline; this receipt does not authenticate any cloud
account. Missing/corrupt selections or selected account journals fail visibly rather
than creating account defaults. Selection is committed after the imported checkpoint
and before publishing the new owner; failed selection writes retain reload recovery.
An installation upgraded without a receipt must accept its cloud load once before
subsequent startup can remember it. Existing journals and guest IDs are preserved.

The accepted cloud reference is compared within the exact profile. An unchanged
reference permits continued local play and cloud saving without another prompt;
a differing remote reference still requires consent. Manual Load from cloud always
opens confirmation, even when reloading the previously accepted version. Later keeps
local data and blocks unsafe uploads. Recovery rechecks normally after completing an
accepted reload, avoiding a second prompt for that same successful operation.

Settings now separates account/provider status, device saving, cloud saving and a
contextual load/first-save confirmation. IAccountSettingsView.SetProgress and the
serialized AccountSettingsView references own those sections. Provider rows and
local/cloud/confirmation actions use distinct roots; shared button and localized
text prefabs remain the authored controls. Only real current/durable status is shown;
no unavailable save timestamps are invented. Local saves no longer replace the cloud
status message. A confirmed load still backs up local data and uses InitialRoute.

Environment discovery now distinguishes an unloaded/loading list, discovery failure
and a configured name absent from a successfully loaded list. Cached choices refresh
on SDK events or explicit Refresh; successful reads clear stale warnings. The selected
serialized value is preserved and Editor callbacks are unsubscribed on disable.

Final automated verification: **492/492** regression cases passed,
token `8cda3ebdfa99440180efbc7d434951de`; **2/2** production startup/Settings
Play Mode cases passed, token `d4ebbc6784e94b048390c756d5a312ed`. Both bind source hash
`e0603567fe40bdb057edd236271c6cfc8ba50c70f4337e6ef280bbf1fdae4c3d`. Exact NUnit counts, fresh source identity and bridge
marker cleanup were verified. Affected Game, Game.Editor and Game.Tests compile
without diagnostics; unchanged Authentication/PlayerProgress dependencies also
compiled during this slice. Meta/GUID, exact-path authoring and diff checks pass.

Tests cover local selection across recreated owners, unchanged cloud after restart,
new local progress retained offline, differing remote references requiring consent,
manual re-download confirmation, selection-write failure and recovery, missing or
corrupt selection/account data, cancellation and runtime-context separation. Existing
account-switch, upload, auto-save, deferral, authentication and local journal cases
remain passing. IAccountSettingsView.SetProgress is covered by presenter state tests,
serialized prefab composition and production Settings Play Mode rendering/navigation.
EnvironmentChoices tests distinguish unloaded/loading/error/missing-name/success and
successful warning recovery without modifying the serialized selection.

Rendered landscape inspection caught collapsed action-button rectangles despite
passing callback tests. Action layout groups now preserve the template height; the
Play Mode fixture checks a minimum usable local-save target and an assigned vertical
scrollbar. The account panel has its own opaque background and grouped footer. The
render was inspected after the fix. This verifies the observed landscape host, not
portrait or physical-device acceptance. The first screenshot had captured a later
screen; capture now awaits the render boundary before reading the frame.

The first regression exposed an invalid save-key separator, corrected to match
SaveKeyValidator. A synchronous async-exception assertion then blocked Unity's
synchronization context. The corrected test directly awaits the operation and catches
its expected failure, including cancellation subclasses. Do not use synchronous async
exception assertions around this Unity-context file-I/O workflow. The user authorized
restarting the stalled Editor after confirming no unsaved scene/prefab changes.

Complete real provider/account process-restart and cross-device save/load flows,
physical-device layout/performance, portrait layout, and native Inspector interaction
remain separate acceptance boundaries. Computer Use permission was unavailable;
Inspector warning-state tests do not establish a direct mouse interaction pass.
No real player cloud writes were performed. These results are source/host-bound and
do not promote the complete Authentication or PlayerProgress module to device-verified.

## Whole-game checkpoint and Settings integration — 2026-10-04

Evidence classification: project fact, source-bound; topics: player data, whole-game
snapshot, Settings, cloud restore, profile isolation. Confidence is limited to the
checks recorded below. Invalidate on changes to the snapshot registry, Settings
adapter, save/restore lifecycle, serializer, composition or provider envelope.

The user's local-clear/cloud-restore report reopened the earlier completeness claim.
Mission results/rewards already belonged to the profile snapshot, but all six
GameSettingsData fields still used an independent local file. A successful cloud
write therefore did not establish that the user's complete configured game state
had been captured. The unit of local/cloud persistence remains a whole profile
checkpoint, not an allowlist of storage keys maintained by the cloud implementation.

Game-owned typed sections define schema, validation and defaults. New ordinary data
joins GamePlayerProgressCatalog and is edited through the existing transaction owner;
it does not require edits to cloud encoding, upload, download or Diagnostics plumbing.
The existing provider envelope carries the complete section set, including opaque
sections, with its snapshot identity and content integrity metadata.

GameSettingsProgressDefinition adds all six settings fields to that checkpoint.
GameSettingsProgressSynchronizer adapts existing applied audio/localization/quality
state, capturing it before common saves and durable game transactions. Settings save
and debounce now persist the same game checkpoint. Its prior standalone file is
import-only for the initially opened local profile without settings (guest or an
existing selected player profile). Subsequent cloud imports/profile switches never
consult that legacy file. It is not rewritten or borrowed during account switching. A newer/incompatible legacy schema blocks capture instead
of silently uploading a partial game save.

Restore applies Settings before the replacement route starts, clears stale pending
settings saves, and invalidates previous Debug drafts even if values are equal.
No consent, deferral or authentication policy changed. A complete old cloud snapshot
without the new Settings section uses configured defaults; it cannot reconstruct
preferences never uploaded. Device-supported quality resolution remains with the
existing Quality synchronizer. SDK credentials, consent, notification ownership,
remote caches and verified purchase entitlements remain under their original owners.
This is player data restoration, not a filesystem backup or entitlement proof.

All changes remain inside the approved Game/runtime/tests/documentation slice;
no reusable provider code, scene, prefab or assembly graph was rewritten. Settings
explicitly depends on PlayerProgress in Game composition. New GameSettings mutation
validation and capture/restore hooks are internal; external public signatures remain
compatible. Existing standalone Settings construction remains available for isolated
consumers/tests, while production composition always selects the profile adapter.

The combined regression uses the real cloud service and envelope codec with a fake
remote endpoint and isolated real local files: change preferences, results, rewards,
and two new independent data types; upload; delete the isolated local directory;
create a fresh owner; confirm download through the route boundary; compare all data.
Additional cases cover immediate save before debounce, deferral, local-write failure,
legacy settings migration, old snapshots, retry after route failure and stale drafts
across profile replacement. No synchronous async-exception assertion is used.
Production Play Mode exposed legacy journals missing the new section entirely;
Settings is explicitly optional for old snapshots, and migration tests reopen both
guest and selected-player journals with that section absent. No real local save
was deleted to bypass the startup failure.
Unity JsonUtility materializes null nested serializable objects; the explicit
HasValue marker is authoritative for uninitialized/old Settings sections.

The production pointer fixture verifies UI edits enter the common checkpoint and
that the real Init route reopens it. It keeps the local source stable: changing a
preference immediately before a local reload can legitimately auto-save that new
value before route preparation. Different-value replacement is established by the
isolated cloud-envelope fixtures, not claimed from this local pointer case.

Final source verification: **514/514 passed**, including
512 regression cases and 2 production startup/Settings Play Mode cases in one
Unity Test Runner group. Token `b8a716fb062245e285de5463f70f8c74`; source SHA-256
`851b75b9f2afd27b7bcb068a31ee05048d91b4f2ac68b245c147dcb65b459e06`. The fresh NUnit result and cleanup markers were checked.
Game, Game.Editor and Game.Tests compile with zero diagnostics. Bounded authoring,
meta/GUID and diff checks pass. This is Game integration evidence, not a promotion
of the complete PlayerProgress/Authentication modules to device-verified status.

Real OAuth plus production cloud round trips and physical cross-device operation
remain external acceptance boundaries. No real player cloud writes were made.

## Player Progress Manager — 2026-10-04

Game-owned Editor authoring is available at
`Tools > Unity Architect > Player Progress > Player Progress Manager`.
`PlayerProgressManagerWindow.Open()` is the new public menu entry point;
the window, internal cache/creation utility and cloud Inspector remain in
`UnityArchitect.Game.Editor`. No runtime contract or assembly dependency changed.

Shortest setup:

1. Explicitly choose an existing `PlayerCloudConfig`, or create a new one.
   Multiple configs are never silently resolved. Selecting a config does not
   assign it to a scene or installer.
2. Choose/create its concrete cloud backend. Available concrete public backend
   types are discovered from the project; future adapters need no Unity-only
   switch in the Manager. A cloud opened directly from its Inspector can also
   be edited without an application config; that does not assign it to the game.
3. In the cloud Inspector, select one login row, assign the provider asset,
   choose enabled platforms, and open the provider Inspector for its own setup.
   Unsupported platforms are disabled for adding; existing invalid IDs remain
   visible and removable. Advanced IDs preserve custom/future platform values.
4. Set cloud auto-save and its interval. Review inline validation, save edited
   assets with Unity's Save Project action, and assign the application config to
   `PlayerAccountInstaller` in the owning composition when setting up a new app.
5. Open the existing Save Manager for local-file inspection. Login, player save,
   download confirmation and Init reload continue to belong to the game UI.

Authoring uses serialized changes and Undo, refuses overwriting existing assets,
and is disabled during Play Mode, compilation and import. The cloud Inspector
no longer rewrites its platform array during passive drawing. Discovery and
cross-asset validation use event-invalidated snapshots with delayed callback
cleanup. Provider console configuration and real login still require their
existing external setup; this tool does not imply that those steps are complete.

Verification: Game.Editor and Game.Tests compile with zero diagnostics.
The focused Unity group passed **43/43**, with no skipped/inconclusive cases or
compiler warnings/errors. It covers isolated asset creation and overwrite
protection, invalid paths/types, explicit selection, serialized reference Undo,
null/invalid cloud validation, cache invalidation/disposal, validation updates
following serialized edits, and existing cloud/provider/platform/auto-save cases.
Play Mode/import lockout is covered at the shared authorization predicate; this
is not a live play-transition UI interaction test. New public `Open()` has source
and compilation evidence; window initialization/selection/disposal have fixture
evidence, while native menu/caret/scroll interaction remains manual.

Token `af9af55dd6e9494f86424cabf09936eb`; source SHA-256
`ad7109f265c8d409b4c08fdbe53f7e7a082a950bcebe6f7eb9590dcf2afa859f`. Exact source identity, fresh NUnit result, marker cleanup, authoring,
metadata/GUID and diff hygiene were checked. Temporary fixture assets were removed.
Native visual/interaction checks at 240/280/320/480/680/780 pixels and an Editor
Profiler pass remain unverified; do not infer visual quality or responsiveness
from these fixtures. No runtime algorithm, real player save, production config,
scene, prefab or real cloud data was changed in this Editor slice.


### PlayerProgress R7 capacity contracts — Evidence Mapping (2026-10-05)

Project fact; source-bound, high confidence. Scope: the new/changed capacity members
and their Game/Unity consumers only. Exact approval:
`4fed58abafe219fe45b8ddf2694f057a5de0a2de26ab9f4187d51d75893df74b`.

Public API delta and observed evidence:

- `PlayerProgressCloudCapacity(int,int)`, MaximumPayloadBytes/MaximumEnvelopeBytes,
  ValidateSnapshot and ValidateEnvelope: immutable explicit budgets, whole payload
  checks, exact/over-limit behavior and the larger custom-capacity journal history in
  GamePlayerProgressCapacityTests plus the Unity session/codec tests. These properties
  express application limits, not free server quota.
- `IPlayerProgressCloudCapacitySource.Capacity`: optional captured-operation capability;
  UnityCloudSaveProgressSessionTests observes the exact options instance, while existing
  Game cloud flows still work with writers that do not implement the optional interface.
- `PlayerProgressCapacityKind` (LocalPayload, PendingEnvelope, CloudPayload, CloudEnvelope,
  CloudRequest) and `PlayerProgressCapacityExceededException(kind,maximumBytes)` with
  Kind/MaximumBytes: typed rejection before mutation. Journal reduced-budget, oversized
  pending, actual request preflight and transport tests exercise the relevant owning
  failures. ArgumentException inheritance retains older upload-error catch compatibility.
- New `PlayerProgressLocalSession(...,maximumEnvelopeBytes)` and
  `PlayerProgressSession(...,maximumEnvelopeBytes)` overloads: large frozen bytes and
  hashes survive prepared/submitted state, owner close/reopen and Unity physical-file
  serialization. Lowered local budget leaves stored bytes intact and the owner unopened.
  Legacy overloads and MaximumEnvelopeBytes retain their 128 KiB default; explicit budgets
  remove that value as a universal backend constraint. Existing schema and ownership
  regression cases were rerun.
- `UnityCloudSaveCapacityOptions` constructor, five DefaultMaximum* constants, Capacity,
  MaximumRequestBytes/MaximumResponseBytes/MaximumReadBytes and the new
  `UnityCloudSaveProgressSession(...,options)` overload: one immutable instance supplies
  all wire stages. Tests cover 129 KiB/1 MiB, maximal supported metadata, escaped/UTF-8
  sizes, actual request boundary, bounded actual UnityWebRequest loopback responses and
  aggregate reads. Invalid relationships fail before acquisition.
- `PlayerProgressStorageConfig` defaults, getters and Validate;
  `UnityPlayerProgressCapacityConfig.Capture`; `UnityPlayerProgressCloudConfig.CaptureCapacity`:
  serialized configuration validates positive local budgets/related provider limits,
  captures immutable values, and works with existing assets' absent fields. Tests cover
  changed Inspector values, invalid capacities and unchanged captured options. Every
  Game profile creation/reload passes the catalog's local pending budget.

Private consumer evidence: capacity-specific save/read states, manual recheck controls,
unchanged-revision auto-save suppression, newer revisions arriving during cloud reads,
unknown-send recovery and full large game/settings restore through simulated Init route
callbacks. Existing settings application, physical-save serialization, account-switch
and load-flow fixtures remain in the focused group. Full details and failure history:
`Documentation/History/ProjectReview.md`, R7 repair section.

All six affected runtime/Editor/test assemblies compiled. Final Unity request `c3b0b7fa9df34aaf928531410ee5ee93`
passed 369/369, no skipped/inconclusive cases and zero compiler diagnostics. Source hash:
`49f073a7d0ae85d4378cc2f5f030d30d4537cdaf9d76ed94a19c841f3b07e511`. NUnit:
`Library/UnityArchitect/Automation/TestResults/c3b0b7fa9df34aaf928531410ee5ee93.xml`.
The owning architecture manifest is fresh; authoring, GUID/meta and unchanged-source
boundaries were checked. This supersedes older fixed-capacity assumptions for explicitly
configured sessions only; unrelated API ledger states and earlier evidence remain intact.

Invalidation: changed capacity, journal, codec, writer/reader/transport or Game coordinator
source; serializer/package/Unity version changes; new contradictory user workflow evidence.
Boundary: no real UGS request, free-quota proof, native authentication, production scene
interaction, device performance or OS-kill proof. PlayerProgress remains Evidence Mapping;
this is not a claim of complete member-level verification for the entire module.


## PlayerProgress — Game cloud diagnostics evidence (2026-10-05)

Project fact; source-bound, high confidence. Scope: Game-owned cloud coordinator and
its Logging composition only. Exact approval:
`8e8efb32a45148246dd50289316fa28527836c3b3fa4638b6f1c770459efe8e4`.

Public API reconciliation: no new/changed public reusable runtime member, provider
interface, serialized contract or assembly edge. GamePlayerCloudDiagnostic,
GamePlayerCloudOperation, GamePlayerCloudStage and GamePlayerCloudFailureKind are
internal Game.Persistent types; LastDiagnostic and the optional injected logging sink
belong to the existing internal coordinator. PlayerAccountInstaller retains its public
API and resolves the already registered ILogService. No speculative provider diagnostics
interface or new logging framework was introduced.

The coordinator retains one immutable primary record per accepted attempt. Its fixed
fields identify operation, stage, category and available existing result codes. Exception
classification is allowlisted; no exception object/message/stack/inner exception, player
identity, secret or payload is retained/logged. Cleanup can report a secondary failure
without replacing the primary. Disabled/throwing logging does not affect busy release,
Unknown upload ownership, route Recovery, retry or reset. Cancellation remains distinct;
shutdown is not mislabeled as authentication failure. Opaque provider statuses remain
opaque instead of being promoted into an unsupported network/authentication diagnosis.

Evidence: 42 new GamePlayerCloudDiagnosticsTests cases cover injected failures and
cancellation at local/cloud/identity/reload boundaries, safe logging, diagnostic lifetime,
physical-save preservation and installer resolution with a replacement ILogService.
Existing progress/autosave/account/presenter/restore/profile/reload/capacity fixtures ran
in the same final Unity group: **150/150**, no skipped/inconclusive tests and zero
compiler diagnostics. Game, Game.Editor and Game.Tests compiled before import.
Request `336277fec153487d86c8260c4213dd49`; source hash
`d2d761364857a26f1f932f388b1e93921ee97f8a9d723e3480c90fb8b1546140`.
NUnit: `Library/UnityArchitect/Automation/TestResults/336277fec153487d86c8260c4213dd49.xml`.
Authoring, GUID/meta, diff, preservation and fresh Architecture Doctor checks passed.
The superseded first attempt timed out and had a corrected test-input error; it is not
used as passing evidence. Full history and repair boundaries: Documentation/History/ProjectReview.md.

Invalidation: changed coordinator/diagnostic/installer, Logging contract, provider result
semantics, save/reload ownership, Unity/package version or contrary user workflow evidence.
Boundary: controlled provider/route faults and isolated test files, no real UGS, native
login, production screen/scene, device or performance proof. PlayerProgress remains
Evidence Mapping; earlier unrelated module statuses and evidence are unchanged.


## PlayerProgress — Game login platform catalog evidence (2026-10-05)

Project fact; source-bound, high confidence. Scope: Game.Persistent platform metadata,
cloud selection/composition and its existing Inspector/Manager. Exact approval:
`614146fcdf45bb2c406a55aef07b39c251ad9c862a890fbe97bcc842a4aa168a`.

Additive public API reconciliation:

- PlayerLoginPlatformDescriptor(id,displayName,playerPlatform), Id, DisplayName,
  PlayerPlatform and IsEditor: immutable identity and explicit nullable player mapping
  (null means Editor). PlayerLoginPlatformCatalogTests covers ID/name validation, bounded
  names, defined player values, rejected Editor-as-player values and captured default/custom
  identity, display and mapping; PlayerCloudPlatformEditorTests observes the displayed label.
- PlayerLoginPlatformCatalog(platforms), Platforms and Default: input capture, immutable
  ordered output, null/missing Editor rejection, duplicate ID and ambiguous mapping rejection.
  Seven public built-in ID constants preserve persisted identities; default resolution and
  provider capability regression tests verify their consumers. A custom cloud adds its own
  descriptor without editing the built-in catalog or Manager.
- TryGet(id,out platform), GetRequired(id), Resolve(isEditor,playerPlatform): found/missing/null
  lookups, invalid required IDs, unknown mapping rejection and all six player mappings plus
  Editor override. No fallback host is invented. New catalog tests exercise these contracts.
- PlayerProgressCloudConfig.PlatformCatalog: Configure override with a backward-compatible
  default. Cloud Validate and CaptureLogins use catalog-aware current/legacy validation;
  missing catalogs and unregistered hosts fail before factory calls. Generic no-argument
  validation remains supported. Shared providers do not share per-cloud enablement.
  A real installer composition test proves the cloud's custom Editor mapping reaches runtime
  creation; the existing optional local-only path and account tests remain in the group.

The catalog-aware provider/entry overloads and selection resolver are internal; no provider
SDK API, backend schema, assembly dependency or new serialized asset contract was added.
Unity Player Accounts keeps its existing capability subset. Metadata registration does
not establish SDK/platform support. Custom cloud implementations must supply a stable
immutable PlatformCatalog consistently across validation, authoring and runtime creation.

Evidence: **41** new cases across PlayerLoginPlatformCatalogTests and
PlayerCloudPlatformEditorTests, plus unchanged focused regressions, **138/138** final
Unity Edit Mode tests across two current-source requests. Zero skipped/inconclusive cases
and compiler diagnostics; all three
affected assemblies compiled before import. Request `672f55689e90411cba63b8cdfb4fb6e5`;
source hash `5292fbd8afb9b50f53e005156170dfafb0e2491343c286f29e1f5be763126cd3`.
NUnit: `Library/UnityArchitect/Automation/TestResults/672f55689e90411cba63b8cdfb4fb6e5.xml`.
The 27 selection cases were run separately after discovery reconciliation found an incorrect
namespace in the initial filter. Supplemental request `024be87a663549c793f9ab407508af62` has the same
source hash; NUnit: `Library/UnityArchitect/Automation/TestResults/024be87a663549c793f9ab407508af62.xml`. The main result contains 111 distinct
cases and the supplement 27, with all eight intended fixtures represented.

Actual Manager host evidence: isolated in-memory configurations at widths 340/720, native
checkbox input, serialized selection, Undo/Redo and removing a selected unsupported row.
Provider-instance cache checks include serialized array changes and Undo/Redo, entry and
pending reference changes, invalid/missing capability sources, stable repeated repaint and
queued-callback disposal. Unknown authored IDs are preserved. Intermediate fixed-frame
waits were replaced with bounded state/repaint waits; only the final result is passing proof.
Fresh architecture, authoring, metadata, governance and preservation checks are recorded
in Documentation/History/ProjectReview.md. No module ledger status is promoted.

Invalidation: changed catalog/descriptor/installer, cloud/provider validation or Inspector
source; mapping/support semantics; Unity/package/native Editor event changes; contradictory
user workflow evidence. Boundary: no production SDK login, player build, custom backend,
production scene, device or performance validation. PlayerProgress remains Evidence Mapping;
unrelated prior API evidence and the open R8 credential-exchange boundary remain unchanged.


## PlayerProgress — Unity Player Accounts config Inspector evidence (2026-10-05)

Project fact; source-bound, high confidence for the bounded local Editor observations.
Scope: UnityArchitect.Game.Editor / Game.Editor.UnityPlayerAccountsLoginConfigEditor.
Exact approval: `ef024e62bda8fd9173686fd6bb631e2a053049ae314d811cd6be881be1bee875`.

Public API reconciliation: the new sealed CustomEditor type and its OnInspectorGUI override
are Unity Editor entry points. Native PropertyEditor tests cover actual drawing at widths
340/720, Refresh mouse input, read-only Client ID keyboard input, settings navigation callback
and repaint without repeated settings reads. Registration tests retain the generic provider
Inspector for other types. There is no new runtime API, serialized configuration field,
provider factory, cloud contract, package or assembly dependency.

Private lifecycle coverage includes debounced source changes, Undo/Redo, queued disposal,
missing/malformed/read-failing configuration, capability failure/recovery and actionable
navigation failure. Local configured status explicitly excludes remote registration/login
proof. Default-catalog capabilities are informational; each cloud retains its own enabled
platforms and authentication environment. The existing installed-SDK reader remains the
configuration source. Automated navigation substitutes a callback to avoid SDK asset writes.

Evidence: 15 new cases and 30 existing focused regressions, **45/45** final Edit Mode cases,
zero compiler diagnostics/skips/inconclusive results. Both affected assemblies compiled.
Request `f75768b8e28e456e8acb3d5e98240652`; source hash
`814da9a6f43ba0d81f66808170c9b2dd958bd858f30e29495fd9dac2bbd62c41`.
NUnit: `Library/UnityArchitect/Automation/TestResults/f75768b8e28e456e8acb3d5e98240652.xml`.
The initial new UI tests were corrected to await repaint after keyboard input. An unchanged
cloud platform serialized-edit/Undo case failed once and passed on rerun; its intermittent
failure remains unexplained and is not claimed fixed. See Documentation/History/ProjectReview.md.

Invalidation: changed Inspector, SDK reader/settings destination, provider capabilities,
platform catalog, Unity Editor lifecycle or contradictory user workflow evidence. No live
authentication, remote registration, Play Mode, device or performance proof. No whole-module
status promotion; capacity work and prior open review items remain deferred.


## PlayerProgress — Unity cloud exchange composition evidence (2026-10-05)

CF19 extension (2026-10-11): `PlayerProgressCloudConfig.SupportsLoginOnPlatform`
is a virtual capability query with backward-compatible provider/cloud defaults.
Unity cloud intersects acquisition and exchange support. Both login-list formats
are validated before runtime construction, and the existing cloud Inspector uses
the same query while preserving invalid selections for repair. Request
`9e6a52eb859d4b5a89336d2483acf419`, source hash
`3285a1a93518776a1d421928a1b886a0c1d2e00be5a541245739696828cdae3c`,
passed 25/25 focused exchange/platform tests, zero compiler diagnostics. Existing
custom-cloud consumer cases pass through the default capability implementation;
new mismatch cases cover both legacy and cloud-owned login entries. Native
pointer workflows and real OAuth/device acceptance were excluded. The earlier
request `0d3c167edf444fdfb62d13e4e2151790` timed out with zero tests, then was
replaced only after its active marker cleared; it is not passing evidence.


Project fact; source-bound, high confidence for local contracts and isolated composition.
Scope: Game.Persistent exchange configuration/registration and Unity cloud composition.
Exact approval: `c808d738a9097a7f28a1b19fa31f1170bee4ec9e5a84f702002e422e2eb787c1`.

Public API reconciliation:

- UnityCloudLoginExchangeConfig.Capture: explicit additive extension contract, implemented
  by an independent fixture without changing the Unity cloud class or Editor. Missing/null
  registration and thrown capture errors fail closed. Capture is required to avoid side effects
  and capture configuration inputs; arbitrary consumer delegate purity cannot be enforced.
- UnityCloudLoginExchangeRegistration constructor, ProviderId, CredentialKind, SupportedHosts
  and SupportsHost: validated identities, required delegate, nonempty unique host list, immutable
  captured list with unchanged previous capabilities after config edits. Registration rejects
  malformed metadata; cloud rejects IDs outside its platform catalog.
- ExchangeAsync: matching provider/kind, SDK and credential presence, released-credential
  rejection and non-null operation are checked before accepting exchange execution. Mismatch
  tests observe zero callback calls. Existing adapter tests retain credential disposal;
  new composed failure/cancellation tests observe drain and repeated close behavior.
- UnityPlayerProgressCloudConfig.CaptureExchanges: read-only map, built-in compatibility,
  additive configs, duplicate/built-in collision rejection and captured host metadata.
  SupportsLogin and CreateRuntime consume this registration model; unsupported selected
  execution hosts fail before login factories. Existing public signatures remain compatible.

Evidence: **19** new UnityCloudLoginExchangeTests and **51** focused regressions; **70/70**
final Edit Mode cases, zero compiler diagnostics/skips/inconclusive cases. Three affected
assemblies compiled. Request `65ac8aa6a9674602a30ba1c8a8670da9`, source hash
`d62033ff750f1f875cea817e4d58e998e1d3ad40d1af735c82675b6c54c4ddfb`;
NUnit: `Library/UnityArchitect/Automation/TestResults/65ac8aa6a9674602a30ba1c8a8670da9.xml`.

Consumer proof executes the production cloud's captured adapter factory against a substitute
SDK and then the real adapter/exchange, plus the same neutral login against a second cloud.
Native existing cloud Inspector windows at 340/720 perform reference Delete and Undo/Redo.
Earlier UI attempts lacked a single-click count; final events exercise native ObjectField
focus rather than forcing a control ID. See Documentation/History/ProjectReview.md for setup/evidence.

Invalidation: changed cloud/config/registration or adapter contracts, credential semantics,
platform catalog, Unity serialization/native Inspector event behavior or contrary user evidence.
Boundary: real Unity Services initialization, external provider login/exchange, player builds,
Play Mode, device and performance remain unverified. No Authentication or PlayerProgress
module status promotion. The previously unexplained intermittent platform test failure is
retained, not declared repaired by this passing regression group.


## PlayerProgress — account timing and observation evidence (2026-10-05)

Project fact; source-bound, high confidence for the scoped configuration and local lifecycle
observations. Scope: Game.Persistent account composition and Game.Settings account presenter.
Exact approval: `c4432809997ee2d2b862870d8d92e43f137d7159513eca98d77f4ec4c91596fc`.

Public API reconciliation:

- PlayerAccountTimingConfig constructor, RestoreTimeout, CommandTimeout and Validate:
  independent configured deadlines with 120-second defaults; nonfinite, nonpositive,
  sub-millisecond and scheduler-out-of-range input rejected. Corrupted serialized field
  values fail validation before account operations. Null/absent config retains defaults.
- AccountObservationConfig constructor, Interval and Validate: one-second default and
  configurable finite positive timer duration. Invalid constructor/serialized inputs reject
  presenter creation before any loop. CaptureDuration is shared internal timer validation,
  not another public policy framework.
- Existing installer and binder public contracts are unchanged. Their additive serialized
  Timing/Observation fields flow through real composition/factory calls. Internal service
  and presenter constructor additions are optional and backward compatible. No package,
  assembly, authentication event or cloud/save contract changes.

Behavior evidence includes independent configured restore/command cancellation; checkpoint
and pending SDK drain before release; retry after restore settles; immutable captured values
across later config edits; visible observation of expiry and late cleanup; stopped observation
on Back/deactivate/dispose; no prior-panel completion/error refresh after close/reopen.
The command still owns its pending work after cancellation. The reopened panel has a new
observation lifetime, whose updates are independent of the old callback.

Verification: **86/86** final Edit Mode cases, including **25** added cases across account
service/presenter fixtures. Zero compiler diagnostics/skips/inconclusive cases; Game,
Game.Editor and Game.Tests compiled. Request `ee967739630348408d92c0a432a2dbbf`;
source hash `ac020f0e7e928778940e8e72e1956659da64120537a0ddb817555d7807f09d74`.
NUnit: `Library/UnityArchitect/Automation/TestResults/ee967739630348408d92c0a432a2dbbf.xml`.
See Documentation/History/ProjectReview.md for scope, composition and operational setup.

Invalidation: changed timing config, service constructor/deadline/cancellation, presenter
callback or visibility lifecycle, binder/installer composition, timer/runtime behavior or
contradictory user observation. Boundary: fakes exercise service/presenter behavior, not
real SDK expiry, production Canvas interaction, Play Mode or device performance. A faster
configured cadence is not a performance recommendation. R12B/R12C and provider HTTP timing
remain open; no module status promotion or claim to fix the earlier intermittent Editor test.


## Settings — local persistence timing evidence (2026-10-05)

Project fact; source-bound, high confidence for scoped configuration, composition and Edit
Mode scheduling observations. Scope: Game.Persistent settings configuration and persistence.
Exact approval: `ea06560e0fe30c8cec07bae676ac234873b0695f7648ca881e78bc623a811913`.

Public API reconciliation: GameSettingsPersistenceConfig constructor, SaveDebounce and
Validate accept finite nonnegative TimeSpan-representable seconds, preserve the 0.5-second
default and support zero as a scheduled next-turn save. Constructor and corrupted serialized
field tests reject invalid values. SettingsServiceInstaller public signatures are unchanged;
its new serialized Persistence config is captured during composition. GameSettingsPersistence
is internal; its optional final constructor parameter preserves old callers and null defaults.
No save schema, key, cloud policy or shared service identity changed.

Fifteen added cases cover supported/default/custom/zero windows, five invalid inputs,
captured values across edits, coalesced latest data, no inline write, a window longer than
the former default, immediate SaveNow, shutdown without duplicate write, disposal cancellation,
failed scheduled save recovery, read-only protection and actual installer composition.
The installed UniTask loop runs these cases with isolated storage records. The older profile
and cloud-restoration tests remain regression evidence for whole-checkpoint persistence.

Verification: **46/46** Edit Mode cases, zero compiler diagnostics/skips/inconclusive cases.
Game, Game.Editor and Game.Tests compiled. Request `3520dc60600542da90aa5a2b99ca95cd`;
source hash `97a3039baf8575f6e262ebba3ebb34a972a3af741ad6cfd8e1b01314b55e190e`.
NUnit: `Library/UnityArchitect/Automation/TestResults/3520dc60600542da90aa5a2b99ca95cd.xml`.
See Documentation/History/ProjectReview.md and Assets/Game/Runtime/Persistent/README.md.

Invalidation: changed config, installer capture, persistence scheduling/revision/flush logic,
profile synchronization or UniTask timing behavior; contradictory user workflow evidence.
Boundary: installed UniTask uses Realtime in Edit Mode, so these tests do not establish player
unscaled-time behavior, production UI interaction or device performance. No real remote login
or storage request and no whole-module promotion. Mission retry and provider HTTP timing
remain open; account timing, cloud auto-save and capacity are separate policy owners.


## R12C — Mission commit retry configuration (2026-10-05)

Classification: project fact; bounded integration evidence, no whole-module promotion.
Topics: mission progress, stale drafts, reward idempotency, composition, retry configuration.
Scope: Game.Gameplay MissionCommitRetryConfig, GameplaySceneServiceInstaller and both
mission repositories; claim state verified for the isolated Editor workflows below.
Confidence: high; freshness is bound to the final source hash and current test fixture.

Public API reconciliation: `MissionCommitRetryConfig(int maxAttempts = 8)` validates a
positive total-attempt count; `MaxAttempts` also validates serialized input; `Validate()`
exposes the same validation to composition. Constructor, getter and validation are covered
by default eight, positive custom/int.MaxValue and zero/negative serialized/constructor
cases. Optional final repository configuration preserves old callers and null defaults.
The default Inspector exposes `GameplaySceneServiceInstaller > Commit Retry > Max Attempts`.
Both factories capture values before resolution; both repositories capture values before
source config edits. No save identifier/schema or provider contract changed.

Thirteen new integration cases use the real isolated file-backed progress owner. One
attempt rejects stale data, two attempts reread and persist the latest sequence/balance,
an already-claimed sequence does not add coins or write again, and canceled waiters cannot
publish a reward. Tests verify write counts and persisted state after reopening. Existing
save-failure and earned-reward drain tests retain lifecycle evidence.

Verification: **56/56** tests passed across progress integration (24), complete data/cloud
restoration (9), rewarded-ad claims (10), mission runtime integration (10) and sessions (3).
Game, Game.Editor and Game.Tests compiled; no compiler diagnostics, skips or inconclusive
cases. Request `f5d9e66a33fa496b8029681463a5defe`; source hash
`b30435d3567929637df6b9621cdb17e12b2c5118ea42ba0fc42105ff315947b6`.
NUnit: `Library/UnityArchitect/Automation/TestResults/f5d9e66a33fa496b8029681463a5defe.xml`.
Earlier interrupted/source-mismatched runs are not closure evidence; recovery and fixture
corrections are recorded in Documentation/History/ProjectReview.md.

Invalidation: changed retry policy/config validation, installer capture, repository drafts,
reward sequence validation, progress operation ownership or contradictory user evidence.
Boundary: isolated Edit Mode/file storage proves this local workflow; no real remote
login/storage, player UI, device or performance claim. Provider HTTP timing, R2/R5/R6,
complete API mapping and external gates remain open. Capacity/large saves remain deferred.


## R12D — Unity Cloud Save timing API (2026-10-05)

Classification: project fact; scope is the Unity PlayerProgress adapter and Game composition.
Topics: HTTP timing, cancellation, native cleanup, read deadline, upload uncertainty.
Claim state: verified for the isolated workflows below; confidence high; freshness source-bound.
No whole-module status is promoted.

Public API reconciliation:

- UnityCloudSaveTimingOptions constructor and ReadTimeout/UploadTimeout/PollInterval expose
  immutable, validated positive integer-derived durations. Three public default constants
  own 30-second read, 30-second upload and 10-ms polling values. Tests cover defaults, custom
  durations, zero/negative inputs, polling beyond a deadline and native-representable maxima.
- UnityPlayerProgressTimingConfig.Capture and UnityPlayerProgressCloudConfig.CaptureTiming
  produce independent validated snapshots; absent/null config retains defaults. CreateRuntime
  captures before lazy session construction. Its structural capture test inspects the factory
  snapshot without authenticating; it is not an end-to-end login claim.
- UnityCloudSaveProgressSession adds the capacity-plus-timing constructor while preserving
  existing public constructors. A synthetic-auth session proves forwarding a custom read
  deadline through the real read operation; older constructor cases remain regressions.
- Reader and native transport behavior is proven through decreasing total read budget,
  timeout without partial candidates, configured POST expiry, interruptible long polling,
  GET remaining time shorter than polling, and loopback connection closure before successful
  test completion. Existing write-uncertainty and owner-drain tests remain applicable.

Final evidence: **155/155** Edit Mode tests, 17 added, no compiler diagnostics/skips/inconclusive
results. Four affected assemblies compiled: Unity platform PlayerProgress, Game, Game.Editor,
Game.Tests. Request `70a5d20552a143968d0ee0950e4f0710`; source hash
`3af90c141805be9b8c45a90dbf10197d1b228244d02d6cb0ba2245f969ea1857`.
NUnit: `Library/UnityArchitect/Automation/TestResults/70a5d20552a143968d0ee0950e4f0710.xml`.
The preceding 153/155 result exposed an extra poll after abort and is superseded by the
unchanged-assertion rerun after the transport fix. See Documentation/History/ProjectReview.md and
Assets/UnityArchitect/Modules/PlayerProgress/README.md for setup and recovery boundaries.

Invalidation: changed timing capture/validation, dispatcher wait/abort/disposal, native HTTP
behavior, deadline traversal, upload reconciliation or contradictory user workflow evidence.
Limits: loopback and synthetic identity only; no real UGS login/endpoint, device scheduling,
production Inspector interaction or performance guarantee. Deadlines require the Unity main
thread to remain available for cleanup. Capacity and large-save policy remain deferred.


## R2A policy correction — optional IAP verification (2026-10-05)

The user withdrew the mandatory player-verifier policy. R2A unavailable composition
is reverted; its new service, enum value and diagnostics API are not retained public
contracts. Existing optional verification remains: disabled verification uses normal
store/fulfillment; enabled verification requires an assigned factory and checks proof
before fulfillment. Earlier verified evidence remains source-bound. Current Unity
verification is incomplete: request c61053d8436b43a3bd7df36e63c24b44 stalled at the
existing synchronous cancellation assertion after an unrelated fixed Catalog-count
assertion failed. Recovery and real store/device checks remain outstanding.

Local correction validation: seven affected assemblies compile with zero diagnostics.
Source is restored to the pre-R2A optional-verification implementation; candidate tests
include `Validate_RequiresVerifierOnlyWhenEnabled`,
`Module_WhenFactoryConfigured_ResolvesOneInjectedProcessor`, and
`Module_WhenVerificationEnabled_VerifiesBeforeFulfillment`. No fresh Unity pass is
claimed; stalled-run recovery remains pending and no production asset was changed.


### R2 optional-verification recovery evidence (2026-10-05)

Supersedes the pending local-validation status above: request
`57b6cff17aec43fd8f07283c1e924574`, exact source hash
`5809b37661cb83fe749cd3a47b1b54e2c572375dda53929490425de2eaa0747c`,
passed 82/82 Unity Edit Mode tests across 12 fixtures with zero compiler diagnostics,
failures, skips or inconclusive results. Current source and cleaned request markers
match this result. Seven affected assemblies also compile separately.

Configuration's enabled-only verifier requirement, module composition with direct
fulfillment and verification decoration, verification acceptance/rejection/deferment,
service cancellation/pending/confirmation contracts, Game persistent entitlement
idempotency, startup and Shop consumers are locally verified by the existing fixtures.
The two repaired test workflows passed: configured entitlement lookup in a multi-product
Catalog, and awaited caller cancellation followed by accepted-order fulfillment.
No public API was added in recovery; no new unavailable-service API remains.
This does not close whole-module API mapping or real backend/store/device evidence.


## R6A — Save read-boundary evidence (2026-10-05)

No public signatures changed. Bounded member mapping:

- `UnityArchitect.Systems.Save.ISaveService.TryLoadAsync<TValue>(string, CancellationToken)`:
  Contract/Lifecycle evidence for missing data, serializer-null/rejected data,
  storage failure propagation, pre-cancellation and cancellation after a gated read,
  no writes/deletes and successful retry.
- `UnityArchitect.Systems.Save.IVersionedSaveService.TryLoadAsync<TValue>(string, int, CancellationToken)`:
  the same read/cancellation paths, null envelope classified Corrupted, and raw
  legacy/envelope-v1/envelope-v2 migration without rewriting stored bytes.
- Owning-contract evidence: `SaveLoadResult<TValue>.Status` and
  `VersionedSaveLoadResult<TValue>.Status`, `Value`, `WasMigrated`,
  `StoredSchemaVersion`, `TargetSchemaVersion` are observed through those workflows.
- Composition evidence: public `SaveModule.ConfigureServices` supplies both read APIs
  and `ISaveMigrationRegistry`; a replacement storage/serializer is exercised through
  the consumer. `SaveAsync` v2 generation and one-step Register are setup/compatibility
  evidence here, not full write/migration API verification.

`SaveReadContractTests` adds 17 passing cases. Current-source Unity request
`380f72d706f44260ac551db296cef8f2`, hash
`4b78f856229f348e0f25dce48eaf953af65bf623724a96b4f101ff4d1a1309d6`,
passes 96/96 total, including 12 Save key authoring, 58 local PlayerProgress session
and 9 whole-game restore cases. Ten affected assemblies compile; Unity compiler
diagnostics are zero; exact source and request-marker cleanup are verified.

Boundary: Save's whole-module status remains Inventory Pending. This maps only the
approved read outcomes, not every overload/value member, invalid-input case,
migration registry rule, file-storage crash recovery or device/provider workflow.
No observed data-loss incident is attributed to the reproduced extension-point bugs.


## R6B — Save recovery and migration evidence (2026-10-05)

Bounded member mapping, with no new public signatures:

- `ISaveInspection.ListKeysAsync(CancellationToken)`: real Unity adapter composition
  verifies missing-directory behavior, sorted/deduplicated destination and backup keys,
  exclusion of temporary/unrelated files, byte-for-byte read-only listing and
  cancellation/disposal rejection. SaveDataDebugPageProvider remains the current
  runtime consumer; these tests do not establish device UI interaction.
- `ISaveStorage.ReadAsync`, `TryReadAsync`, `ExistsAsync`, `WriteAsync`, `DeleteAsync`,
  `DeleteAllAsync`: prepared-file recovery precedence, committed backup recovery,
  uncommitted-temp rejection, replace/reopen, scoped cleanup, pre-cancellation and
  rejection after repeated disposal through public UnitySaveModule composition.
- `ISaveMigrationRegistry.Register<TValue>(int, int, Func<TValue,TValue>)`: negative,
  non-adjacent, overflow, null and duplicate validation; independent value-type
  registrations; maximum valid transition observed through a real versioned load.
- `IVersionedSaveService.TryLoadAsync`: ordered migration chain, missing-chain retry,
  null migration result and newer-schema classification without rewriting stored
  bytes; result value/version/migration properties have owning-contract evidence.

SaveStorageRecoveryTests adds 17 cases and SaveMigrationContractTests adds 13. Final
request `8b52510112194857a8425fbf024acc4d`, current source hash
`81b56e2e7a58a7c9666b4f73f1242e72cef76cc9a17401571020445af621850f`,
passes 126/126 including the existing R6A and PlayerProgress restore/session regression
fixtures, with zero compiler diagnostics. Ten affected assemblies compile; exact
NUnit/source identity and request cleanup are verified. Test storage is isolated and
removed in teardown; production assets/data and unrelated source are preserved.

Save remains Inventory Pending for complete surface reconciliation. Prepared remnant
files do not prove interrupted native commit durability, fallback fault recovery,
concurrent shutdown races, complete registry callback exception policy, or device
behavior. Do not promote this bounded evidence into whole-module completion.


## R6C — Save shutdown/write-error evidence (2026-10-05)

UnityFileSaveStorage's IDisposable ownership now has an atomic winner for repeated
and concurrent calls, with volatile rejection of subsequent operations. There is
no public signature change and no synchronous shutdown wait. Before/after temporary
stress probes used 10,000 dispose pairs: 11 ObjectDisposedException failures before,
zero after. This is bounded observed evidence, not a complete concurrency proof.

SaveStorageRecoveryTests adds 17 current-source cases. Fourteen gate-controlled
cases exercise public ISaveInspection.ListKeysAsync and ISaveStorage ReadAsync,
TryReadAsync, ExistsAsync, WriteAsync, DeleteAsync and DeleteAllAsync while queued;
caller cancellation and disposal both cancel without file mutation or leaked gate
ownership. Later operations retry on the live provider, or a reopened provider
after shutdown. The private gate is controlled only by tests; production has no
new seam. Two real-filesystem write failures preserve prior bytes and support
retry/reopen; one 256-instance stress case covers concurrent/repeated disposal.

Final request `6bce8f27c50143cb859accd35193adad`, exact hash
`c2e6fabbe0a742d8f8f616192f162e3ea8de30394702713c5976b25e7d5bc932`,
passes 143/143 with zero compiler diagnostics. Storage fixture total is 34, with
existing migration/read/authoring and PlayerProgress local/restore cases retained.
Ten affected assemblies compile; current source and cleared markers are verified.

Save remains Inventory Pending for complete member mapping. Native commit/fallback
fault injection, shutdown inside active native I/O, power-loss and target-device
durability remain unverified; isolated filesystem obstacle tests cannot close them.


## R6D — Save service/serializer/envelope API evidence (2026-10-05)

Tests-only reconciliation; no public API or runtime behavior changed. Current source
is authoritative: the owning snapshot query returns 77 historical entries but lacks
ISaveInspection. Do not promote the module from that snapshot or test totals alone.

| Owned member/workflow | Current evidence | Boundary |
| --- | --- | --- |
| ISaveService.SaveAsync/LoadAsync/TryLoadAsync | SaveServiceContractTests: supported DTO values, missing required/optional load, invalid keys/null save, cancellation, stored-byte preservation | General provider contracts retain R6A cases; arbitrary serializer types are not promised |
| ISaveService.ExistsAsync/DeleteAsync/DeleteAllAsync | SaveServiceContractTests: real composed file service and scoped cleanup, invalid keys and cancellation | External filesystem failures retain separate storage boundary |
| ISaveSerializer.Serialize/Deserialize through UnitySaveModule | SaveServiceContractTests: nested fields/arrays/Unicode, null/empty/malformed inputs and exception classification | Unity JSON-supported DTOs, not every possible generic type |
| SaveConfig.Validate/ResolveDirectoryPath, DirectoryName/FileExtension | Invalid config fails before service use; isolated configured directory and persisted paths observed through workflows | Persistent asset creation/Undo remain Editor workflow evidence |
| SaveModule.ConfigureServices, UnitySaveModule constructor/ConfigureServices | Both public services resolve and perform real workflows; null inputs reject | Composition availability alone is not the behavioral proof |
| IVersionedSaveService.SaveAsync/TryLoadAsync and SaveEnvelopeFormat.Current | SaveEnvelopeContractTests: v2 payload checksum/metadata roundtrip, invalid input preserves prior data, corruption rejects without overwrite | Legacy/raw/v1 and migration evidence remain in R6A-B |
| SaveLoadResult and VersionedSaveLoadResult passive status/value/error/version/migration properties | Observed through success, not-found, corrupt and migration workflows across R6A-D | Legacy public bool/value constructor has no new direct evidence |
| ISaveInspection and ISaveStorage lifecycle/operations | R6B-C plus unchanged regression fixtures | Native commit/fallback faults and device durability still pending |
| SaveKeyAttribute/Generator/Drawer and SaveManagerWindow.Open overloads | Existing key-authoring evidence and 12 current fixture cases; source navigation for Manager | Actual Manager/Inspector interaction is not established by this test slice |

New fixtures: SaveServiceContractTests 20 cases and SaveEnvelopeContractTests 10.
Final request `b906e5e0f0ac4d9ca367222465f8dc86`, current source hash
`6617b803a8ccb30d109624086aca251b2eae39766279bf5896bc0f1aa50e5856`,
passes 173/173 across eight fixtures, zero compiler diagnostics and no skipped or
inconclusive cases. Test assembly compilation, exact source/NUnit identity and
request cleanup pass. Data is isolated; no runtime source or production assets changed.

Save remains Inventory Pending until the remaining surface is reconciled; this is
workflow/member-group evidence, not a replacement for the complete stable-signature
inventory or production Editor/device gates.


## R6E — Editor save deletion evidence (2026-10-05)

Classification: verified project file-processing fix with a separate production
GUI interaction boundary. Current source supersedes the historical snapshot for
these additive constants. Save remains Inventory Pending.

| Member/workflow | Evidence | Remaining boundary |
| --- | --- | --- |
| SaveConfig.TemporaryExtension / BackupExtension | Runtime storage consumes the shared unchanged suffixes; existing storage recovery cases plus Editor deletion/reopen regression | Device/native durability remains pending |
| SaveConfig.LegacyBackupExtension | `.save.bak` deletion case preserves existing Editor cleanup compatibility | No new runtime recovery format promised |
| SaveConfig.EditorTemporaryExtension / EditorBackupExtension | Actual import and cleanup consume the same definitions; each artifact deletion tested | Import/export user interaction is not verified here |
| Save Manager and toolbar clear-all utility | All recognized artifacts removed, repeated deletion safe, unrelated/nested data preserved; reopening ISaveStorage cannot recover deleted data | Actual confirmation/click workflow and filesystem permission failures remain pending |
| Save Manager single-slot deletion | Exact validated key and all matching artifact paths; another key remains readable | No multi-file atomic deletion guarantee on I/O failure |
| SaveManagerWindow refresh state | Production RefreshEntries counts backup-only data for Delete All and returns to zero after cleanup; refresh itself preserves bytes | Snapshot test does not prove GUI input |

SaveEditorDeletionTests adds 15 cases. Final exact-source Unity request
`76beded189334753acedbf10c01d90db`, source hash
`313554e6b1832b332a6a0277197b84a70e3597c0bcde3ed211d1451ce54c2081`,
passes 188/188 across Save, local PlayerProgress and whole-game restore fixtures,
with zero compiler diagnostics, failures, skips or inconclusive cases. Ten affected
assemblies compile. Source/NUnit identity and request cleanup match. Isolated file
processing evidence does not establish a cause for every earlier user report or
complete the stable-signature inventory. Revalidate if suffix ownership, deletion
wiring, recovery rules, Editor busy guards or filesystem semantics change.


## R6F — Save Manager import transaction evidence (2026-10-05)

Classification: verified project repair at the production transaction/decision
method boundary. No new public API; Save remains Inventory Pending.

| Workflow | Evidence | Boundary |
| --- | --- | --- |
| Import source failure and retry | Production CopyAtomic tested with missing source and directory source, current primary and sole backup; previous bytes survive and retry commits exact replacement bytes | Native chooser, process termination and arbitrary I/O faults are not verified |
| Commit obstacles and self-import | Destination/backup directory obstacles preserve old data; retry succeeds; same source/destination retains bytes and clears temporary artifacts | No general cross-process atomicity guarantee |
| Replace confirmation decision | Primary, runtime/Editor/legacy backup are recognized; temporary/unrelated suffixes do not count; detection preserves files | Decision tests plus source wiring, not actual modal interaction |
| Import preparation | Valid config resolves without creating files/directories; invalid config/key reject; production flow revalidates busy/config/target after dialog | Actual Cancel click and live state changes during dialog remain unverified |

SaveEditorImportTests contributes 19 cases. Unity request
`9b24d16c1f704db2bbbe98375a975bd6`, current source hash
`e25a792b6d04ebe5f8827077b1096dc464dc2deb7b0ab30e6519049261c6d8f0`,
passes 207/207 including unchanged Save deletion/recovery/envelope, PlayerProgress
local session and whole-game restore regression fixtures. Compiler diagnostics,
failures, skips and inconclusive counts are zero. Three affected assemblies
compile. Exact source/NUnit identity and request cleanup pass. Revalidate this
claim if import ordering, confirmation detection, suffixes, filesystem semantics
or Editor busy/config guards change. This evidence does not close the remaining
module inventory or production GUI/device gates.


## R6G — Save current public-surface reconciliation (2026-10-05)

**Current status: Evidence Mapping.** This supersedes Inventory Pending in the
historical R6A-F conclusions only for inventory completeness. It does not promote
Save to Runtime Verified or close production Editor/device gates.

The bounded owning CompiledApiScanner inspected freshly compiled current-source
Systems.Save, Platforms.Unity.Save and Save.Editor assemblies: 61 + 17 + 10 =
88 entries across 19 public types. Entries include declarations, enum values,
constants, constructors and passive properties; they are not 88 independent
behaviors. Public members on internal types are excluded. Internal storage,
serializer, transaction and utility implementations retain evidence through
public consumers or explicitly labelled Editor method-level tests.

The existing .NET 9 inventory executable was unavailable on this host. During
read-only diagnosis, the unchanged owning scanner sources ran under Unity's
.NET 6 runtime with a temporary compatibility extension implementing
`Order(comparer)` as `OrderBy(value => value, comparer)`. Neither repository tools
nor global snapshots were rewritten. Imported DLL timestamps were insufficient
for freshness, so three current-source assemblies were compiled separately for
this reconciliation. No Unity refresh, test run or compilation was repeated in
the documentation-only implementation. Historical 77-entry snapshot queries
remain navigation only; their member count is not this surface's identity.

Identity uses assembly + fully qualified declaring type + kind + exact scanner
signature below. Scanner notation `!0` denotes a type parameter and `!!0` a method
parameter. Its `CancellationToken = null` metadata notation denotes the default
value-type argument, not a nullable cancellation contract. Implicit constructors
and declaration spelling are retained verbatim; availability is not behavior.

Bounded surface SHA-256: `1d4929dc7d7a94982a72f66b2b93a6ab41cfa9a8c3649ee9c724cd12160a3bad`.
Source-set SHA-256: `8f39d20a3abbcaa58522d604245d14a3465382097a10e4e8dd6fdb4b47e4a41c`.
Both hash sorted, newline-joined identities (surface: assembly|type|kind|signature;
source: project-relative path|file SHA-256, no final newline).

| Assembly | Compiled evidence SHA-256 |
| --- | --- |
| `UnityArchitect.Systems.Save` | `0581fc2e49b9636b70d04cc134dbfff37d926f0220868a6398c6cbd83f07fe45` |
| `UnityArchitect.Platforms.Unity.Save` | `dfb58dd145ff66b48fb650e6a914432c063a75a1c9342d5e92e58ca1e7eb37ae` |
| `UnityArchitect.Platforms.Unity.Save.Editor` | `03fe7713502e37bd1b26416a772b1b788dc76c402d63f64e16ceb3835c8727c2` |

### Evidence key and limits

- **A:** SaveStorageRecoveryTests (R6B-C): readonly key inspection, recoverable
  backups, cancellation and disposed/queued storage behavior. Native/device
  durability remains unverified.
- **B:** SaveStorageRecoveryTests and SaveServiceContractTests (R6B-D): actual
  storage read/write/existence/deletion, interrupted-file recovery and bounded
  write obstacles. Not exhaustive native commit/fallback or power-loss evidence.
- **C:** SaveServiceContractTests (R6D): real Unity serializer roundtrip and
  invalid/null/empty input through composition; supported Unity JSON DTOs only.
- **D:** SaveReadContractTests and SaveServiceContractTests (R6A/D): service
  success/missing/corruption, cancellation, failure/retry and scoped deletion;
  returned result properties/factories/enums are owning-contract evidence.
- **E:** SaveReadContractTests and SaveEnvelopeContractTests (R6A/D): raw/v1/v2
  loading, checksum/envelope rejection, values and statuses through consumers.
- **F:** SaveMigrationContractTests (R6B): registration validation, typed chains,
  missing migration/retry, newer schema and preservation of stored bytes.
- **G:** SaveKeyPropertyDrawerTests validation projection plus service/storage
  invalid-key fixtures: invalid names reject before the tested mutations.
- **H:** SaveServiceContractTests and migration/read fixtures construct modules
  and use resolved services; dependency properties and implicit SaveModule
  construction inherit this composition evidence, not standalone accessor tests.
- **I:** SaveServiceContractTests plus R6E-F deletion/import fixtures cover config
  validation/path use and shared suffix consumers. ScriptableObject.CreateInstance
  is the supported tested construction path; new SaveConfig() is not a supported
  Unity asset-authoring workflow. SaveConfig-specific persistent asset authoring
  remains pending; R6I verifies the distinct RemoteConfigConfig SaveKey consumer
  and must not be used to close SaveConfig's Inspector/asset gate.
- **J:** SaveKeyPropertyDrawerTests covers validation/height/geometry/context
  helpers. R6H adds actual EditorGUI.PropertyField dispatch to the production
  drawer, native mouse/key events, Generate, invalid rename rejection, Cancel,
  Save, Undo/Redo, and multi-target protection in an isolated EditorWindow.
  SaveKeyAttribute remains a passive marker, exercised through this dispatch.
  R6I separately verifies persistence of the actual RemoteConfigConfig.cacheKey
  field through the shared serialized-application path. This is not an end-to-end
  native Inspector interaction test. Inspector-host integration, caret/selection
  visual quality, selection-change draft cancellation and live Play Mode
  transitions remain gaps.
- **K:** SaveKeyGeneratorTests (R6H) verifies 12 cases: normal/PascalCase/acronym
  names, digits/separators, Unicode, rejection of unusable names, repeatability
  and culture independence. This is bounded Contract evidence, not a guarantee
  of globally unique keys or migration when an asset/key is renamed. R6I also
  observes a generated key after its real RemoteConfigConfig consumer is saved,
  unloaded and reimported; changing its display name does not regenerate the key.
- **L:** SaveEditorDeletionTests and SaveEditorImportTests (R6E-F) verify production
  refresh/deletion/import methods and decisions. Window creation via
  ScriptableObject.CreateInstance is observed; native Open/Open(config), config
  discovery/selection, dialogs, import/export interaction and complete asset
  authoring remain gaps. A direct EditorWindow constructor is not a supported
  Unity window workflow. Private transaction tests are not evidence for clicking
  or canceling native dialogs.
- **M:** The legacy public SaveLoadResult(bool, value) constructor lacks direct
  behavioral evidence. Factory/result consumer tests do not establish this
  compatibility entry; keep it explicitly Not Covered.

### Exact current entry mapping

Each numbered entry appears exactly once. Assembly and fully qualified type are
provided by the containing group; the signature and kind complete the identity.
Declaration rows inherit their group's limits, not blanket verification.

#### UnityArchitect.Systems.Save.ISaveInspection

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 1 | type | ``public abstract interface UnityArchitect.Systems.Save.ISaveInspection`` | Declaration; owning workflow classification A | A |
| 2 | method | ``public abstract System.Threading.Tasks.Task<System.String[]> ListKeysAsync(System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | A |

#### UnityArchitect.Systems.Save.ISaveSerializer

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 3 | type | ``public abstract interface UnityArchitect.Systems.Save.ISaveSerializer`` | Declaration; owning workflow classification C | C |
| 4 | method | ``public abstract System.Byte[] Serialize<TValue>(!!0 value)`` | Unity serialization, bounded | C |
| 5 | method | ``public abstract !!0 Deserialize<TValue>(System.Byte[] data)`` | Unity serialization, bounded | C |

#### UnityArchitect.Systems.Save.ISaveService

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 6 | type | ``public abstract interface UnityArchitect.Systems.Save.ISaveService`` | Declaration; owning workflow classification D | D |
| 7 | method | ``public abstract System.Threading.Tasks.Task SaveAsync<TValue>(System.String key, !!0 value, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | D |
| 8 | method | ``public abstract System.Threading.Tasks.Task<!!0> LoadAsync<TValue>(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | D |
| 9 | method | ``public abstract System.Threading.Tasks.Task<UnityArchitect.Systems.Save.SaveLoadResult<!!0>> TryLoadAsync<TValue>(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | D |
| 10 | method | ``public abstract System.Threading.Tasks.Task<System.Boolean> ExistsAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | D |
| 11 | method | ``public abstract System.Threading.Tasks.Task DeleteAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | D |
| 12 | method | ``public abstract System.Threading.Tasks.Task DeleteAllAsync(System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | D |

#### UnityArchitect.Systems.Save.ISaveStorage

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 13 | type | ``public abstract interface UnityArchitect.Systems.Save.ISaveStorage`` | Declaration; owning workflow classification B | B |
| 14 | method | ``public abstract System.Threading.Tasks.Task WriteAsync(System.String key, System.Byte[] data, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | B |
| 15 | method | ``public abstract System.Threading.Tasks.Task<System.Byte[]> ReadAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | B |
| 16 | method | ``public abstract System.Threading.Tasks.Task<System.Byte[]> TryReadAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | B |
| 17 | method | ``public abstract System.Threading.Tasks.Task<System.Boolean> ExistsAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | B |
| 18 | method | ``public abstract System.Threading.Tasks.Task DeleteAsync(System.String key, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | B |
| 19 | method | ``public abstract System.Threading.Tasks.Task DeleteAllAsync(System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | B |

#### UnityArchitect.Systems.Save.SaveEnvelopeFormat

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 20 | type | ``public static class UnityArchitect.Systems.Save.SaveEnvelopeFormat`` | Declaration; owning workflow classification E | E |
| 21 | field | ``public static const System.Int32 Legacy = 1`` | Owning format contract | E |
| 22 | field | ``public static const System.Int32 Current = 2`` | Owning format contract | E |
| 23 | method | ``public static System.Boolean IsSupported(System.Int32 formatVersion)`` | Owning format contract | E |

#### UnityArchitect.Systems.Save.VersionedSaveLoadStatus

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 24 | type | ``public sealed enum UnityArchitect.Systems.Save.VersionedSaveLoadStatus`` | Declaration; owning workflow classification E/F | E/F |
| 25 | enum-value | ``public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus Succeeded = 0`` | Owning result contract | E/F |
| 26 | enum-value | ``public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus NotFound = 1`` | Owning result contract | E/F |
| 27 | enum-value | ``public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus Corrupted = 2`` | Owning result contract | E/F |
| 28 | enum-value | ``public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus NewerSchema = 3`` | Owning result contract | E/F |
| 29 | enum-value | ``public static const UnityArchitect.Systems.Save.VersionedSaveLoadStatus MigrationMissing = 4`` | Owning result contract | E/F |

#### UnityArchitect.Systems.Save.VersionedSaveLoadResult&#96;1

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 30 | type | ``public sealed class UnityArchitect.Systems.Save.VersionedSaveLoadResult`1`` | Declaration; owning workflow classification E/F | E/F |
| 31 | property | ``UnityArchitect.Systems.Save.VersionedSaveLoadStatus Status { public get; }`` | Owning result contract | E/F |
| 32 | property | ``!0 Value { public get; }`` | Owning result contract | E/F |
| 33 | property | ``System.Int32 StoredSchemaVersion { public get; }`` | Owning result contract | E/F |
| 34 | property | ``System.Int32 TargetSchemaVersion { public get; }`` | Owning result contract | E/F |
| 35 | property | ``System.String Error { public get; }`` | Owning result contract | E/F |
| 36 | property | ``System.Boolean Success { public get; }`` | Owning result contract | E/F |
| 37 | property | ``System.Boolean WasMigrated { public get; }`` | Owning result contract | E/F |

#### UnityArchitect.Systems.Save.IVersionedSaveService

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 38 | type | ``public abstract interface UnityArchitect.Systems.Save.IVersionedSaveService`` | Declaration; owning workflow classification E | E |
| 39 | method | ``public abstract System.Threading.Tasks.Task SaveAsync<TValue>(System.String key, !!0 value, System.Int32 schemaVersion, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | E |
| 40 | method | ``public abstract System.Threading.Tasks.Task<UnityArchitect.Systems.Save.VersionedSaveLoadResult<!!0>> TryLoadAsync<TValue>(System.String key, System.Int32 targetSchemaVersion, System.Threading.CancellationToken cancellationToken = null)`` | Contract/lifecycle, bounded | E |

#### UnityArchitect.Systems.Save.ISaveMigrationRegistry

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 41 | type | ``public abstract interface UnityArchitect.Systems.Save.ISaveMigrationRegistry`` | Declaration; owning workflow classification F | F |
| 42 | method | ``public abstract System.Void Register<TValue>(System.Int32 fromSchemaVersion, System.Int32 toSchemaVersion, System.Func<!!0, !!0> migration)`` | Contract, bounded | F |

#### UnityArchitect.Systems.Save.SaveKeyValidator

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 43 | type | ``public static class UnityArchitect.Systems.Save.SaveKeyValidator`` | Declaration; owning workflow classification G | G |
| 44 | method | ``public static System.Void Validate(System.String key)`` | Contract, bounded | G |

#### UnityArchitect.Systems.Save.SaveLoadStatus

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 45 | type | ``public sealed enum UnityArchitect.Systems.Save.SaveLoadStatus`` | Declaration; owning workflow classification D | D |
| 46 | enum-value | ``public static const UnityArchitect.Systems.Save.SaveLoadStatus Succeeded = 0`` | Owning result contract | D |
| 47 | enum-value | ``public static const UnityArchitect.Systems.Save.SaveLoadStatus NotFound = 1`` | Owning result contract | D |
| 48 | enum-value | ``public static const UnityArchitect.Systems.Save.SaveLoadStatus Corrupted = 2`` | Owning result contract | D |

#### UnityArchitect.Systems.Save.SaveLoadResult&#96;1

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 49 | type | ``public sealed class UnityArchitect.Systems.Save.SaveLoadResult`1`` | Declaration; owning workflow classification D | D |
| 50 | property | ``UnityArchitect.Systems.Save.SaveLoadStatus Status { public get; }`` | Owning result contract | D |
| 51 | property | ``System.Boolean Success { public get; }`` | Owning result contract | D |
| 52 | property | ``!0 Value { public get; }`` | Owning result contract | D |
| 53 | property | ``System.String Error { public get; }`` | Owning result contract | D |
| 54 | constructor | ``public ctor(System.Boolean success, !0 value)`` | Not Covered: legacy constructor gap | M |
| 55 | method | ``public static UnityArchitect.Systems.Save.SaveLoadResult<!0> Succeeded(!0 value)`` | Owning result contract | D |
| 56 | method | ``public static UnityArchitect.Systems.Save.SaveLoadResult<!0> NotFound()`` | Owning result contract | D |
| 57 | method | ``public static UnityArchitect.Systems.Save.SaveLoadResult<!0> Corrupted(System.String error = null)`` | Owning result contract | D |

#### UnityArchitect.Systems.Save.SaveModule

Assembly: `UnityArchitect.Systems.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 58 | type | ``public sealed class UnityArchitect.Systems.Save.SaveModule : UnityArchitect.Core.Modules.IModule`` | Declaration; owning workflow classification H | H |
| 59 | property | `` sealed overrideSystem.Collections.Generic.IReadOnlyList<System.Type> Dependencies { public get; }`` | Composition/owning contract | H |
| 60 | method | ``public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)`` | Composition/owning contract | H |
| 61 | constructor | ``public ctor()`` | Composition/owning contract | H |

#### UnityArchitect.Platforms.Unity.Save.SaveConfig

Assembly: `UnityArchitect.Platforms.Unity.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 62 | type | ``public sealed class UnityArchitect.Platforms.Unity.Save.SaveConfig : UnityEngine.ScriptableObject`` | Declaration; owning workflow classification I | I |
| 63 | field | ``public static const System.String FileExtension = ".save"`` | Unity configuration/owning contract | I |
| 64 | field | ``public static const System.String TemporaryExtension = ".tmp"`` | Unity configuration/owning contract | I |
| 65 | field | ``public static const System.String BackupExtension = ".backup"`` | Unity configuration/owning contract | I |
| 66 | field | ``public static const System.String LegacyBackupExtension = ".bak"`` | Unity configuration/owning contract | I |
| 67 | field | ``public static const System.String EditorTemporaryExtension = ".editor.tmp"`` | Unity configuration/owning contract | I |
| 68 | field | ``public static const System.String EditorBackupExtension = ".editor.backup"`` | Unity configuration/owning contract | I |
| 69 | property | ``System.String DirectoryName { public get; }`` | Unity configuration/owning contract | I |
| 70 | method | ``public System.Void Validate()`` | Unity configuration/owning contract | I |
| 71 | method | ``public System.String ResolveDirectoryPath()`` | Unity configuration/owning contract | I |
| 72 | constructor | ``public ctor()`` | Unity-owned construction; direct ctor not a supported authoring workflow | I |

#### UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute

Assembly: `UnityArchitect.Platforms.Unity.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 73 | type | ``public sealed class UnityArchitect.Platforms.Unity.Save.SaveKeyAttribute : UnityEngine.PropertyAttribute`` | Declaration; owning workflow classification J | J |
| 74 | constructor | ``public ctor()`` | Passive marker/source review; Editor gap | J |

#### UnityArchitect.Platforms.Unity.Save.UnitySaveModule

Assembly: `UnityArchitect.Platforms.Unity.Save`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 75 | type | ``public sealed class UnityArchitect.Platforms.Unity.Save.UnitySaveModule : UnityArchitect.Core.Modules.IModule`` | Declaration; owning workflow classification H | H |
| 76 | property | `` sealed overrideSystem.Collections.Generic.IReadOnlyList<System.Type> Dependencies { public get; }`` | Composition/owning contract | H |
| 77 | constructor | ``public ctor(UnityArchitect.Platforms.Unity.Save.SaveConfig config)`` | Composition/owning contract | H |
| 78 | method | ``public sealed override System.Void ConfigureServices(UnityArchitect.Core.DependencyInjection.ServiceCollection services)`` | Composition/owning contract | H |

#### UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator

Assembly: `UnityArchitect.Platforms.Unity.Save.Editor`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 79 | type | ``public static class UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyGenerator`` | Declaration; owning workflow classification K | K |
| 80 | method | ``public static System.String Generate(System.String assetName)`` | Contract: generator cases (R6H) | K |

#### UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer

Assembly: `UnityArchitect.Platforms.Unity.Save.Editor`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 81 | type | ``public sealed class UnityArchitect.Platforms.Unity.Save.Editor.SaveKeyPropertyDrawer : UnityEditor.PropertyDrawer`` | Declaration; owning workflow classification J | J |
| 82 | method | ``public override System.Void OnGUI(UnityEngine.Rect position, UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)`` | Partial Editor: actual drawer test host (R6H) | J |
| 83 | method | ``public override System.Single GetPropertyHeight(UnityEditor.SerializedProperty property, UnityEngine.GUIContent label)`` | Partial Editor: actual drawer test host (R6H) | J |
| 84 | constructor | ``public ctor()`` | Partial Editor: actual drawer test host (R6H) | J |

#### UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow

Assembly: `UnityArchitect.Platforms.Unity.Save.Editor`.

| Entry | Kind | Exact signature | Classification | Evidence |
| --- | --- | --- | --- | --- |
| 85 | type | ``public sealed class UnityArchitect.Platforms.Unity.Save.Editor.SaveManagerWindow : UnityEditor.EditorWindow`` | Declaration; owning workflow classification L | L |
| 86 | method | ``public static System.Void Open()`` | Partial Editor: method-level evidence only | L |
| 87 | method | ``public static System.Void Open(UnityArchitect.Platforms.Unity.Save.SaveConfig config)`` | Partial Editor: method-level evidence only | L |
| 88 | constructor | ``public ctor()`` | Unity-owned construction; direct ctor not a supported authoring workflow | L |

### Validation and next checkpoint

All 88 unique identities have one evidence/gap classification. Existing final R6F
request `9b24d16c1f704db2bbbe98375a975bd6` passed 207/207 with zero compiler
diagnostics; its source hash is
`e25a792b6d04ebe5f8827077b1096dc464dc2deb7b0ab30e6519049261c6d8f0`.
That result remains bounded regression evidence; this documentation change does
not make it a new whole-surface test run. The older dated fixtures retain their
specific contracts and limits.

R6H subsequently verifies generation/rename in its actual drawer test host.
Next select a bounded real consumer workflow for persistent asset/Inspector/window
authoring gaps, or explicitly defer those host gates
while continuing another module's review. Do not add accessor-only tests to raise
counts. Native commit/fallback fault injection, process termination, power-loss
and target-device durability require their own justified checkpoints. A source,
signature, consumer or host change invalidates the affected mapping; re-inventory
only that boundary before claiming freshness. Project-wide R6 and R5 CI remain
open. Optional IAP verification policy is unchanged.


## R6H — Save Key generator and drawer interaction (2026-10-05)

Classification: verified generator contracts and production drawer dispatch in a
bounded EditorWindow test host. Public signatures and production code are unchanged;
Save remains Evidence Mapping. R6G's 88-entry identity remains valid; J/K evidence
labels above now point to this slice rather than their earlier helper-only gaps.

SaveKeyGeneratorTests adds 12 cases for normalization, stable valid output,
Unicode, unusable names and culture independence. Three Unity coroutine tests in
SaveKeyPropertyDrawerTests use EditorGUI.PropertyField and the real attributed
drawer on transient ScriptableObjects. Mouse/key events establish Generate,
rename draft isolation, invalid Save rejection, Cancel, valid Save and Undo/Redo.
Multi-target empty/mixed values reject Generate/Rename without altering either
object. Shared EditorUi geometry locates action rectangles; private drawer state
is read for coordinates and observations, not assigned to bypass interaction.
The test assembly adds only an EditorUi dependency. No permanent test window,
production asset or extra test assembly is introduced.

The first run passed 220/222: two fixture assertions assumed the requested Undo
record label survived SerializedObject.ApplyModifiedProperties. Unity reports
`Modified Key in <object name>` instead; both tests stopped before performing
Undo. The fixture now isolates its Undo group and guards the actual serialized
property label before Undo. Value restoration assertions remain unchanged.
No production repair or weakened value assertion was required.

Final request `1dda109dd6cb4089b0ad162fc8dd3c00`, source hash
`292bd68a99ff6094642737595e0898370a3bd0f31e43e29c6274950e37530852`,
passes **222/222**, zero compiler diagnostics, failed/skipped/inconclusive cases.
Exact NUnit/current-source identity and automation marker cleanup are verified.
The test assembly compiles. Authoring has zero errors/warnings; 2,100 asset GUIDs
are unique. Window/objects are cleaned up, Selection/focus restored and Undo
cleanup targets only test-owned objects; no global Undo clearing is used.

Boundaries: Inspector-host interaction, persistent asset creation/reload, actual
Play Mode busy transitions, caret/selection visual acceptance, complete key
migration semantics and device/native durability remain unverified. A concurrent
change was observed in an already-dirty External Dependency Manager project
settings file during the run; it was preserved without attribution or rollback.
It is outside this slice's authored changes and cannot be claimed unchanged.
Revalidate J/K if generator normalization, drawer dispatch/state, shared geometry,
serialized application, Undo behavior or the Editor host changes.


## R6I — Persisted Save Key in the RemoteConfig consumer (2026-10-05)

Classification: verified project persistent-asset integration, bounded to
RemoteConfigConfig.cacheKey and its public CacheKey/Validate consumer. Save and
RemoteConfig remain Evidence Mapping. Production sources and public signatures
are unchanged; the Save 88-entry inventory stays valid.

RemoteConfigSaveKeyAssetTests adds four cases: generated key persistence (including
stable key after changing the asset object's display name), renamed key persistence,
and persisted states after Undo and Redo. The fixture uses the production
SaveKeyGenerator and EditorUiProperty.ApplyStringToTargets path against a real
RemoteConfigConfig asset. It saves only that asset with SaveAssetIfDirty, clears
only its own Undo records after history assertions, unloads the object, forces a
synchronous reimport and checks the reloaded serialized field, public CacheKey,
Validate result and unchanged asset GUID. It does not substitute a transient
in-memory object for the disk roundtrip.

The exact disposable SaveKeyWorkflowProbe.asset and its meta live under the
RemoteConfig test folder only during the run. Setup refuses occupied paths,
teardown tracks ownership/GUID and deletes only the owned asset. Final filesystem
checks confirm both paths absent. No global SaveAssets, global Undo clearing,
production asset modifications, Selection/focus changes or Play Mode transitions
are performed by this new fixture. Dependencies on Save.Editor and EditorUi are
added only to the existing RemoteConfig test assembly.

Final request `3e62eaec2f8d4df183ffd508e3ea38e1`, source hash
`349ced9b22c22b421c170963da166de30df742b82684fe03b62e9c05cefdc1e1`,
passes **183/183** across Save and RemoteConfig fixtures, with zero compiler
errors/warnings, failures, skips or inconclusive results. RemoteConfig.Tests
compiles; exact source/NUnit identity and automation cleanup are verified.
This is a different focused group from R6H's 222 cases, not a regression in count
or a new claim that every PlayerProgress/Game fixture was rerun.

Evidence limits: R6H owns drawer input in its test host; R6I owns disk persistence
through the real consumer field/shared mutation path. Neither establishes native
Inspector clicks on a persisted asset, asset-file renaming, application restart,
live Play Mode guards, migration of existing stored saves to a renamed key,
SaveConfig-specific Inspector authoring or provider/device behavior. Revalidate
if the consumer field, serialized application, Undo, asset import/storage or
normalization rules change. No production defect was found in these cases.


## R6J — RemoteConfig notification recovery after output failure (2026-10-05)

Classification: verified project contract behavior. Topics: RemoteConfig, Changed,
output application, retry and session overrides. Scope: RemoteConfigService and
its existing shared commit path. Claim state: verified; confidence: high for the
controlled service workflow, with no live provider, UI or device claim.

Current remains committed before runtime output application, preserving cache and
snapshot semantics. Previously a failed applier left Current updated but emitted
no Changed event; a successful identical retry compared against Current and lost
the notification permanently. The service now compares values against the last
notified snapshot, initialized to defaults, and advances that baseline only after
successful output application and before dispatch. Failures stay observable;
repeated unchanged success does not notify again. Returning to the prior notified
values after an unannounced failed change produces no spurious change event.
No public signature, subscriber-exception policy or persistence policy changed.

Five new regression cases cover one/repeated apply failures followed by refresh
recovery, override set/clear recovery, ordering after output application, duplicate
suppression and return to previously notified values. The original source probe
changed from zero notifications after successful retry to one. Final Unity request
`e01abeabf2224220803aafa454ad2f2a`, source hash
`d85090ce96b4402e6a76e04d5a4aa93c30c3dd58bfafa9281568f2c8b7077d2d`,
passes **188/188** Save and RemoteConfig cases, including 16 service cases.
Compiler errors/warnings, failed, skipped and inconclusive counts are zero.
Ten affected/downstream assemblies compile. Current-source/NUnit identity and
request/fixture cleanup are verified. Authoring passes with one pre-existing
multiple-top-level-types warning in the legacy service test file. All 4,118
outside-scope files retain their baseline hashes; 2,101 asset GUIDs are unique.

Verification date: 2026-10-05. Freshness basis: current production/test source hash,
controlled before/after probe and exact-source NUnit output. Invalidate this
conclusion if commit serialization, output application, notification comparison,
override composition or dispatch ownership changes. Provider SDK integration,
player-facing output consumers, shutdown races and subscriber exceptions are not
newly verified by these cases. Save/RemoteConfig remain Evidence Mapping, and
project-wide R6 and R5 remain open.


## R6K — RemoteConfig cancellation and cache boundaries (2026-10-05)

Classification: verified project service-contract evidence. Topics: cancellation,
refresh serialization, cache persistence and disposal. Scope: existing
RemoteConfigService, exercised through nine added cases in its owning fixture.
Claim state: verified; confidence: high within the controlled service host.

Verified outcomes: pre-canceled refresh does not access dependencies; cancellation
of a waiting refresh preserves the active owner and permits later refresh;
a provider returning after cancellation cannot save, apply or notify; caller
cancellation immediately after successful cache persistence still completes
commit/output application and a fresh service reads the same values. A failed
cache write accompanied by cancellation leaves defaults and no persisted data.
Without cancellation, cache write failure leaves remote values usable and reports
LastError; a subsequent successful refresh clears the error and persists values
without duplicate Changed notification. Repeated disposal is harmless and later
refresh, set-override and clear-override calls reject mutation.

The tests use controlled completion gates and in-memory storage; a five-second
cancellation deadline guards against a hung test, rather than scheduling the
scenario by sleep. Independent service readers verify storage outcomes. No runtime
source, public signature, provider SDK or production asset changed.

Validation: affected RemoteConfig.Tests assembly compiles; Unity request
`73ffe92c67b946e69fd1ff2eb72392a3`, exact test-source hash
`6c2ea7e7978ba45c2c282407141c091bec508f85340fe5b32d908cec2ab8fb52`, passes **197/197**
Save/RemoteConfig cases, including 25 service cases. Compiler errors/warnings,
failures, skips and inconclusive counts are zero. NUnit identity, automation and
fixture cleanup pass. All 4,119 outside-scope files retain their baseline
hashes, including runtime source; 2,101 asset GUIDs are unique. Authoring
passes with the existing multiple-top-level-types warning in the legacy fixture.

Verified at 2026-10-05; freshness basis: exact test-source NUnit identity and
unchanged runtime-source hashes. Revalidate if refresh serialization, cancellation,
cache commit/apply ordering, disposal or override guards change. These tests do
not establish real filesystem durability, process interruption, provider SDK
cancellation or device lifecycle. No new production defect was found in the
covered cases. Save/RemoteConfig remain Evidence Mapping; project-wide R6/R5
remain open.


## R6L — RemoteConfig output error recovery through overrides (2026-10-05)

Classification: verified project service-contract behavior. Topics: RemoteConfig,
LastError, overrides, provider/cache diagnostics and output recovery. Scope:
RemoteConfigService shared commit path. Claim state: verified; confidence: high
for controlled service behavior, not native UI or provider/device integration.

The original source probe reproduced a successful override retry with applied
value 10 and one Changed notification, but LastError still reporting output
failure. Overrides had passed LastError back into the commit as its source error.
A separate private base-snapshot error now retains provider/cache diagnostics;
override commits reuse that diagnostic instead of recycling an output failure.
A failed applier still exposes its failure; successful reapplication restores
the base diagnostic or null. A later successful refresh clears resolved source
errors. No public signature, persistence, notification, cancellation or disposal
policy changed.

Six new cases cover refresh-output failure recovered through set/clear override,
and preserved provider/cache errors across both override operations, followed by
source recovery. Two existing set/clear cases now assert repeated failure remains
visible and repeated successful retry has no stale LastError. The probe now
reports the same applied value and notification count with no error.

Ten affected/downstream assemblies compile. Unity request `4e8eb137932449d29a67fbabbaf004b7`,
current production/test source hash
`950fa5671fc3b090db14bc2d243ab7b9309c78817e5bdaf4088549ec06615d67`, passes **203/203**
Save/RemoteConfig cases, including 31 service cases. Compiler errors/warnings,
failures, skips and inconclusive counts are zero. Exact-source NUnit and automation
and fixture cleanup are verified. All 4,118 outside-scope files retain their
baseline hashes; 2,101 asset GUIDs are unique. Authoring passes with the
pre-existing multiple-top-level-types warning in the legacy test fixture.

Verification date: 2026-10-05. Freshness basis: exact-source NUnit identity and
before/after source probe. Invalidate if base diagnostic ownership, override
serialization, commit/application ordering or error publication changes.
Runtime Debug reads LastError, but physical UI interaction was not tested.
Provider SDK/device behavior and subscriber exception policy remain separate
boundaries. Save/RemoteConfig remain Evidence Mapping; project-wide R6/R5 remain
open.


## R6M — Cloud confirmation through the real application route (2026-10-05)

Classification: verified project Play Mode integration. Topics: player progress,
cloud restore consent, Init route, settings, session ownership and scene lifecycle.
Scope: the extended ApplicationStartupFlowTests startup scenario. Claim state:
verified; confidence: high for the controlled-cloud/application-route boundary.

The existing startup UnityTest now installs a transient PlayerCloudConfig and test
cloud through PlayerAccountInstaller before Persistent services are constructed.
The real PlayerCloudRuntime, GamePlayerCloudProgressService, shared progress and
settings services, and IApplicationRouteRestart participate. Authentication and
cloud transport are controlled test adapters; no real login or UGS write occurs.
No runtime API, production scene, prefab or configuration asset changed.

After the previous local-load scenarios, the test enters Gameplay and supplies a
cloud candidate with distinct language/audio settings, mission sequence 12 and
reward balance 250. CheckAsync leaves the original session/language/data in place
and exposes AwaitingLoad. ConfirmLoadAsync then exercises the real reload owner,
replaces the session with the player profile, returns through configured
InitialRoute, unloads Gameplay and restores the expected settings and game values.
Shared progress/settings/scene services retain their identities. The old session
rejects BeginEdit and its old draft cannot commit through the shared owner. Cloud
state is Ready/save-capable, with no upload during restore. Existing startup,
local-load, transition, shutdown and scene-unload assertions remain in place.

Validation: UnityArchitect.Game.Tests compiles. Exact startup request
`41b5e305281c430889f322491c3fa200` at source hash
`7aac675acf733fccf4380c89378d7538cc8492e6d30a310e1e9977b7b0a42899`
passes **1/1**, zero compiler errors/warnings, failures, skipped or inconclusive.
This is an Edit Mode UnityTest which explicitly enters and exits Play Mode;
the bridge's EditMode label does not mean scene behavior was mocked. Exact NUnit
identity and cleared automation markers are verified. Test teardown shuts down
application services, destroys transient configs and restores playModeStartScene;
existing runner-scene and SessionState restoration assertions pass. The fixture's
unique isolated save directory remains as evidence under its established policy.
All 4,119 outside-scope files retain baseline hashes; 2,101 asset GUIDs are unique.

Verified at 2026-10-05. Freshness basis: current test source, successful production
composition/route assertions and unchanged outside-scope runtime hashes. Invalidate
if account composition, progress reload ownership, settings synchronization,
route restart, scene lifetime or fixture isolation changes. This closes the gap
between controlled cloud confirmation and real route reload for these data types.
It does not establish physical UI interaction, SDK authentication/transport,
OS-process restart, all registered data types, faulted real scene transitions,
or target-device behavior. Those remain separate gates; R5/R6 remain open.


## R6N — Account popup cloud controls through EventSystem (2026-10-05)

Classification: verified project Play Mode UI integration. Topics: account popup,
cloud consent, manual save, route restart, pointer dispatch and test readiness.
Scope: extended isolated ApplicationStartupFlowTests startup scenario. Claim state:
verified; confidence: high for the rendered Editor Play Mode host with controlled
cloud/authentication; physical touch and real SDK transport remain unverified.

The scenario opens Settings and Account through the production Button controls,
then requests cloud load, chooses Later, requests again, confirms, reopens Account
and manually saves an edited mission checkpoint. Each click is dispatched in the
PlayerLoop after EventSystem raycast verifies the top hit belongs to the target;
it does not invoke Button.onClick or presenter events directly. Test scrolling
positions controls within the viewport, so this is not a drag/scroll-gesture claim.
The production presenter, view, cloud runtime and real route owner are composed.

Assertions verify signed-in provider choices are hidden, load confirmation blocks
save, Later preserves local checkpoint/session with no upload, same-account import
advances revision and matches the cloud snapshot, and the old popup leaves the
active route. Reopened controls hide confirmation and enable save. An edited
mission checkpoint is uploaded exactly once with durable acknowledgement; a later
unchanged save sends no additional upload. Existing R6M data and route assertions,
startup/local-load and shutdown assertions remain part of the single scenario.

Initial failures exposed two fixture assumptions, not a confirmed production bug:
a popup can be active while its opening transition still disables input, and
same-account cloud import reuses the session object while advancing revision.
The test now waits for actual interactability and verifies import revision,
snapshot identity and restored UI state rather than requiring a new object.
The intermediate timeout/identity assertion are superseded only for this corrected
scenario. No runtime behavior was changed to satisfy the test.

Validation: Game.Tests compiles; final request
`90f393ee9f1041a18219c0e54718fad8`, exact test-source hash
`b0d3f7ef61f27991ee73193dec53618e0ee95f8d58ed61f04ec130d1e6ed90ae`,
passes **1/1**, zero compiler errors/warnings, failed/skipped/inconclusive results.
This Edit Mode UnityTest explicitly enters/exits Play Mode. Exact NUnit/source
identity, automation marker cleanup and fixture restoration pass. The unique
isolated save directory is retained under the existing fixture evidence policy.
All 4,119 outside-scope files retain baseline hashes; 2,101 asset GUIDs are unique.
Authoring, architecture Doctor, governance and diff hygiene pass.

Verified at 2026-10-05; freshness basis: exact-source host result and unchanged
runtime/prefab/config hashes. Invalidate if popup/presenter binding, serialized
controls, action semantics, UI navigation, route restart, import ownership or
fixture isolation changes. This does not verify interactive provider login,
physical pointer/touch delivery, device layout, real UGS/store services, process
restart, or performance. R5/R6 remain open; no module completion is claimed.


### PlayerProgress unsubmitted upload recovery — Evidence Mapping (2026-10-05)

Classification: verified project contract/lifecycle and controlled Game integration.
Topics: upload capability, cancellation, cleanup persistence and recovery. Scope:
R6O; claim state: verified; confidence: high for local controlled behavior.

Added public members in UnityArchitect.Systems.PlayerProgress:

- PlayerProgressLocalSession.TryCancelUnsubmittedUploadAsync(
  PlayerProgressUploadSubmission, CancellationToken): live ownership validation,
  atomic send/revoke exclusion, false for acquired sends, cancellation, persistence
  failure/local retry, preservation of newer checkpoints/cloud baseline, and rejection
  of null/foreign/restored/completed/closed ownership. Nine new journal cases cover
  these paths, including observed-but-unsettled acquired uploads.
- PlayerProgressSession.TryCancelUnsubmittedUploadAsync(
  PlayerProgressUploadSubmission, CancellationToken): existing owner gate forwards
  the same operation. Three new cases preserve dirty or durable gameplay across
  cleanup/close/reopen and reject a closed owner.
- PlayerProgressUploadSubmission.TryAcquireSend: unchanged public signature;
  additional race and delayed-acquisition evidence ensures canceled capabilities
  never grant a send. Revocation remains internal and cannot be reconstructed from
  persisted journal fields.

GamePlayerCloudProgressService is the consuming proof: pre-send rejection/exception
and cancellation release safe pending state; persistence failures retain retryable
Recovery without resubmission; acquired uncertain writes remain blocked. The Game
fixtures add eight cases including primary/secondary sanitized diagnostics. Existing
account presenter/service and auto-save cases remain passing. No provider-specific
branch or new backend is required for this strictly local capability proof.

Evidence: six assemblies compile; final Unity request `95808b0b3d3e4de38921049f7b35845a`,
source hash `80088dc88b3767b278b136562e8e38713a3599bdad3fce1b84b7b9027e985a4f`, **258/258** passing
with zero compiler diagnostics and no failed/skipped/inconclusive tests. NUnit:
`Library/UnityArchitect/Automation/TestResults/95808b0b3d3e4de38921049f7b35845a.xml`.
Verified at 2026-10-05; freshness basis: exact-source host result. Invalidate after
ownership, persistence, Game recovery or dependent fixture changes. Keep Evidence
Mapping: restored/possibly-sent reconciliation, initial preparation without a returned
submission, real SDK/UI/device behavior and OS-kill outcomes are excluded. Module
completion and .NET API scanner freshness are not claimed by this slice.

## PlayerProgress — R6P conditional update proof evidence (2026-10-05)

Classification: project fact. Topics: public API, conditional-update recovery,
provider capability and local persistence. Scope: R6P; claim state: verified;
confidence: high within controlled integration.

- IPlayerProgressConditionalUpdateRecoveryOperation.TryVerifyConditionalUpdate:
  optional synchronous certification on its own current completed captured read.
  UnityCloudSaveProgressSession is the adapter consumer: exact operation/profile/
  candidate/snapshot/hash, changed lock and parent; reject create, same-lock, wrong
  operation/hash/parent/selections, partial, stale, canceled and foreign observations.
  Closed operations cannot certify. Verification does not send a write.
- PlayerProgressConditionalUpdateProof constructor and OperationId, ExpectedReference,
  ObservedReference getters: structural checks reject invalid operation ID, null refs,
  mismatched candidate, unchanged snapshot or lock. Trusted adapters own semantic
  certification; public construction alone does not establish remote truth.
- PlayerProgressLocalSession.ReconcileConditionalUploadAsync: pending operation and
  base matching, prepared/create rejection, null/canceled/repeated/closed handling,
  persistence failure/retry, cancellation at commit, reopened journal and preservation
  of newer checkpoints. Historical proof grants no new send capability.
- PlayerProgressSession.ReconcileConditionalUploadAsync: forwards under the existing
  owner gate; tests preserve both dirty runtime data and newer durable checkpoints.

GamePlayerCloudProgressService consumes the optional capability without a concrete
provider branch. Integration covers lost completion, restored journal, unsupported
provider, unknown creation, insufficient evidence, canceled or stale account reads,
local persistence retry, delayed stale conditional writes, diagnostics and Check UI.
No existing public signature or serialized schema was changed.

Six affected assemblies compile. Final Unity request `8dc45d2dd2f34088a1363defe39b7745` passes
**331/331** Edit Mode cases with zero compiler errors/warnings, failed, skipped or
inconclusive tests. Exact source hash: `cab6892695fef19a63f7fe45759b32a8e1d177f6c8cd243bfae58d58e70c6d20`.
NUnit: `Library/UnityArchitect/Automation/TestResults/8dc45d2dd2f34088a1363defe39b7745.xml`.

Freshness basis: current-source controlled Unity host evidence; verified at
2026-10-05. Invalidate after contract, ownership, persistence, provider lock semantics
or dependent fixture changes. Status remains Evidence Mapping. Unknown initial
creation, real provider delivery, physical UI/device behavior and OS-kill outcomes
are excluded. Full module completion and .NET API scanner freshness are not claimed.

## PlayerProgress — R6Q live preparation cancellation (2026-10-05)

Classification: project fact. Topics: public API, upload preparation, ownership,
cancellation and recovery. Scope: R6Q; claim state: verified; confidence: high for
controlled local integration.

- PlayerProgressLocalSession.CancelPreparedUploadAsync(PlayerProgressPendingUpload,
  CancellationToken): accepts only the exact live Prepared object; serializes with
  begin; commits cleanup before releasing ownership; preserves newer checkpoint
  and baseline. Eight cases cover retry, both competing gate orders, pre-entry and
  commit-time cancellation, null/foreign/restored/closed ownership and repeated use.
  Winning begin keeps its send capability; winning cancel prevents later begin.
- PlayerProgressSession.CancelPreparedUploadAsync: forwards under its owner gate.
  Two cases preserve dirty/durable gameplay, revision and previous cloud reference
  through cleanup and reopen.

GamePlayerCloudProgressService is the consuming proof. Four new workflow cases cover
initial/update failed begin, caller cancellation, failed cleanup/local retry, blocked
account changes, newer local data and subsequent fresh check/user save. A diagnostic
case confirms primary begin error, secondary cleanup stage and retry clearing status.
No send occurs during failure recovery. Existing APIs/schema/identifiers remain
compatible.

Six affected assemblies compile. Final Unity request `20f87a2ecff242e19283b6a9b7b77bb1` passes
**346/346** Edit Mode cases with zero compiler errors/warnings, failed, skipped or
inconclusive tests. Exact source hash: `c1f8f1aeec7a9884dfdbf2d7e122ca23a90edb6319ec9b23f6e6588a3ce553ad`.
NUnit: `Library/UnityArchitect/Automation/TestResults/20f87a2ecff242e19283b6a9b7b77bb1.xml`.

Verified at 2026-10-05; freshness basis: exact-source controlled Unity host result.
Invalidate after ownership, persistence, cancellation, coordinator or fixture changes.
Status remains Evidence Mapping. Restored Prepared recovery, unknown initial create,
real provider/physical UI/device/OS-kill evidence and full module completion are not
claimed. This slice does not refresh the .NET public API scanner inventory.

## PlayerProgress — R6R real-provider consumer acceptance (2026-10-05)

Classification: project fact. Topics: API consumer evidence, real Unity Cloud Save,
full snapshots, consent and profile restoration. Scope: existing sandbox A/B,
production Game coordinator/cloud adapter and isolated local contexts. Claim state:
verified; confidence: high for executed scenarios. No public API was added/changed.

Production UnityCloudSaveProgressSession captured read/write operations now have
real-provider consumer evidence for initial creation, conditional update, discovery,
read-back, drain/close and SDK A/B restore/isolation. Game coordinator Save, initial
save, Check, Defer, RequestLoad and ConfirmLoad participate. Settings capture and
registered section payload/schema restoration pass after isolated local removal;
unchanged saves do not change cloud write locks. Local selected-profile restart
retains the accepted baseline without an extra prompt. Existing data restore/profile
switch tests and real Settings/EventSystem/Init test pass as separate evidence.

Real sandbox test: `d5571a3dc0554b88832db0b7f25afa93`, **1/1**, source hash
`a84e55fb3219c210b4b377c4551b1229675f6fbc00971c9ed5cfa3c30b50932a`.
Local/application group: `ac8559d343b541eeb8801e2ad35ac3bf`, **22/22**, source hash
`4e2c9d9709126c189c2e8899ff2bd7a306569e2eacf52a247a05d6688413df76`.
Both requests report zero compiler errors/warnings, failed/skipped/inconclusive tests;
exact-source and NUnit identities are verified. Six affected/dependent assemblies
compile. The external test and the application startup test explicitly enter and
exit Play Mode even though the Test Runner request uses its EditMode fixture host.

Authentication-to-Game identity and route callbacks are test bridges in the external
fixture; real provider login UI, combined real-cloud route/UI, Clear All button input,
actual second device, network-loss injection, OS-kill and performance are not proved.
The retained candidate prevents an unchanged repeat create probe. Ordinary API
coverage remains Evidence Mapping; this closes bounded core save/load acceptance,
not the entire module, all public APIs or .NET scanner freshness.

Verified at 2026-10-05. Freshness basis: exact-source NUnit and real sandbox calls.
Invalidate after adapter/provider, snapshot registry/serializer, account/profile,
coordinator, settings or route/UI changes.

## G2 Pooling bounded verification — 2026-10-06

Classification: verified local contract/Unity-host slice, not whole-module closure.
Scope: public Pooling composition, controlled Resource/dispatcher with real Unity
GameObjects, and the existing Bootstrap composition/shutdown fixture. No runtime,
public API, config, scene, prefab, package or data changes were made.

- ObjectPoolTests resolves IObjectPoolFactory through PoolingModule: preload
  rollback, callback/cleanup failures, independent consumers, foreign/duplicate
  returns, retained versus active capacity, clear continuation, late return after
  disposal and invalid factory/capacity rejection.
- UnityGameObjectPoolServiceTests resolves public scene composition: initialization,
  active/inactive/fast-path rent, parenting and retention, ownership rejection,
  policy conflict, partial preload, first-create failure/retry, cancellation before
  creation commit and during reuse, external destruction, release-fault continuation,
  shutdown while creation is pending, repeated shutdown and owned-root disposal.
- Existing BootstrapComposition_WhenBuilt_StopsRoutesBeforeSceneAndPool verifies
  actual application composition, shutdown ordering, pool-root cleanup and host
  preservation in its preview-scene host. It uses its existing private diagnostic
  inspection; the new module tests use public registration/contracts only.

| Contract group | Evidence |
| --- | --- |
| PoolingModule.ConfigureServices; IObjectPoolFactory.Create | ObjectPoolTests public composition and two independent consumers |
| IObjectPool counts/Rent/Return/Clear; IDisposable lifecycle | Domain observable ownership, callback/cleanup and late-return scenarios |
| AddSceneScopedUnityGameObjectPooling; underlying registration; ISceneServiceLifetime | Unity setup, initialization, pending-creation shutdown and repeated shutdown |
| PreloadAsync; RentAsync; RentInactiveAsync; TryRent; TryReturn | Capacity/policy, real GameObject activation/parenting, creation and reuse cancellation |
| ReturnAsync; ClearInactiveAsync; ReleaseAllAsync; counts | Return/external destruction, clear, overflow and aggregate-release scenarios |
| Application composition/shutdown integration | Existing Bootstrap composition/shutdown fixture |

The mappings are bounded to exercised signatures/conditions; they do not assert
all overloads, options, busy-state races, constructor/registration failures or every
worker-thread path are covered. Pooling remains Inventory Pending until its full
owned surface and remaining evidence are reconciled. Capacity defaults 100/32 remain
compatible overrideable API defaults; actual Game consumers supply configured values.
No additional runtime/API or Editor/Debug surface is justified by this result.

Unity request `ec625de1c3834430908847e709a596fe` passed **24/24**, no failed/skipped/inconclusive tests,
zero compiler errors/warnings; required Pooling/Game test assemblies were discovered.
Source hash: `8ce1f3875f308633328bc4f51432e052c6c9c329c4f19822a6d9b40d296d00bb`. Exact NUnit XML:
`Library/UnityArchitect/Automation/TestResults/ec625de1c3834430908847e709a596fe.xml`. The two runtime Pooling assemblies and the new test assembly
compiled before import with no diagnostics. Normal Unity Test Runner owns the
Edit Mode host and coroutine lifecycle; this is not a device or Play Mode claim.

Remaining boundaries: full member-level reconciliation, additional justified
busy-state/worker-thread contracts, real Addressables fault behavior and target-device
allocation/frame measurements. Do not rerun this unchanged slice or reopen accepted
save/load merely to increase test counts. Continue G2 with Threading/Scheduling/Time.

Freshness: source-bound exact NUnit/bridge identity, dated 2026-10-06 local time;
invalidate affected evidence after Pooling contracts/implementation, Resource or
lifecycle composition changes. Final hygiene and preservation checks are recorded
in the task evidence pack; no commit/push or external/cloud write was performed.

## G2 Threading/Scheduling/Time bounded verification — 2026-10-06

Classification: verified bounded local contract/Unity-host slice. No runtime,
public API, scene, prefab, configuration, package or player-data changes. Each
fixture resolves the actual implementation through public module composition;
no reflection or friend assembly is used. Existing Game/Play Mode results retain
their original source/host boundaries and were not rerun in this slice.

| Module | Verified contracts and host | Explicit remaining boundaries |
| --- | --- | --- |
| Threading | Public options/module; immediate action/function success/failure; TryPost/Post capacity and post-dispose rejection; pre-cancel action/function; worker-to-main-thread result; FIFO/fault containment; operation budget observed across real UniTask Editor updates; cancellation removes queued capacity; pending invokes fault at disposal; dropped posts and repeated teardown. | Cooperative wall-time budget/device worst-frame behavior; all remaining constructor/registration and race permutations; Player-build/background behavior. |
| Scheduling | Public options/module and injected lifecycle/log/clock; invalid input rejection; scaled/unscaled pause; one-shot/handle state; repeat coalescing and cancellation; callback budget/fairness; CancelTask/Continue failure policies; cancellation of already collected due work; disposal during callback invalidates remaining due work and removes listener. | Actual device delta/pause/resume and performance; additional thread/cancellation permutations and full owned API mapping. |
| Time | Public TimeModule IClock and UnityTimeModule IGameClock; wall/Unix observations and monotonic samples; multiple pause owners/desired scale; preserved external zero and observed external positive scale; unchanged notification suppression and failing-subscriber isolation; invalid scale/worker mutation rejection; frame-value observations; fixed-step preservation; repeated cleanup and conditional entry-scale restoration. | OS clock corrections/background-suspend semantics, target-device timing/performance, and remaining full member/registration permutations. |

Current supported Scheduling modes are only Scaled/Unscaled and require Unity
updates. Earlier realtime wording is classified as unsupported here, not a reason
to add a speculative scheduler API. Clock/backend features own offline deadlines.
Queue and callback limits are immutable options; the scoped Game scheduler uses
its canonical default constant. No new Editor/Debug surface is justified.

Unity normal Test Runner request `d449da453ac94f33b7ac342646ccf7d4` passed **34/34** with no failed,
skipped or inconclusive tests; zero compiler errors/warnings; all three requested
module test assemblies discovered. Split: Threading 13, Scheduling
8, Time 13. Source hash: `9a43fb0355c56c5c1ba455ffe3c0bbd79aeeb40ef4ba535d92d0bcc73e45b0bf`. Exact NUnit result:
`Library/UnityArchitect/Automation/TestResults/d449da453ac94f33b7ac342646ccf7d4.xml`. Six existing domain/platform assemblies plus three new test
assemblies compile without diagnostics before Unity import.

The dispatcher uses the actual Editor UniTask pump and real worker tasks with
bounded coroutine waits; no Unity main-thread synchronous wait is introduced.
Scheduler time is deliberately controlled, not physical frames. Time tests touch
real Unity time globals and restore original scale/fixedDeltaTime in finally;
owned lifecycle and Editor update subscriptions are released. No Play Mode scene,
provider/account/cloud or device operation ran.

Formal Threading/Scheduling/Time status remains Inventory Pending until complete
owned API inventory/evidence reconciliation; this result closes only the finite
contracts listed above. No runtime failure was reproduced. Do not inflate evidence
with unchanged reruns or trivial accessor tests. G2 next: Events/Lifecycle, then
Core/Bootstrap/Resource/Scene integration. G3-G7 retain the whole-project plan.

Freshness: current-source NUnit and bridge identity; verified 2026-10-06 local time.
Invalidate only affected evidence after contract, implementation, lifecycle,
UniTask/Unity host or composition changes. Final source/authoring/GUID/governance,
architecture and preservation results are retained in the task evidence pack.

## G2 Events/Lifecycle bounded verification — 2026-10-06

Classification: verified bounded contract and supported-host slice. No runtime,
public API, Game, scene asset, prefab, configuration, provider or player-data edits.
Current-source normal Unity Test Runner request `6496b87744e84699a9357672f99120bb` passes **26/26**:
22 Events Editor cases, three Lifecycle Editor composition cases and one Lifecycle
UnityTest spanning 15 synchronous host scenarios in one isolated Play Mode session.
No failed/skipped/inconclusive tests; zero compiler errors/warnings. Source hash:
`363cccb137e19147d103f64a32192906c14517b1eabfde3164aa4eaea5b725b3`. Exact XML: `Library/UnityArchitect/Automation/TestResults/6496b87744e84699a9357672f99120bb.xml`.
Five affected platform/Editor/test assemblies compile with zero diagnostics.

Events adds only nested Raise ordering and committed-variable state after a
subscriber exception, including remaining callback delivery. Existing priority,
disposable ownership, session reset, references and Editor type-discovery/helper
coverage passes. Raise is synchronous on the calling thread; no automatic Unity
main-thread dispatch is promised. Asset creation guards/Undo/serialization were
inspected; GUI dialog and Undo interaction are not established by helper tests.

Lifecycle resolves its real implementation through public module/DI composition;
no reflection or friend assembly is introduced. Validation context has no driver,
main-thread rejection does not attach a driver, and explicitly resolving composition
validators eagerly creates one runtime driver. Core ApplicationBuilder.Build alone
does not execute validators: Unity bootstrap owns that resolution.

The supported Play Mode host gate observes duplicate owner rejection with the old
owner intact; all seven event families isolating/logging callback failures;
focus/pause/quitting state committed before callbacks and unchanged signals
suppressed; add/remove snapshot semantics and last-matching delegate removal;
nested dispatch order; disposal during dispatch allowing the current snapshot to
finish while disconnecting future callbacks; repeat service disposal; disconnected
driver reuse without old low-memory callbacks; and actual host destruction disposing
the service before application shutdown. These are 15 scenarios within one test,
not 15 separately discovered NUnit cases. Callback delivery is controlled through
Unity SendMessage; it is not natural PlayerLoop timing or OS-event evidence.

The fixture checks clean loaded scenes before changing state, uses an empty test
scene, and restores its entry scene setup/returns to Edit Mode in UnityTearDown.
Its Editor composition hosts live in preview scenes and release those scenes.
The Unity Test Runner owns outer user-scene restoration, including failure/cancel
cleanup. The accepted host test asserts restoration and Edit Mode return; clean
runner completion adds the outer pipeline evidence. No scene asset is saved by
the fixture and Game bootstrap is not started by its isolated scene.

Earlier harness requests `d4c3368ebd904338bf100beafe57a887` and
`9b0d37d294c54c06bcfbcffcec51ac41` are superseded, not passing gates. The first
mis-assumed Build-time validation and unsupported Edit Mode callback dispatch;
the second exposed that JsonUtility does not preserve SceneSetup properties.
The final fixture explicitly serializes scene fields and handles the runner's
untitled scene setup. Both were harness failures, not demonstrated runtime defects.
The intermediate 25-case Editor pass retains its narrower historical identity.

No new Editor/debug surface is justified. Public priority/description/owner
composition and concrete runtime asset discovery remain extension boundaries.
Technical generation/version values and Unity callback names are implementation
identities; this bounded review found no demonstrated product-policy hardcode.
Short adoption path: create typed Events assets and own/dispose subscriptions;
compose Lifecycle with its declared Logging/Threading dependencies and one host,
then consume IUnityLifecycle with owned teardown.

This finite Events/Lifecycle verification slice is closed. Formal full-module
statuses remain unchanged until complete public API inventory/evidence reconciliation.
Existing Events listener PlayMode workflows, physical OS focus/pause/low-memory/quit,
Editor dialog/Undo interaction and target-device performance remain separate QA
boundaries. No provider/cloud/device operation occurred. G2 next: Core/Bootstrap,
Resource and Scene ownership/composition review; G3-G7 retain the project plan.

Freshness: exact current-source NUnit identity, verified 2026-10-06 local time.
Invalidate only affected evidence after contract, lifecycle, host, Unity/Test
Framework or composition changes. Final authoring/source/GUID/governance,
architecture and unrelated-change preservation remain in the task evidence pack.

## Runtime QA lookup public API slice — 2026-10-06

Scope: provider-neutral Game composition, Unity Cloud Code read adapter and
shared platform snapshot decoder. Contracts: `IPlayerProgressQaLookupProvider`
ContextId/UnavailableReason/FetchAsync/CloseAsync;
`PlayerProgressCloudConfig.CreateQaLookupProvider` optional factory, Unity
override; `UnityPlayerProgressQaLookupConfig` ScriptName/IsConfigured/Validate;
`UnityCloudCodeProgressQaLookupProvider` constructor/context/fetch/draining close;
`UnityCloudSaveProgressSnapshotDecoder` constructor/Decode and immutable Entry.

Evidence owners: GamePlayerProgressQaLookupTests (invalid input, identity, late
reply, cancellation and shutdown); UnityCloudCodeProgressQaLookupProviderTests
(wire identity/status, own-caller invocation and invalidated reply);
UnityCloudSaveProgressSnapshotDecoderTests (complete sections/schema and atomic
rejection); PlayerProgressDebugPageProviderTests (alternate provider, explicit
choice, local copy and previous-profile restore through restart); cloud-config
tests (optional capability and routing validation); existing QA session and
ordinary Cloud Save session regressions. Gateway node tests prove authorization
before cross-player reads, complete pagination, bounded observations and no
partial result. Fresh execution results are recorded in the task evidence pack.

Claim boundary: these are local contract checks; deployment, actual sandbox
lookup and Android/iOS dialog interaction remain unverified. No full-module
completion or device-performance claim is made. Invalidate this slice after
protocol, cloud identity, provider lifecycle, composition or Init ownership
changes.

Fresh local evidence for this slice: 166/166 Edit Mode cases, token
`32377300042d4c89bbd146627ab9911a`, current-source hash
`f309c9f7b6edc06c7556ce9b0710efdbc6b328f184cdfc64f50e71e198edc823`,
zero compiler errors/warnings; eight gateway node cases passed. This execution
closes the named local contract gates only. Deployment and device gates remain
open.

Provider boundary clarification: the common lookup contract does not require
login, endpoint or transport. Providers own prerequisites, opaque invalidation
context, ID resolution and complete observation validation. The Unity Cloud
Code dependency is confined to its adapter/config. Existing serialized fields
and public method signatures are preserved. The generic lookup regression group
adds no-login/no-context consumers, pre-canceled request preservation, sanitized
provider failures and repeated shutdown with exactly one provider close.
The earlier 166-case result remains historical evidence; affected generic
lookup/dialog/QA fixtures are reverified on the corrected source below.

Provider-boundary review verification: 29/29 focused lookup, runtime-dialog
and QA session cases passed; 0 skipped/inconclusive and 0 compiler
errors/warnings. Token `21ee3ed1bc8248a897904ac205deda4b`; current-source hash
`5fc13d963229d6e7bf38bd77315a0617ff477dfdac9792ba5dcf86290ad37f4f`.
Four affected/downstream assemblies compiled. This supersedes the earlier
evidence for the changed generic lookup lifecycle; unchanged provider and
decoder checks retain their narrower historical evidence. Actual cloud/device
acceptance remains open.

## Lookup configuration assets — 2026-10-10

Scope: Game-owned cloud composition. Public surfaces:
PlayerProgressLookupConfig.Validate/CreateProvider;
UnityCloudCodeProgressLookupConfig.ScriptName/Validate/CreateProvider;
PlayerProgressCloudConfig.LookupProvider and its existing optional factory.
Assets contain serialized settings; each factory call creates an independent
runtime provider. Explicit references override legacy inline Unity settings.
Missing lookup preserves normal account/progress workflows.

Evidence owner: PlayerProgressCloudConfigTests covers serialized reference Undo,
another cloud/provider asset consumer, independent instances, legacy fallback,
explicit precedence, invalid/incompatible config and null factory rejection.
Existing lookup/dialog/QA fixtures own cancellation and local copy lifecycle.
Current-source verification passed 72/72 Unity Edit Mode tests, zero compiler
errors/warnings, plus sequential Game, Game.Editor and Game.Tests compilation.
Token: e9c48749bcd54d0cb88951e8dfe2987e. Bound Assets source hash:
8be67a2f1b9e55c30d687d7367118b2c3eb5f98b16eac99ab22f4b629e45720e.
Actual Inspector
drag gestures, deployed Cloud Code and Android/iOS interaction remain separate
unverified gates; this is not full-module completion.

## Editor lookup removal and Unity asset assignment — 2026-10-10

Removed the Game Editor lookup contract, registry, controller, Unity adapter and
dedicated tests. PlayerProgressManagerWindow retains configuration authoring and
its existing Open API. Runtime lookup, complete snapshot selection and QA
apply/exit through Init remain unchanged.

UnityCloudConfig now references UnityCloudCodeLookupConfig with editable
ScriptName PlayerProgressLookup, matching the repository gateway source.
This establishes local composition, not Cloud Code deployment or caller grants.

Sequential Game, Game.Editor and Game.Tests compilation passed. Unity Edit Mode
verification passed 92/92 tests, zero compiler errors/warnings, skipped or
inconclusive results. The Manager fixture verifies window rendering without the
Player ID field and the imported project asset reference; existing config,
runtime lookup, dialog and QA session fixtures cover their bounded contracts.
Request 5699599f90db40c384f68957165ca2ee binds Assets source hash
50b635ecc864ba844235378b7544f80bf23edc19ac4d0cff17a822c9a68a0740.
Deployed cloud access and device interaction remain unverified.

## Legacy inline Unity lookup removal — 2026-10-10

UnityPlayerProgressCloudConfig no longer serializes qaLookup or overrides the
lookup factory. Lookup Provider is the only routing selection; Script Name lives
in UnityCloudCodeLookupConfig. Removing the asset disables lookup with no legacy
fallback. Previously serialized inline values are ignored. The project asset
already references its concrete lookup config and its obsolete inline block was
removed. The existing standalone validation type remains for API compatibility.

Three affected assemblies compiled. Configuration and Manager Editor fixtures
passed 62/62 Unity tests with zero compiler errors/warnings. Coverage includes
absence of the serialized field, ignored old serialized data, assigned asset
composition and removal without fallback. Token bdafdea8008540be86fc0eb5e650f901,
Assets source hash 49a5beceae355518264b2e6c9ba16cb2279f84636322e95598af513fde18578e.
This supersedes earlier fallback statements; no cloud deployment was performed.

## Unity Cloud Code lookup setup Inspector — 2026-10-11

Game.Editor.UnityCloudCodeProgressLookupConfigEditor adds provider-owned setup
authoring; PlayerProgressCloudConfigEditor links to the assigned lookup Inspector.
Runtime public contracts are unchanged. The internal setup snapshot owns cloud
reference discovery, local validation, project/environment display and symmetric
Editor event cleanup. Rendering does not discover assets or contact the server.
Script Name remains serialized/Undo-aware and authoring respects the shared
Play Mode/import/compiler gate. External deployment and grants stay unverified.

UnityCloudCodeLookupSetupTests covers missing assignment/project/authentication,
invalid script names, multiple owner environments, reassigning owners, snapshot
reuse/invalidation/disposal, Undo and a real custom Inspector hosted in a test
window at 240/280/320/480/680/780 px without mutation. This is rendering/test-host
evidence, not manual focus/scrolling or browser/default-editor interaction proof.
The configuration and Manager fixtures were also rerun: 72/72 Unity Edit Mode
tests passed, zero compiler errors/warnings/skipped/inconclusive results.
Game, Game.Editor and Game.Tests compiled sequentially.
Token 8d74a2555a674fb581473429ab892ce8; Assets source hash
ee95de59aea808f3ec7b6d7d82f1b6d5c89215dc041cfbad209c8d36ca706107.
No Player ID lookup was reintroduced into Editor, and no external writes occurred.

## C# lookup module and Editor deployment — 2026-10-11

The selected UnityCloudCodeLookupConfig now routes to module PlayerProgressQa,
function Lookup. This supersedes earlier Script Name setup instructions. The
legacy direct JS provider constructor and JS source remain compatible rollback
surfaces; there is no implicit script fallback in the selected config.
The new module/function constructor is covered by an exact REST path and playerId
parameter test, alongside existing session-change/cancellation and decode tests.

The provider-owned Inspector exposes machine-local tool paths, explicit cloud
selection, local build, confirmed deployment and specification read-back. Build
artifacts stay outside the repository, UGS receives explicit project/environment
arguments, and no reconcile operation or credential asset is introduced. New
controlled deployment tests cover build-only versus deploy, packaging cleanup,
build failure, operation reentry/cancellation, endpoint validation and arguments.

Game, Game.Editor and Game.Tests compiled sequentially. Focused Unity Edit Mode
verification passed 90/90 tests, zero compiler errors/warnings/skips/inconclusive.
Token dd93b1b52fea455895f1de3e432d1fc1; Assets source hash
e9c3500e1e3111e88afd1f987c0782382c2a6cfedd6352d78a0a337098be299b.
The Inspector was exercised in the test host, not by manual deployment clicks.

Completion remains open: the server .NET 9 project and its transport/policy tests
are authored but have not been built/run because the required SDK and UGS CLI
are absent. Their separate tool-install permission remains pending. Real process
cancellation/child cleanup, CLI output compatibility, archive publishing, live
caller authorization, complete cloud lookup and device QA import must still be
verified. No cloud deployment or QA grant was performed. These local results do
not establish end-to-end setup or mark the new server workflow complete.

## Automatic Cloud Code tool setup — 2026-10-11

The user approved installing missing tools and automatic path discovery.
The lookup Inspector now offers Detect Installed Tools and Install Missing Tools.
The internal tool setup owner checks configured paths, its user-local installation
and PATH; compatible versions are reused. Downloads come from official .NET 9
and UGS CLI 2.0 release metadata with SHA-512/SHA-256 verification. Installation
uses staging and validates the executable before directory promotion; incompatible
existing managed directories are preserved. Credentials remain outside assets.

The actual setup implementation ran on this macOS ARM64 host: .NET SDK 9.0.318
and UGS CLI 2.0.0 installed successfully and a second invocation reused them.
The production build/packaging service ran with real executables in a separate
local harness: linux-x64 ReadyToRun publish and CCM packaging succeeded. A retained
verification archive was 930039 bytes. No login, deploy or grant was performed.
CLI 2.0 help confirms Unity Hub login support; Inspector guidance includes it.

Three Unity assemblies compiled. Focused setup/deployment tests passed 21/21,
zero compiler errors/warnings, skipped or inconclusive cases. Token
7698487a56c84ff7b5951d9089823cca; Assets source hash
9d06fd402cf4481582b3eed95685ad103257afec78193e65f4d10dcf1e61e11c.
Server module tests passed 19/19 on .NET 9 with no compiler warnings. Authoring
validation and GUID/diff checks passed without findings. These results supersede
the previous missing-SDK and unbuilt-server checkpoints. They do not establish
manual Inspector installation interaction, Windows/Linux installation, deployment
cancellation/child cleanup, CLI remote response compatibility, actual cloud access
or complete device lookup. Live deployment and caller authorization remain open.


## Final config/docs audit implementation — 2026-10-11

Pooling adds two public constant fields: IObjectPoolFactory.DefaultMaximumSize
(100) and IUnityGameObjectPoolService.DefaultMaximumRetained (32). All corresponding
optional parameters use these owners; signatures and baked default values are
unchanged. Existing callers retain their original behavior. The constants describe
retention defaults, not a limit on concurrent rentals.

CoreInfrastructureFeatureInstaller now serializes application dispatcher and
scheduler budgets and passes validated immutable options to the existing modules.
No new lifecycle, replacement, provider or runtime configuration API is introduced.
Validation runs before registration; defaults match existing application behavior.
Persistent's scoped scheduler remains independently configured. Source/compilation
checks pass; focused current-source behavioral evidence is recorded below when
available. Target-device budgets and native Inspector interaction are not certified.

Current-source Unity request `f857417d21344a6abf894c1067568711` passed 35/35:
22 GameApplicationCompositionRoot cases (including nine new budget cases) and
13 UnityGameObjectPoolService cases. Compiler errors/warnings and skips were zero.
Source hash: `b64a55eda936d69c6e8b11b2cbe78ee72eb93759a025c90ecdc4b987b50693bd`.
The new cases exercise real composed service queue capacity, dispatch count,
scheduler callback budgeting, default setup and invalid-budget rejection before
registration with successful retry on the same builder. Millisecond deadline
accuracy is not measured by these tests. The first filter used the wrong namespace
for ObjectPoolTests, so that fixture is tracked by a separate focused request;
35/35 does not claim generic pool coverage.

Supplemental request `3e8359b79a234721a022bf5450f13616` at the same source hash
passed ObjectPoolTests 10/10, zero compiler diagnostics/failures/skips. Together the
two runs cover 45 distinct cases. Request/active markers cleared. Existing scene
composition also built successfully with the new fields' default initializers.
This is automated composition evidence, not native Inspector interaction or
measured target-device frame performance.


## Editor owner selection — bounded API reconciliation (2026-10-11)

Status: **Evidence Mapping** for native Editor workflows; existing module runtime
statuses are unchanged. Public signatures and serialized runtime identities remain
compatible. Behavioral scope and evidence:

| Owner / affected entry point | Current contract and automated evidence | Remaining boundary |
| --- | --- | --- |
| Privacy `FindFirstAsset<T>`, `FindFirstProviderAsset(Type)`; Manager | Unique-only discovery; exact provider choice, stale rejection and Undo in `PrivacyManagerEditorUtilityTests` | Native Use menu interaction |
| Localization `FindFirstConfig`, `GetActiveConfig`, `SetActiveConfig` | Unique discovery; explicit empty/missing GUID stays unassigned in `LocalizationOwnerSelectionTests` | Full Manager reload and unsaved-document interaction |
| Scene `FindDefaultCatalog`, `CreateCatalogAsset`; Catalog window/menu consumers | Shared GUID owner; missing/cleared selection, rename and label collisions in `SceneAuthoringTests` | Native scene opening/registration and modal cancellation |
| Save `SaveManagerWindow.Open` overloads and internal Data helpers | Shared GUID owner, missing/clear/rename; existing deletion safety in `SaveEditorDeletionTests` | Native confirmation and filesystem permission failures |
| IAP Manager `Open` consumers | Unique initial owner and preserved missing/clear state in `IAPEditorWorkflowTests`; catalog navigation rejects ambiguous owners | Native catalog navigation dialog |
| Advertising Manager `Open` consumers | Unique initial owner and preserved missing/clear state in `AdvertisingCatalogSelectionTests` | Native catalog adoption interaction |
| UINavigation installer `OnInspectorGUI` | Duplicate initial routes preserve stored ID and cannot commit; explicit clearing and Undo in `UINavigationRouteEditorUtilityTests` | Native picker and Play/compile/import locking |

All 14 affected assemblies compile. Request `0253b70aefc64c8e8139c7b2fa1855f3`
verified 72 non-Privacy cases; its initial Privacy asset fixture failed because it
lacked a matching MonoScript. After using the existing AppOwned provider asset,
request `30d9abe2457d49a6b5ea9846e792e368` verified Privacy 9/9. Both imports had
zero compiler diagnostics. Source hashes and failure correction are recorded in
`Documentation/History/ProjectReview.md`. These are 81 distinct passing cases, not proof
of full module completion or measured UI performance. Generated API snapshot/export
refresh and legacy file-splitting diagnostics remain outside the approved slice.


## Editor repaint snapshots — bounded evidence (2026-10-12)

Status: **Evidence Mapping**. Public signatures and module runtime statuses are
unchanged; native Inspector responsiveness remains unverified.

| Affected Editor entry point | Verified contract | Boundary |
| --- | --- | --- |
| LocalizationConfigEditor.OnInspectorGUI | Cached summary/error data; dirty/Undo refresh, coalescing, repair and disable/reopen lifecycle in LocalizationOwnerSelectionTests | Scripts without dirty/change notification require Validate; actual IMGUI cost not measured |
| ViewRootEditor.OnInspectorGUI | Cached validation; collect/Undo, nested ownership, component changes and notified reparenting in ViewRootEditorTests | Non-notifying script edits require explicit Validate; no automatic-refresh claim for arbitrary direct SetParent |
| UnityLocalizationScopeEditor.OnInspectorGUI | Cached count including inactive texts and excluding nested scope ownership; component removal/Undo and cleanup in UnityLocalizedTextTests | Non-notifying edits require Refresh Count; runtime binding registration unchanged |

All five affected assemblies compile without diagnostics. Initial request
`38b0f945299c47338eeb2d04fddfcc88` passed the three unchanged Localization cases;
final request `01adafbd74694e9daaf9949aaaa1e288` passed 25/25 MVP and UGUI
Localization cases at source hash `31ba6ddc64218793e7b2df37b47e433dce3baf1d5dcc356ee79dfbec7868bd9c`.
There are 28 distinct passing cases for the bounded contracts. The initial failures,
Undo fixture repair and unnotified-edit evidence boundary are retained in
Documentation/History/ProjectReview.md. This evidence does not establish zero total IMGUI
allocation, measured latency, native layout quality, full domain reload, Play Mode
transitions or full module completion.


## IAP Products Editor — bounded authoring evidence (2026-10-12)

Status: **Evidence Mapping** for native Editor workflow. Runtime module status and
public API signatures are unchanged. The existing IAPManagerWindow.Open consumers
now use a searchable master/detail product editor with independent scrolling and
cached row validation. Internal selection/removal helpers have an actual Manager
consumer; no runtime extension API was added.

IAPEditorWorkflowTests cover snapshot reuse, search preserving selection, reorder,
local rename, safe reselection after Undo changes an ID, duplicate/missing IDs,
confirmed/canceled/stale removal, deletion Undo, catalog replacement and repeated
disposal. Row warnings reuse runtime entry validation and identify duplicated store
IDs. Source tests cannot establish native layout, focus/caret, scrolling, modal UI,
Play/import interaction or measured repaint cost. Evidence tokens/source hashes and
remaining native acceptance are recorded in Documentation/History/ProjectReview.md.

Final request `5dbb647202f640ceb15d823c2d10a214` passed 26/26 at source hash
`bef4c133340fac9f7651e238adb497fe809bd499fe6e46834e7f479307f4bb3e`,
with zero compiler diagnostics, failed, skipped or inconclusive tests. Both affected
assemblies compile. This is bounded authoring-state evidence, not full module or
native interaction completion.

User feedback reopened IAP visual acceptance: the earlier layout was not equivalent
to Localization Keys. The correction aligns the 640 px split, 260 px list, Add input
and fixed Selected Product header/actions. Rename uses tested Save/Cancel and rejects
invalid, duplicate and stale identities. Runtime/public API signatures are unchanged;
native visual acceptance remains open. See ProjectReview's dated correction evidence.

Correction request `0b47ac01d96d460db1a18d443a12cc4d`, source hash
`a0fe7ef8f895f03052b840d1831b8503733399fc82d1c258474790945bcc48a3`,
passed 27/27 IAPEditorWorkflowTests with zero compiler diagnostics, failures, skips
or inconclusive results. Both affected assemblies compiled before import. Authoring
checks report zero errors and the existing IAPManagerWindow multiple-top-level-type
warning; diff hygiene passes. No new assets, assemblies, commit or push.


## Quality Editor selectors — bounded evidence (2026-10-12)

Status: **Evidence Mapping** for native Editor workflow; runtime API/status unchanged.
QualityConfigEditor.OnInspectorGUI now consumes cached owner-scoped preset/Unity-name
choices and commits only explicit selection. Private snapshots have the production
Inspector consumer; no speculative public API was added. QualityConfigEditorTests
covers matching, missing/ambiguous IDs, preserved casing, stale choice rejection,
serialized Undo, cache reuse/invalidation and disable/re-enable state. The new
Editor-only test boundary does not change runtime assembly dependencies.

Editor/test compilation and authoring pass. Native UI interaction, measured repaint
cost and target-build quality availability remain unverified by these tests. Current
source/test evidence is recorded in ProjectReview's dated Quality slice.

Unity request `7c87d7d871494cacb4e9a4e7207f498c`, source hash
`54352c65bf6220eaac6ae30a963deb9fedc1634375ea063ba6296e0b21e11885`,
passed 9/9 QualityConfigEditorTests with zero compiler errors/warnings, failures,
skips or inconclusive results. The new test assembly was discovered after import.
Automation request/active markers are cleared. Exact-path authoring passed with zero
errors/warnings, new GUIDs are unique, and diff hygiene passed. These are serialized
state/lifecycle checks; native Inspector interaction and performance remain separate.


## Startup Editor scene reference — bounded evidence (2026-10-12)

Status: **Evidence Mapping** for native Editor workflow; runtime/public APIs unchanged.
StartupSettingsWindow.Open now presents an explicit serialized SceneAsset owner for
Validate/Apply instead of a fixed path. SettingsEditorWorkflowTests covers missing and
cleared selection, no discovery fallback, rename/move/current path, deleted asset,
Undo and restored window serialization using temporary scene copies. Production Apply,
loaded-scene/visual interaction and actual PlayerSettings writes are not executed by
this fixture. Existing ownership/cleanup implementation is preserved, not newly proven
by selection tests. Game.Editor/Game.Tests compile; final source-matched evidence is
recorded in ProjectReview's Startup slice.

Final request `34d1e4f1f233404a9fbfc21b21fa1dfe`, source hash
`f9cd4845c6667101ef98cb18d9d0c827c2f20a423a68ebcd7e34ecc496b79934`,
passed 14/14 SettingsEditorWorkflowTests with zero compiler errors/warnings, failures,
skips or inconclusive results. Automation markers and temporary scene copies are
cleared. Exact-path authoring and diff hygiene pass; existing metadata is preserved.
This closes the bounded selection-state tests, not native visual/Apply acceptance.


### Quality integration and native acceptance correction (2026-10-12)

The Quality selector fixture remains 9/9 passed, but Architecture Doctor reopened
integration: its new Editor test assembly lacks assemblyLayers registration in the
architecture profile. Correct that metadata and refresh owning evidence before
claiming architecture/export readiness. Native IAP observation confirms two-column
Products layout, selecting a product and entering a Rename draft only. A concurrent
window change interrupted Cancel, so cancellation and broader UI acceptance remain
pending. Quality/Startup native gates and generated documentation refresh remain open.


### Approved integration correction and export continuation (2026-10-12)

The approved one-line profile correction registers
UnityArchitect.Platforms.Unity.Quality.Editor.Tests. A fresh manifest exported from
the owning Editor passes Architecture Doctor 9/9 with zero errors or warnings.
The registration blocker above is resolved; the earlier focused test evidence is
unchanged. API inventory and evidence candidates were regenerated for 99 assemblies,
887 types and 4,398 APIs. Candidate mappings are navigation, not workflow verification.

Native control repeatedly rejected actions after reporting a changed Unity window
state. IAP Cancel, the width/scroll matrix, Quality Inspector and Startup picker
acceptance therefore remain open. No additional native acceptance is inferred from
compilation or fixture results. The documentation export is refreshed against these
explicit boundaries; its generated-content and source-input checks are the export
gate. No production content edits, Play Mode, commit or push are part of this slice.

Export verification passed: 55 generated documents, no new output paths; full
documentation comparison, source-input freshness, API snapshot/evidence-map checks
and diff hygiene passed. This closes the documentation gate only.
