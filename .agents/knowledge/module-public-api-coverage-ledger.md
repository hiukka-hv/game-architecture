---
knowledgeType: project-fact
topics: public api, module verification, evidence coverage, device boundaries
scope: unity architect foundation, reusable modules, and game application shell
claimState: verified
confidence: high
verifiedAt: 2026-10-04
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

- **Advertising — Inventory Pending**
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
- **Save — Inventory Pending**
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
  - Gap: storage, migration, crash safety, cancellation, and provider behavior.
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
