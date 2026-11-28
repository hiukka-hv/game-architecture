# Player Progress Implementation Plan

## Current reading guide — 2026-10-11

This document retains the implementation campaign's dated decisions and evidence.
The original P0–P6 status immediately below is historical, not the current setup
checklist. Later sections supersede its statements that account/cloud integration
and the write protocol are unimplemented.

The current source includes account/provider composition, local progress journals,
whole-game checkpoints (including settings), cloud save/load confirmation and the
route-init restoration boundary, plus provider-owned QA lookup and Unity Cloud
Code setup. These implementation facts do not establish every platform/provider
workflow or device performance. Follow the [PlayerProgress module README](../../Assets/UnityArchitect/Modules/PlayerProgress/README.md)
and [Game guide](../../Assets/Game/README.md) for usage; use
[ProjectReview](ProjectReview.md) and the
[API coverage ledger](../../.agents/knowledge/module-public-api-coverage-ledger.md)
for the scope and limitations of dated verification. Provider setup remains
external work; do not infer completion from a phase label.

## Historical initial status and scope

Owner: Identity and PlayerProgress campaign. Decision date: 2026-09-30.
This is a hand-authored implementation contract, not generated API documentation
or evidence that the proposed runtime already exists.

Current direction approved on 2026-10-03: retain local saving, UGS Authentication
and Cloud Save. Do not add PostgreSQL, Supabase or a custom backend in this phase.
An ambiguous initial cloud creation freezes cloud mutation for that profile while
local saving continues; automatic recovery is not claimed. See the selected
policy at the end of this plan. The durable local operation journal is now implemented; its verification and
remaining boundaries are recorded below. Manual authenticated cloud save/load
remains the next integration stage.

- P0: design and current-data inventory completed; implementation is pending.
- P1: SDK packages resolved locally, API feasibility inspected and Unity compile
  verification passed. The real Authentication sandbox probe passed initialization,
  two-profile sign-in/out and restore. The real Cloud Save probe passed locked
  updates, stale/concurrent conflict handling and A/B key visibility. It confirmed
  that omitted-lock writes can overwrite existing data; safe initial creation,
  timeout/session-binding and platform sign-in proof remain pending. The approved
  October 2 candidate-preserving alternative passed its bounded real-provider
  probe on October 3 after authorizing test accounts on a new computer. This is
  not a completed replacement protocol. Section 3.1 now defines the runtime
  design and remaining proof gates; the write protocol remains unimplemented. The October 3
  SDK source audit and eight offline SDK-boundary checks passed. The bounded GET
  reader and native loopback transport now pass focused tests, including the final
  discovery recheck. Real REST credentials/environment, creation/process-loss,
  journal migration and production pending-upload serializer/file round trips are
  now verified in the P2 slices below. Cloud runtime integration and process/device
  recovery gates remain open.
- P2: local journal, preparation, typed profile session, guest startup and the
  mission consumer cutover are implemented. Shared Diagnostics adapters and explicit
  legacy import passed focused Unity tests; actual Bootstrap-to-Menu/shutdown also
  passed with the progress owner installed. Local checkpoint Load now rebuilds
  the play session and route scenes into the existing InitialRoute, verified from
  both the initial route and sample gameplay. Existing local profiles can now
  hand off through the same restart boundary. Identity/account lifecycle and
  external candidate loading remain pending; P2 is not phase-complete.
- Ownership correction: the user rejected per-data/per-owner bindings as the
  extension model. Section 2.1 supersedes that direction. The inactive mission
  binding experiment has been removed, not adopted as a feature template.
- P3-P6: not started. Do not treat pending work as runtime-verified.
- Target: Android and iPhone, 60 FPS. Performance measurement remains deferred.
- The user authorized sequential implementation and task-scoped Unity
  reload/import and related verification. This is not standing permission for
  later tasks, production writes, account administration, or destructive resets.
- Commit each completed phase separately. Preserve unrelated routing and runtime
  configuration work already present in the checkout.

P0 authors only this document; no assemblies, scene assets, packages, SDK calls,
save files, or external data are changed. Exact-change fingerprint:
`5f63ef39ae189ef343ad035661d1723475ff19aa54c902ca84b5e90a59130bb1`.

## 1. Current evidence and migration inventory

Repository baseline: `b58a564` plus existing uncommitted work. Evidence is source
inspection, not a fresh Unity/provider execution. Existing saves are not yet
account-scoped. Do not infer their owner from the next successful login.

- `settings`: `GameSettingsData`, owned by
  `Assets/Game/Runtime/Persistent/Settings/GameSettingsPersistence.cs`.
  Device-local in v1, including language. Account preferences need an explicit split.
- `remote-config`: configured provider cache key, owned by
  `Assets/UnityArchitect/Modules/RemoteConfig/Runtime/Domain/RemoteConfigService.cs`.
  Never player progress.
- `iap_entitlement`: processor-configured key, owned by
  `Assets/Game/Runtime/Persistent/IAP/GameIAPEntitlementRepository.cs`.
  Exclude from client progress upload and QA purchase proof. IAP/backend owns verification.
- `gameplay_mission_best`: unversioned `ISaveService`, owned by
  `Assets/Game/Features/Gameplay/Runtime/Mission/MissionResultRepository.cs`.
  Candidate client-owned progress; explicit legacy import only.
- `gameplay_mission_rewards`: schema 1, owned by
  `Assets/Game/Features/Gameplay/Runtime/Mission/Rewards/MissionRewardRepository.cs`.
  Candidate client-owned sample balance/claim state, not authoritative production economy.

`MissionResultData.LastSequence` and `MissionRewardData.LastClaimedSequence`
participate in the same reward workflow. Preserve their relationship; do not
merge, restore, or migrate the two independently. This does not assert that the
current two-file storage provides an atomic business transaction.

Other preserved building blocks:

- `IVersionedSaveService`: schema outcomes and migrations.
- `UnityFileSaveStorage`: temporary-file replacement and recovery mechanics.
- `ISaveStorage`: byte/key storage with no cloud revision/conditional-write API.
- `RuntimeDebugDataEditor<TValue>` and `IDebugDataEditor`: draft/baseline editing
  through runtime owners; not direct arbitrary-file-to-live-state replacement.
- `GameRuntimeConfig`: existing debug/Diagnostics permission boundary.

Compatibility policy: new progress storage uses a new namespace. Do not rename
or delete old keys, automatically upload all Save entries, or globally swap the
Save provider. Legacy data is unclaimed local data until explicitly imported
into a chosen profile. Retain the original and mark successful migration in the
new local envelope; retrying migration must not grant rewards again.

## 2. Boundaries and minimal contracts

The approved repository architecture remains authoritative.

| Owner | Responsibilities | Forbidden responsibilities |
| --- | --- | --- |
| Identity | Account/session and sign-in/out/link | SDK types or feature state |
| PlayerProgress | Snapshot, reconciliation and sync | Gameplay rules or admin access |
| Save | Local storage/integrity/migration | Cloud winner selection |
| Unity adapters | SDK calls, revisions and errors | Direct feature mutation |
| Game | Registration, validation and safe apply | Provider singleton access |
| Diagnostics | Data edits; module status/actions and QA workflow | Data ownership or admin secrets |

Provisional interfaces (names are finalized with P1 evidence, not pre-generated):

- Identity service/provider: restore session, sign in, sign out, link/unlink only
  if supported, query available methods. Do not fabricate a universal credential
  DTO for every platform; platform acquisition stays in provider-owned adapters.
- Progress service: open profile, checkpoint locally, sync, refresh cloud,
  request a safe restore, resolve an explicit conflict, close profile.
- Cloud store: discover bounded candidate metadata, read a complete candidate,
  create an independent candidate under the section 3.1 creation rules, and
  update that exact candidate against its opaque revision. No unconditional
  update or assumed create-if-absent guarantee.
- Progress runtime owner: one authoritative section set per active profile, with
  shared transactions, validation, revisions and snapshot replacement. Game owns
  section definitions and business rules, not a second mutable progress copy.
- QA snapshot source: retrieve a sanitized snapshot through an authorized
  administrative path. It is separate from the player-facing cloud store.

Use Task and cancellation tokens in domain contracts; Unity-specific work stays
in adapters. No event bus, new generic repository framework or per-field service.
Only committed facts are published to observers; observer order never commits data.

Identity/provider compatibility must be validated in composition. The logical
account key is namespaced by authority/environment and maps to authenticated
provider subjects. A new device-generated GUID is not a cross-device identity.
Provider replacement requires explicit identity/data migration, not just changing
one SO reference. Do not make email, display name or editable Player ID a credential.

## 2.1 Ownership and extensibility correction (2026-09-30)

Decision under the user's approved correction; not an implemented-runtime claim.
Current source shows the root cause: MissionResultRepository and
MissionRewardRepository each retain mutable fields, lazy-load flags, a revision,
a gate and their own save calls. GameplaySceneServiceInstaller also wires their
separate debug editors. MissionProgressBinding coordinates those owners but leaves
that duplication intact. More ordinary data would mean more coordination code.
Its 62 passing tests establish narrow behavior, not an extensible ownership model.

Choose one profile-scoped owner for ordinary client-owned progress, with typed
section registration. Do not choose a binding per DTO, a dictionary of arbitrary
mutable objects, a global singleton, or a monolithic GameData containing feature
business logic. Do not attempt to absorb every module's state into PlayerProgress.

| Concern | Owner and extension rule |
| --- | --- |
| Live persistent progress values | One active profile-scoped section set |
| Section ID, DTO, schema, defaults, validation, migration | The owning Game feature's declaration |
| Spending, unlocking, claim rules | Feature services using progress transactions |
| Session/revision checks and atomic publication | Shared progress runtime owner |
| Durable snapshot and pending metadata | Existing journal/Save boundary |
| Cloud knowledge, retries, conflicts | Sync coordinator, independent of section types |
| Diagnostics drafts | One shared section adapter using the same transaction API |
| Device settings and remote-config cache | Existing module owners; not player progress |
| Verified IAP, server economy, SDK/native state | Their authorities; never arbitrary client progress |
| Match simulation and Unity objects | Scene/feature lifetime; not serializable progress DTOs |

The active section set is the authority for registered progress values. A durable
journal snapshot is an older checkpoint, not another mutable live owner. Feature
read models/caches may be derived from a revision but cannot independently save or
write those values. Existing repository classes may retain useful business APIs;
after migration they must not retain independent balances/sequences, gates and
save paths for the same progress fields.

### Ordinary feature addition

An ordinary section contributes its data type and one explicit typed declaration:
stable ID, current schema, bounded codec, initialization policy, validation and
any required migration. Generic registration may create per-section instances;
it must not require a handwritten binding/repository/lock/editor class per DTO.
Declare cross-section invariants when data is actually related. A global switch
on section IDs in Save, sync or Diagnostics is forbidden.

Register definitions explicitly at Game composition before opening a profile;
reject duplicate IDs and seal the registry. No runtime scan of arbitrary types,
arbitrary deserialization type names or scene-order-dependent registration.
Keep DTO/codec types reachable under IL2CPP; verify stripping on devices later.
Defaults apply to an explicit new-profile operation, not any missing section in an
existing snapshot. Adding a required section to an older save needs a declared
upgrade/initialization policy; do not silently interpret it as a new player.

### One mutation path

1. Capture a session identity and revision, and prepare detached edits to the
   selected sections. No reference to owned mutable DTOs may escape through reads,
   delegates, nested collections or a Diagnostics draft.
2. Validate sections and declared cross-section invariants against one coherent
   candidate. Unknown preserved sections remain opaque; do not instantiate them.
3. Recheck session/revision under one coordinator-owned commit gate. Publish a
   complete new section-set reference; do not call feature setters sequentially.
4. Notify views only after publication. A subscriber failure cannot undo a commit.

Local gameplay changes, Diagnostics edits and accepted restores use this same
transaction boundary. Remote/file input still needs size, compatibility and
authorization checks before it reaches that boundary. Arbitrary JSON or an old
save key does not acquire a live owner simply because it can be parsed.

Distinguish runtime revision, durable local revision and acknowledged cloud
revision. For critical transactions, persist the full candidate plus pending
metadata before publishing runtime success. Hold session ownership across that
local commit, and finish publication after storage commits even if caller
cancellation arrives late. Failure before commit leaves old runtime state.
Noncritical autosave may trail a committed runtime revision, but the UI must show
that it is not yet durable; account close must checkpoint or explicitly refuse.
Cloud I/O uses an immutable captured checkpoint and must not hold the runtime
mutation gate while waiting on the network.

Whole-profile Load uses one policy: show existing loading, prepare/validate the
candidate, close the previous play session and dependent route scenes, then open
the new session and recreate the existing ApplicationRoutingConfig.InitialRoute.
Do not restore the current route or introduce a separate post-load route setting.
Application/Bootstrap, authentication, SDKs and unrelated Persistent services stay
alive. Retained route scenes are invalidated too; ordinary NavigateAsync to the
already-current route is not a restart. Reuse route load/prepare/enter mechanics,
not the complete startup pipeline, splash or provider initialization.

Account switch must close/drain the old profile and invalidate old drafts/handles
before new consumers appear. Transient scene state is rebuilt, not updated through
per-field bindings. Diagnostics edits to individual values still use the shared
runtime transaction without restarting scenes. This decision does not claim
disk/RAM/network form one distributed transaction.

### Diagnostics and runtime cost

The section registry supplies discovery and typed draft editing through a shared
adapter. Reuse DebugDataDocument and stale-draft checks where compatible. Maintain
separate adapters for existing device/SDK-owned data; do not weaken their authority.
QA-copy isolation and Sandbox/Product gates still apply to all mutation routes,
not just button visibility. Do not make imported client data purchase proof.

Do not serialize the entire profile on every gameplay read or frame. Use bounded
detached snapshots for edits/checkpoints, reuse immutable unchanged sections and
refresh read projections only on committed revisions. Cached projections must be
invalidated by profile/session identity as well as revision. The exact typed read
API and copy strategy require an allocation/aliasing proof before acceptance;
no zero-allocation or 60 FPS claim follows from this document.

### Revised delivery order and deletion gates

1. Freeze MissionProgressBinding; do not register, generalize or add consumers.
   In the first correction source batch remove its two prototype types, fixture
   and only the added WithProgressAccess/notification helpers after checking
   consumers. Preserve existing gameplay APIs/tests and unrelated user changes.
2. Implement the shared typed section owner and transaction mechanism using the
   existing immutable snapshot, preparation and journal primitives where suitable.
   Avoid a parallel serializer, event bus, generic repository framework or generic
   field-level lock system. No new interfaces without an actual ownership boundary.
3. Prove extension using independent sample InventoryData and MapProgressData in
   tests. These are test consumers, not new gameplay features. Adding either must
   require only feature data/registration/validation and its tests, with zero
   changes to runtime store, journal, cloud sync or Diagnostics source.
4. Migrate mission results/rewards together as the first real consumer: feature
   business APIs remain, owned progress values move to the shared session, legacy
   saves require explicit import, and no old/new dual writer remains after cutover.
5. Connect the one Diagnostics adapter and route/profile lifecycle. Then continue
   P3-P6 under the existing provider/device gates; P1 remains unproved externally.

Acceptance must include: nested DTO alias isolation; no publication after failed
validation or local commit; coherent multi-section changes; unchanged-data no-op;
stale session/draft rejection; restored data visible to feature queries without
per-feature reload calls; unknown-section round trip; defaults only when allowed;
and an additional section that needs no infrastructure edits. Add architecture
checks against direct Save/SDK writes in migrated progress features and duplicate
ordinary-progress debug writers. Keep legacy exceptions explicit until migration,
then remove them rather than keeping permanent wrappers. Compile/test counts alone
do not satisfy these extension and ownership gates.

## 3. Storage and reconciliation contract

One bounded snapshot contains related progress sections in v1. Game owns section
schemas, required sections, migration and semantic validation. Validate all
sections before apply. Preserve or reject unknown sections according to explicit
compatibility policy; never silently drop them during a read/write round trip.

Snapshot identity includes format/schema versions, snapshot ID, section versions
and content integrity. Local envelope includes profile namespace, local revision,
base cloud revision/snapshot ID, pending status and the pending snapshot. Persist
the snapshot and its synchronization metadata in one recoverable local commit.
Provider revisions are opaque tokens; wall-clock timestamps are diagnostic only.
Do not export provider revision tokens as credentials for a different profile.

Profile storage is keyed by environment + identity authority + subject + profile
kind. Use a stable validated encoding/hash compatible with existing Save key
rules; never concatenate untrusted IDs into filesystem paths. Distinguish device
settings, offline guest, authenticated player and QA copy namespaces.

Cloud knowledge has three distinct outcomes: Present, ObservedEmpty, Unknown.
ObservedEmpty replaces the earlier ConfirmedAbsent name: a successful bounded
discovery found no candidates, but does not reserve the account against another
writer. Section 3.1 governs concurrent creation and incomplete discovery.
Unknown includes offline, timeout, unauthorized, rate limit and service failure;
none authorizes a new default upload. Local dirty and cloud freshness are separate
from authentication success.

| Local / cloud state | Required outcome |
| --- | --- |
| Fresh install / existing cloud | Validate and load cloud before opening upload. |
| Fresh install / cloud unknown | No default upload. Offer retry or a clearly separate offline guest profile. |
| No progress / observed empty | Initialize an explicit new profile; publish an independent candidate without overwriting a competing first writer. |
| Clean local / changed cloud | Download candidate; apply only at a safe boundary with unchanged local revision. |
| Dirty local / unchanged cloud base | Conditional upload of captured snapshot. |
| Dirty local / changed cloud | Preserve both; Conflict. No timestamp-wins or automatic value merge. |
| Corrupted local / readable cloud | Preserve damaged evidence/backup; validate recovery, not reset-and-upload. |
| Newer schema or missing migration | Preserve bytes, block writes and report compatibility requirement. |
| Legacy unclaimed save / signed-in account | Explicit import choice; never infer ownership from first login. |

On successful upload, acknowledge only the exact captured revision. Later local
changes remain dirty. If the response is lost, use snapshot identity and a fresh
read to reconcile before retry; do not drop the lock or clear pending. Deleted
cloud data after a prior baseline is a conflict/reset decision, not permission
to recreate it silently. Conflict resolution saves a backup and still uses the
latest expected revision; it may conflict again.

Load is a lifecycle operation: suspend gameplay mutation and automatic sync,
drain already-owned work, validate/migrate a candidate and preserve recovery data.
Only then release old route consumers, durably accept the replacement, reopen the
profile and recreate the initial route. Before route teardown, failure may resume
the unchanged session. After teardown starts, failure keeps a protective visual
owner and requires recovery; never resume old scene consumers against new data.
Do not implement a second strategy that patches every live feature owner.

## 3.1 Candidate runtime protocol — design decision, 2026-10-03

Status: selected design under user-approved continuation; not implemented or
runtime-verified. Documentation-only scope fingerprint:
`9ab64f3b2785a3cb9484de755445b6082f1031042f4d3b825ec1e52cb51bdcd2`.
This section supersedes the single global cloud revision and atomic first-create
assumptions above. The October 3 probe proves only the operations in its recorded
scenario. No new provider execution, backend deployment or runtime migration is
authorized by this design.

### Identity, envelope and ownership

- Account identity remains environment + authority + authenticated subject.
  A candidate ID is not an account, device identity, credential or ownership proof.
- Use a versioned namespace such as `player_progress_candidate_v1_<random-id>`.
  Generate a cryptographically random 128-bit ID for an independent branch, not
  from timestamp, display name, local revision or a copied installation identifier.
  Random uniqueness is a collision-risk assumption, not atomic create-if-absent.
- Each candidate contains one coherent full snapshot of related sections, format
  version, candidate ID, snapshot ID, operation ID, bounded parent references and
  explicit conflict-selection receipts. Its content hash is derived from the exact
  envelope bytes and stored in journal/cloud references, not inside the envelope
  being hashed. See the October 3 codec design below for the precise byte boundary.
  Provider locks stay opaque. Reject an identical candidate/operation identity with
  different bytes. Hashes detect integrity errors, not trusted economy or entitlement.
- A cloud reference is the tuple of account namespace, candidate ID, snapshot ID,
  content hash and write lock. Never compare locks across keys or use an account's
  lock for another candidate. Local/runtime revisions are not cloud ordering.
- Ordinary autosave updates the selected candidate using its current lock. New
  keys are reserved for independent first branches, preserved write conflicts and
  explicit resolution. Do not allocate a key on every timer, retry or app launch.

### Durable operation and ambiguous outcomes

Before sending, commit the exact captured snapshot, operation ID, candidate key,
expected cloud reference, operation kind and submission state in the profile's
local journal. Only one cloud operation owns that profile/session at a time.
Freeze a submitted operation's bytes; later gameplay changes get a later local
revision and remain pending independently.

1. A new candidate may be submitted without a lock only with a fresh branch ID,
   validated input, complete bounded discovery and no known competing branch
   requiring user selection. Concurrent first writers can still appear later.
   Check the exact destination too; an existing unexpected value blocks creation.
2. Persist submission intent before sending. A crash between that commit and the
   actual send is deliberately ambiguous; there is no local/network transaction.
3. After lost response, restart or cancellation, read the exact key and compare
   operation/snapshot IDs and hash. Exact equality establishes that payload exists;
   a different value is a conflict. An absent read does not prove the earlier
   request cannot commit later. Keep the intent pending; do not resubmit an
   unlocked creation or allocate another candidate automatically.
4. Read-back must not alone make an ambiguously created key safe for future mutable
   updates: a delayed unlocked creation or internal retry could overwrite a newer
   locked value. Gate mutable reuse on provider proof that initial submission and
   retries have settled. Without that proof, retain the candidate as read-only
   recovery data and stop cloud mutation. If the SDK cannot establish this boundary,
   automatic mutable recovery requires a separately designed trusted idempotent
   creation operation or equivalent verified provider guarantee. The October 3
   selected policy instead retains the unresolved gate and continues local saving;
   a backend is not a prerequisite for implementing that conservative policy.
   The installed 3.4.1 managed Save path has no automatic retry loop (see the SDK
   audit below); retry helper classes in the package are not evidence of replay on
   that path. Caller-authored retries and unresolved transport/server outcomes
   remain separate hazards. Do not add a retry policy around first creation.
5. Existing-candidate writes always carry the captured lock. On conflict preserve
   the local snapshot and reload; do not silently adopt the new lock and overwrite.
   Reconcile an unknown update before retry. Do not advance beyond an unacknowledged
   operation merely because the SDK task has stopped waiting.
6. Persist acknowledgment of only the captured revision and exact candidate
   reference. A local acknowledgment-save failure remains pending and reconciles
   by read-back. It must not cause an unconditional retry or clear later edits.

Restart loads the same durable intent. Reinstall or imported/cloned local data
must reconcile the authenticated account before writing. A copied pending creation
is read-only until resolved; it never grants another unlocked-create attempt.
Two clones updating an established candidate compete through its lock and retain
the losing local branch. Same-ID/different-content observations fail closed.
Lost anonymous credentials require linked-account recovery or an explicitly new
account; a new account cannot inherit the old account's cloud references.

### Discovery and honest synchronization status

The adapter must report discovery as a bounded observation, not a globally atomic
snapshot. Fetch metadata, select only the protocol namespace, load all admitted
candidates, then recheck metadata/locks. A changed view allows at most one fresh
attempt; continuing changes yield Unknown/unstable while local save remains usable.
Two matching observations improve consistency but cannot exclude a concurrent
unseen writer. Recheck on login, resume, reconnect and before cloud mutation.

Paging failure, count/byte overflow, missing referenced content, corrupted payload,
newer schema or canceled work makes the view incomplete. Never truncate a view
and use it to choose a winner, initialize defaults or delete a candidate. A new
key appearing after selection reopens reconciliation or Conflict.

Track local durability, upload acknowledgment and discovery freshness separately.
Saved-to-cloud means the exact revision was confirmed on one candidate. Display
Conflict whenever a known independent branch exists, even if the local revision
is acknowledged. Synced describes the last fully checked observation; it cannot
promise global agreement or suppress later-discovered conflicts.

### Lineage, selection and late writers

No timestamp winner, balance maximum, reward-sequence merge or automatic economy
merge. Parent references identify exact candidate versions, not every future
value under a key. Descendant status requires validated recorded ancestry;
unproved ancestry is a conflict rather than a reason to discard data.

Explicit selection captures the local revision and exact remote versions shown
to the user. Revalidate them before committing, keep local backups of all shown
snapshots within the recovery budget, and create a resolution candidate carrying
the chosen coherent payload and receipts for those exact versions. Persist the
resolution intent before upload. Route teardown/application uses the existing
whole-profile Load boundary only after the chosen payload is prepared and durable.

Receipts suppress only the exact observed versions; they do not delete source
keys or suppress future writes to them. A later write on an unselected branch, an
unseen first writer, or concurrent independent resolution reopens Conflict.
Resolution is not an atomic multi-key commit or account-wide lock. Changes after
the preflight can therefore require another user choice. Invalid/cyclic lineage
and oversized receipt history block cloud mutation; never prune evidence silently.

### Explicit budgets and retention

Initial application-policy targets, requiring payload and device validation:

| Budget | v1 target and failure behavior |
| --- | --- |
| Candidate envelope | 128 KiB maximum encoded UTF-8 value, including section encoding and metadata |
| Admitted candidates | 16 per profile, including retained resolution/history candidates |
| Combined candidate values | 2 MiB; account headroom for other modules is checked separately |
| Parent/selection references | 32 per envelope; reject overflow rather than truncate |
| Local recovery copy | 4 MiB reserved before selection; refuse replacement if backup cannot commit |
| Discovery churn | One retry after a changed view, then report unstable/Unknown |

These are client policy limits, not an atomic global quota. Concurrent creators
may cross the count limit; subsequent discovery stops mutation and retains local
progress. Bound decoded section sizes and container depth/counts as well as
encoded bytes. A size check after unbounded JSON materialization is insufficient;
provider-adapter proof must cover the actual allocation boundary. The current
SDK's ListAllKeys convenience API also needs an explicit memory/page budget review.
The October 3 audit confirms this convenience API has no caller page limit or
repeated-cursor guard and buffers all returned key metadata. It cannot directly
implement the required bounded adapter. Use a supported page-level provider
surface with explicit response/count/cursor limits; do not take a runtime dependency
on the SDK's internal interfaces used by the offline compatibility experiment.

No automatic cloud deletion in v1. Do not delete by age, device ID, apparent lack
of references or incomplete listing. At capacity, expose a recoverable cloud-sync
capacity error and preserve local saves. This deliberately limits unattended
long-term use; safe server-assisted retention or a separately approved maintenance
workflow is a release gate, not a reason to erase unresolved candidates.

### Session ownership and implementation slices

Capture authenticated subject, environment, profile generation and revision at
operation acquisition. Drain the SDK operation before switching its global auth
session; cancellation of a caller's wait is not cancellation of a server write.
An unresolved request blocks auth switching rather than letting an A operation
run under B. Reject stale results for runtime apply and acknowledgment. Shutdown
persists intent and observes completion where possible; process kill depends on
the journal, not shutdown callbacks. A read-only QA copy never acquires upload rights.

Current source boundary after the October 3 journal slice: schema 2 stores explicit
candidate references and durable operation state, preserving schema-1 local data
and legacy cloud history. Selection receipts and cloud coordination remain pending.
Do not encode missing identity into the legacy revision string. Preserve the
existing single runtime owner and Save storage mechanics.

Deliver in this order, with an exact source scope before each implementation:

1. **P1 protocol proof:** verify SDK creation retries/delayed completion, bounded
   discovery and auth ownership. Use deterministic adversarial histories first;
   new external fault probes require their own named test-data scope. If creation
   quiescence cannot be proved, retain the selected unresolved-write gate. The
   trusted-operation boundary remains required for automatic mutable recovery,
   rather than a prerequisite for the conservative local journal slice.
2. **P2 journal extension:** candidate references and durable operation state,
   schema 1 migration, immutable intent, profile-close ownership and crash recovery.
   No Game default upload or autosync in this slice.
3. **P3 manual coordinator/adapter:** bounded discover/read/create/conditional
   update, conflict presentation and safe route restart through the current owner.
4. **P4-P6:** enable automatic scheduling only after manual failure gates pass;
   then finish QA isolation, platform sign-in, retention and physical-device gates.

Required acceptance histories: two first writers; same-key CAS race with newer
local edits; crash before/after intent and acknowledgment commits; delayed creation
after read-back and a proposed later update; cloned pending intent; reinstall
without credentials; partial/changing listings; late rejected-branch writer;
simultaneous resolutions; budget exhaustion; A-to-B switch during pending work;
and provider success followed by local persistence failure. Existing helper tests
or the two-candidate happy-path probe do not close these outcomes.

Provider facts checked October 3: Unity documents that null write locks bypass
conflict checks and Player Data has 2000 keys/5 MiB per access class. These are
ceilings, not the budgets above. Sources: [write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks)
and [Player Data](https://docs.unity.com/en-us/cloud-save/concepts/player-data).

## 4. Identity/session transitions

Authentication success and progress readiness are different states. Proposed
progress states: Closed, Opening, Ready, Applying, Conflict, Closing, Faulted.
Ready also exposes dirty/sync/remote-knowledge status, without multiplying states
for every combination. Serialize state-changing operations per active profile.

| Operation | Required behavior |
| --- | --- |
| Guest start | Separate local guest identity; cloud ownership is not assumed. |
| Restore login | Validate session, then reconcile correct profile before upload. |
| Sign in with another method | May select another account; not an implicit link. |
| Link method | Keep account only if backend confirms it; account-already-linked is explicit. |
| Guest meets existing cloud account | Keep both candidates; never silently merge currencies/claim sequences. |
| Logout/account switch | Persist pending, invalidate generation, close owners, then open the new profile. |
| Local save fails during logout | Preserve unsaved state; retry or explicitly choose discard. |
| Cloud unavailable during logout | Allow a clear choice to retain pending locally; never call it synced. |
| Auth expires | Stop cloud operations; keep local saves; reauthenticate and reconcile before cloud writes. |

Every asynchronous result carries its originating account/environment/session
generation and revision. Generation checks protect runtime application and
pending acknowledgments. They do NOT stop a server write already in flight.
Each provider operation must be bound to a captured authenticated session, or
account switching must wait until the SDK request can no longer change identity.
Do not start a B request while an unresolved SDK-global A request could use B's
credentials. Caller cancellation is not proof of server cancellation.

## 5. Manual and automatic actions

Manual UI distinguishes Saved locally, Pending cloud, Synced, Conflict and
Failed. Cloud save checkpoints locally first. Load cloud is candidate retrieval
plus safe apply, not arbitrary mutation of a running match. Restoring an older
snapshot is a new intentional revision; it is not revision rollback.

One coordinator arbitrates manual operations, checkpoint events, timers, network
recovery and app resume. Coalesce triggers; never overlap duplicate syncs or let
polling load replace a dirty runtime. Recheck the captured revision at apply time.

PlayerProgressConfig holds policy, not GameRuntimeConfig:

- Local auto-save enabled, interval and debounce; critical business checkpoints
  persist regardless of timer. No writes if unchanged.
- Cloud auto-sync enabled and minimum spacing; dirty-only uploads.
- Remote refresh enabled, interval and login/resume/reconnect triggers. Refresh
  does not mean permission to apply mid-game.
- Bounded retry/backoff/jitter and request deadline; retry only transient errors.
  Respect provider retry hints. Auth, conflict, schema and validation need action.
- Offline startup policy and selected provider configuration references.

Validate finite positive intervals and payload size; timer defaults are tuning
candidates, not provider guarantees. Use monotonic elapsed time and no per-frame
polling allocations. App background may attempt a bounded flush, but correctness
rests on earlier local commits. No synchronous waits on Unity's main thread.

## 6. Diagnostics dialog and QA isolation

The user-facing game UI owns provider selection, login, logout/account changes,
and cloud save/load. Account controls belong in Settings, usable in the Editor
Game view through the same game UI. Login itself never applies a cloud snapshot.

The diagnostics dialog is a Player ID lookup surface: enter an ID, retrieve an
authorized snapshot and inspect it. Lookup does not authenticate as that player,
change the active account, or automatically apply the snapshot to the game.
Player ID is an identifier, not a credential. An administrative retrieval adapter
is still required; the signed-in player's cloud reader does not grant arbitrary
player access. Do not place administrative credentials in a client build.

Existing Save local / Load local / legacy import debug controls are transitional
implementation, not the target authentication or progress UI. Their migration is
pending the corresponding game progress UI. No new login controls are added there.
The approved Editor QA import/apply action is separate from lookup:

QA flow: authorized retrieval or file import -> bounded/sanitized validation ->
preserve original -> migrate working copy -> checkpoint current profile -> enter
isolated QA copy -> apply using normal progress lifecycle -> reproduce/edit ->
exit and restore previous profile. Keep origin account/environment/snapshot ID,
schema, game/content version and relevant diagnostic metadata. No passwords,
tokens, receipts containing sensitive data or unrestricted personal information.
Limit import size/structure; treat imported JSON as untrusted data, not type names
or commands. Unknown/corrupt/newer data must not partially apply.

QA local auto-save uses its own namespace. QA remote upload and account auto-load
are off by default; an explicit test destination is required to enable remote
testing. Never reuse the origin account's revision as the destination baseline.
The normal signed-in cloud snapshot must not overwrite the active QA copy.

The October 6 user decision supersedes the earlier blanket QA feature-blocking
proposal: do not add QA restrictions to purchases, ads, analytics, login or other
game features. Profile/account ownership checks still apply. A local QA copy is
not a grant of remote write or source-account impersonation.
Backend authorization/audit controls arbitrary-player retrieval. No admin/service
account secret in SOs, client builds, logs, exports or repository files. Production
player edits are outside scope even though the dialog can read authorized copies.

## 7. Phase sequence and evidence gates

- **P0: contract and inventory.** Source-backed ownership, migration and safety
  decisions plus bounded document checks; not runtime proof.
- **P1: real-provider spike.** Auth/restore, conditional update, first-create race,
  stale-token rejection, timeout behavior, session binding and environment isolation.
- **P2: Identity and local progress.** Account isolation, atomic pending metadata,
  restart, validation/migration and safe apply tests.
- **P3: manual cloud save/load.** Reinstall recovery, conflict, concurrent local
  changes, late results and ambiguous commit evidence.
- **P4: automatic coordinator.** Deterministic-clock tests for debounce/backoff,
  manual/auto collisions, resume and no-op clean profiles.
- **P5: Diagnostics and QA.** Real dialog editing/import, unchanged origin, safe
  exit, denied lookup and no production side effects.
- **P6: release integration.** Android/iPhone, two devices, recoverable sign-in/link,
  offline/kill/resume, provider failure and compatibility checks.

P1 is intentionally before finalizing provider contracts. Unity SDK package
installation/import is an implementation action; external sign-in/cloud writes
also require an identified authorized test environment. Read-before-create alone
does not prove atomic create-if-absent. If the client API cannot meet first-create
safety, investigate a narrow trusted backend operation; do not silently weaken
the invariant or expand into a general backend rewrite.

Initial local preflight on 2026-09-30:

- Unity version: 6000.3.12f1.
- Authentication and Cloud Save are not declared directly in Packages/manifest.json.
- Services Core is present transitively in Packages/packages-lock.json.
- ProjectSettings contains a linked cloud project; link presence does not prove
  test environment, permissions, service enablement, billing or safe write scope.
- No live UGS sign-in, player creation or cloud read/write has been performed.
- Specific identity methods/credentials, test environment and administrative
  snapshot endpoint remain external setup requirements, not default permissions.

### P1 SDK feasibility findings (2026-09-30)

Installed through Unity Package Manager resolution, not by editing PackageCache:
Cloud Save 3.4.1 and Authentication 3.8.0, both with package minimum Unity 2022.3.
Services Core remains 1.18.0 and Newtonsoft JSON remains 3.2.2. The latter's lock
depth changes because Authentication now depends on it directly. No other
package version upgrade was requested. Manifest and Unity-generated lockfile are
the reproducible dependency inputs; installation is not cloud setup evidence.

Unity import/compile passed for Authentication, Cloud Save, Game and Game.Editor,
with all four required assemblies discovered and zero compiler errors/warnings.
Request: `35afcb6089be433f9b6c5fc76d7db8b3`; manifest-bound source hash:
`283e34432c518e00aca491e47487b1dc0ed29ce4e1fc24a4ba99e06f93d2b5bb`.
The bridge left no request/active markers. This was compilation only: no tests,
Play Mode, account linking, native sign-in, cloud behavior or device proof.

Source-verified package behaviors, not assertions about a successful backend run:

- Cloud Save `Runtime/Models/SaveItem.cs` exposes a value and write lock. Its
  contract says to omit the lock when creating and warns omission ignores update
  conflicts. This does not establish atomic create-if-absent.
- Internal `PlayerDataService.SaveAsync(IDictionary<string, object>, ...)`
  constructs `SaveItem(value, null)`. The progress adapter must use the SaveItem
  overload with the observed revision for updates, not the convenience overload.
- `SaveWithErrorHandlingAsync` can split a dictionary into batches of 20. Do not
  infer multi-key atomicity from a single public SaveAsync call. Keep v1's coherent
  snapshot in one bounded item, subject to provider size/serialization proof.
- Player Data read/write methods inspected have no CancellationToken parameter.
  Cancellation/deadline ends the caller's wait, not necessarily the remote work.
  Retain and observe in-flight operations; do not free the session gate early.
- `PlayerDataApiClient` obtains the player ID from the current authentication
  dependency when building requests. Domain generation checks alone cannot make
  SDK-global auth switching safe. Serialize sign-out/profile changes against
  completion of SDK work, and verify token binding in the real-provider spike.
- Authentication's `SignOut(bool clearCredentials = false)` retains recoverable
  credentials by default. Do not turn logout into credential deletion by accident.
- `SwitchProfile` requires signed-out state and accepts only alphanumeric,
  hyphen/underscore names up to 30 characters. SDK credential profiles are not the
  same concept as progress/QA profiles; switching one is not a migration of the other.
- Authentication exposes separate sign-in and link APIs for Google, Apple,
  Google Play Games, Unity and other methods. Native credential acquisition,
  platform configuration and account recovery remain unverified setup work.

**Blocking capability:** atomic initial snapshot creation has not been established
in the inspected client surface. Do not implement read-then-unconditional-save
and claim it meets the two-device first-write invariant. A write-locked update
after provisioning remains possible, but provisioning needs a proven create
mechanism or a separately approved durable backend coordination design. Merely
putting the same read/write pair inside Cloud Code is not an atomicity proof.

No services initialization, sign-in, account creation or cloud read/write was
invoked by this slice. No source token, user record or production data was read.
The real-provider spike remains blocked until its environment/authorization is
identified; later phases must not inherit a fabricated provider-success result.

Prefer plain domain tests with fake providers and clocks for deterministic cases.
Reuse the same provider contract scenarios against the real adapter. Unity tests
cover composition/SDK lifecycle; manual/device checks cover the actual dialog,
platform sign-in, kill/resume and frame behavior. Fake passes never certify UGS.

Mandatory adversarial cases:

1. Fresh install, existing cloud; unknown cloud must not upload defaults.
2. Two first writes, stale update, concurrent edits and repeated conflict choice.
3. Upload committed but response lost; restart with pending; newer local revision.
4. A request completes after switch to B; SDK auth changes during in-flight work.
5. Local disk failure/full storage, interrupted replacement, corrupted envelope.
6. Missing/newer section schema, failed migration and unknown section round trip.
7. Apply fails after preparing some owners; no partially active progress session.
8. Guest login/link collision, auth expiry, offline logout and restore old profile.
9. Timer/resume/manual request collision; backoff; clean profile makes no writes.
10. QA import/exit, denied lookup, origin unchanged and no production side effects.
11. Cloud reset/delete after prior baseline; stale cache must not resurrect it.
12. Related reward sequences migrate together without duplicate fulfillment.

## 8. Resume and deferred work

Current resume point (October 3): sandbox Authentication and the bounded candidate
probe passed on the new computer. Section 3.1 is the selected runtime design;
the 3.4.1 source audit and eight offline SDK checks below now cover the managed
service boundary. The bounded read-only REST reader is now implemented in the
Unity platform assembly; its final metadata recheck correction now passes 51/51
focused tests as recorded below. The next incomplete gate is a verified provider
creation/replay boundary and durable creation/acknowledgment across process loss,
followed by a separately scoped journal migration and provider integration.
The reader does not authorize cloud writes or advance the journal migration.
Do not rerun the closed creation probe against its retained keys. P1/P2 are still
incomplete, and no runtime cloud coordinator or autosync has been implemented.

The following P2-A paragraphs preserve historical implementation checkpoints;
later dated entries supersede their pending/not-wired statements.
The user authorized continuing the plan: independent P2-A local isolation
can proceed without accepting an unproved cloud contract. Preserve old saves and
routing changes. Do not claim replaceable providers or multi-device recovery from
an interface or anonymous-only demo.

P2 local source exists in `Assets/UnityArchitect/Modules/PlayerProgress`:
immutable profile keys, versioned immutable snapshots and a profile-bound journal
using Save's existing versioned/checksummed storage. Snapshot and pending metadata
commit together. An acknowledgment advances only the captured revision; later local
changes remain pending. Close drains started commits and rejects queued/new work.
The raw-byte P2-A prototype was replaced before integration, avoiding two writers.
Callers must still validate active session before applying results; one live writer
per profile is required. This is not wired into Game and does not migrate old saves.
Snapshot preparation now provides required-section/schema preflight, explicit
Game-owned migration callbacks, section validation and whole-snapshot validation.
It preserves unknown sections and the source candidate, enforces decoded payload
limits and returns no prepared snapshot on rejection. It has no runtime/storage
side effects of its own; callbacks must be pure. Successful preparation is not apply.
The Game-owned `MissionProgressBinding` now provides a schema-1 consumer for
`mission.results` and `mission.rewards`. It locks result then reward owners,
checks both captured revisions, validates ranges and their claim/result sequence
relationship, then commits both in memory without I/O or observer callbacks inside
the joint commit. It preserves unknown sections in later captures. Binding disposal
invalidates waiting applies. Notifications run after both owner locks are released.
The binding is deliberately not registered or automatically called yet: safe route
quiescence, account/session coordination and profile-scoped persistence must be
connected before enabling it. Existing gameplay/Debug save paths remain unchanged.
The in-memory update is not a disk/cloud transaction and is not yet an end-to-end
account switch or rollback guarantee. No legacy key is rewritten by this binding.
Consumer verification: request `b6b5021d20f34e8a9eea4b76404685f3` passed 62/62
across MissionProgressBinding, existing mission reward and both PlayerProgress
fixtures, with zero compiler errors/warnings. The generated Game.Tests project
also built with zero errors/warnings. This uses actual feature owners with fake
storage/DTO copying, not production JSON, route lifecycle, device or cloud proof.
The combined local journal/preparation fixtures passed 34/34 in request
`2a1657a19f074b8c8218235d8ddf0935` (zero compiler errors/warnings). A prior request
expired during assembly reload before execution; it was not a failed assertion.
Identity, concrete feature migration, safe runtime apply, durable in-flight cloud
intent, reconciliation, scheduling and QA UI remain incomplete P2+ work.
Correction implementation (2026-09-30): the inactive binding/capture, its fixture,
and the only added repository access/notification helpers have been removed.
Game and Game.Tests no longer carry the prototype's PlayerProgress reference.
The existing gameplay repository implementation and save keys remain unchanged.

The shared local owner is now implemented as PlayerProgressSession with a sealed
typed registry and detached single-submission drafts. It reuses the existing
snapshot/preparer/journal, validates the complete candidate, rejects stale session
or revision, and publishes one immutable state reference. Critical edits persist
before publication; noncritical edits stay dirty until flush. Close drains work
and refuses to close if its dirty flush fails. Runtime, durable-runtime and journal
revisions have distinct meanings. Section reads decode only the requested data;
they are detached allocations, not a per-frame API or a device-performance claim.

PlayerProgressSessionTests exercises Inventory/Map plus a third Collection type
without changing infrastructure, using the real Save module with test JSON and
memory storage. The standalone CLR run passed 58/58 cases (24 session, 19 journal,
15 preparation). Two earlier Unity requests compiled cleanly but executed zero
tests because the new fixture file was absent from Unity's generated compilation
inventory at that time. After the inventory contained the file, current-source
request `b4f4617027534118bbb916cf2a243ccb` passed 77/77 (all three progress
fixtures and the existing Game reward fixture), with zero compiler errors/warnings.
The earlier import delay's cause remains unproven. Current-source verification is
recorded in the API ledger; this completes the local Unity test gate for this
slice, not the phase or the real consumer integration gate.

Revised next step after focused checks: migrate mission results/rewards together,
with an explicit legacy-data import decision, one shared Diagnostics adapter and
safe route/profile lifecycle. Do not restore per-feature binding classes.
Preserve the existing gameplay save path until the replacement's explicit cutover
is ready; do not add a second writer during migration.

The next approved P2 slice (exact-change fingerprint
`7df0b9f7a7d740db35c8ca38cecb64800c56442bfdda1a921adeab1c244899ce`)
adds a stable Game-owned local guest subject after Persistent initialization.
Sandbox and Production use distinct profile storage keys for the same installation
subject. An invalid or newer stored identity aborts startup rather than creating a
replacement. It does not open a progress journal, import legacy mission keys,
activate an account, or contact cloud services. A focused fixture also exercises
the real Unity Save serializer and physical file storage with a PlayerProgress
journal. Game and Game.Tests generated projects compile with zero errors/warnings,
and bounded authoring validation reports no issues. The first Unity Test Runner
request stalled in a blocking async assertion. The fixture now directly awaits
the operation and checks the expected exception; the user-authorized Editor
restart released the old run. Corrected request
`f2f572f8563e4358a69e1449b2e9093d` passed 6/6 tests with zero compiler errors or
warnings, at source hash
`cd5ea5a7e0a63a828abdcdf2c62fb3bf2e2ffcae23e033d198605a13cf55abc5`.
This verifies stable guest identity, invalid/newer identity rejection, environment
separation, production Unity serializer/file round-trip and serialized startup
ordering. Follow-up request `74ee45a5845f4daaaffde0fff5db3e5b` passed the existing
startup fixture 1/1, at source hash
`ba1b77948ded2e8b505a5724ae93e0a1c83102867974a63154e9bbc50ea171bf`, with zero
compiler errors/warnings. The fixture enters Play Mode, initializes Persistent,
reaches Menu, shuts down, exits Play Mode and restores its start-scene setting.
Its isolated save directory contains the guest identity file. Request/active
markers cleared. This closes the real startup gate for the guest slice; OS process
termination, account switching, cloud behavior and device performance remain
unverified. P2 remains incomplete.
Focused automated evidence is tracked in the public API ledger. No cloud read,
write, player creation or deletion has been performed. Full-phase commits remain
gated on their completion; partial local work is not a completed P1 or P2.

Deferred: scene-navigation frame optimization, production economy/backend,
arbitrary JSON merge, bulk existing-save migration, full admin editor, additional
real cloud providers and automatic backend migration. A supplied Player ID alone
does not grant administrative access.

### P2 shared Game catalog and Diagnostics adapter checkpoint

Approved continuation scope:
`32a2f4d3d1b8b44f4a9b033d58fc9ea3a1ca08d112367f48b204740a2d642e61`.
The first implementation batch adds GamePlayerProgressCatalog,
GamePlayerProgressService and PlayerProgressDebugDataEditor<TData>. The catalog
registers each typed section once and derives its editor factory without a
section-ID switch, reflection discovery, or handwritten per-DTO binding. The
Game service owns local session lifecycle and editor leases; the existing domain
session remains the sole transaction/data owner. Game entry points and observers
are application-thread-affine. Missing data does not initialize by default;
explicit local guest creation is the only supported default-creation path here.

Unity request `51a960f878ee4cacb02c2c95f3d56fd2`, source hash
`ff41ce7a26e7eae2ce6f476eb423032b53e915ba27e99ea4d1bd3081ee7a46f6`,
passed PlayerProgressDebugDataEditorTests 10/10 with zero compiler errors/warnings.
The fixture uses isolated physical storage and the production Unity serializer.
Inventory and Map are independent test-only consumer DTOs: their ordinary
registration produces editors and persists/reloads values without infrastructure
changes per section. Coverage also includes stale drafts, cross-section rejection,
read-only enforcement, observer failure isolation, uncertain storage failures,
dirty shutdown failure/retry, editor-lease invalidation, explicit initialization
and rejection of implicit profile replacement. Game and Game.Tests generated
projects compiled cleanly. Authoring and six new GUID checks passed.

This is NOT the production cutover. The current Gameplay installer and mission
repositories are untouched and still own their legacy Save paths. The shared
Game owner is not yet installed in Persistent. Remaining work within the same
approved scope: mission declarations and legacy import marker/importer, real
installer/startup wiring, replacement of both mission writers and debug editors,
explicit import action, and migration/startup regression evidence. In particular,
the new owner drains session commits but does not yet own an in-flight advertising
operation before its commit begins; that lifetime must be integrated before the
reward repository cutover. Do not infer account/cloud or mobile UI verification
from the adapter tests. P2 remains incomplete; do not phase-commit this checkpoint.

### P2 mission cutover continuation

The implementation now supersedes the preceding checkpoint's unchanged-writer
status. Persistent contains PlayerProgressInstaller with explicit Save/guest
dependencies. The guest startup step opens one shared progress session before
Menu. MissionResultRepository and MissionRewardRepository capture that session
and retain business rules only: no separate cache, save service, transaction gate
or per-type Diagnostics writer. Result/reward sections share a validator preventing
claims beyond the recorded mission sequence. Optimistic conflicts retry a bounded
eight times from a fresh coherent draft; other rejections propagate.

GamePlayerProgressService now tracks captured operation leases. Shutdown stops
new operations, unregisters/drains editors, waits for already-owned work and then
flushes/closes the domain session. A rewarded ad owns a lease across provider wait
and durable reward commit, independent of popup cancellation. No domain mutation
gate is held across the ad wait. Diagnostics writes are read-only during active
progress operations so QA cannot invalidate the result while its reward is pending.
These Game entry points are application-thread-affine; they do not claim a general
multi-threaded facade or recovery after OS process termination.

The existing Data page discovers progress sections through the common catalog and
previews their durable profile checkpoint rather than treating section IDs as
physical Save keys. Its confirmed legacy import action is available only with
Diagnostics enabled, at idle Menu and on an untouched local guest profile. It
imports both old mission values plus a read-only migration marker in one commit,
retains original files, rejects inconsistent/newer/corrupt input and refuses an
already-used profile. The importer is an explicit temporary migration path, not
the extension model for new sections or an automatic account ownership decision.
Original data is never automatically uploaded. A production-facing legacy-owner
choice, if this template is used for an already-shipped title, remains a product
migration decision rather than silently assigning those saves.

Source checks confirm no direct Save dependencies/writes or per-data debug editors
remain in the two migrated repositories/Gameplay installer. Twelve new GUIDs are
unique and bounded authoring/diff checks passed. Current generated Game/Game.Tests
projects compile with zero warnings/errors. An initial Unity compilation caught a
missing UniTask extension namespace in the new reward test, corrected before the
current run. P2 as a whole still needs the Identity/account lifecycle and safe
whole-profile replacement gates.

Current-source focused request `4333ec25f26243edb4099a20747c97fe` passed 30/30
across the shared adapter, real mission consumer, legacy importer, rewarded-ad
claim and gameplay notification fixtures. Follow-up request
`185adc0fac824487afba92df0269e85c` passed actual startup/shutdown 1/1, including
assertions that the shared progress owner is open and contains the mission sections
at Menu. Both bind source hash
`22e26bf863fa2d9f788dc157a3923c4ea7e20f71735d5dd0e851cbb2518f4518`
and report zero compiler errors/warnings, no skips/inconclusive results. Request
markers cleared. The claim fixture additionally proves shutdown waits for an
already-started fake-provider reward after caller cancellation, blocks conflicting
Diagnostics edits during the wait and persists the earned balance across reopening.
These results supersede the earlier failed compilation request, not the external
UGS, OS-kill or phone-interaction gaps. No UGS Authentication/Cloud Save calls were
made. The original mission files are retained and no runtime writer uses their keys.

Next safe work: finish the local Load -> play-session/scene restart -> existing
InitialRoute workflow, then Identity lifecycle isolation, using bounded
local/provider simulations where independent of P1.
Real UGS execution still needs a named authorized test environment; initial-create
atomicity remains unestablished and must not be bypassed. The user has authorized
autonomous continuation of the plan; do not ask for repeated approval of this
unchanged scope. Preserve unrelated work and commit only completed phases.

### P2 whole-snapshot draft prerequisite

The existing PlayerProgressDraft now exposes ReplaceWith(snapshot). Capture the
draft before starting external/file I/O so its original session identity and
runtime revision remain the apply precondition. Replacement clears earlier staged
typed edits; later explicit typed edits operate on the replacement. Submission
freezes the complete candidate before any asynchronous gate wait. The same
CommitAsync path still owns validation, migration, revision checks, journal writes
and publication; there is no second restore writer or per-section binding.

Replacement means the supplied complete section set is authoritative. Unknown
sections in that set remain opaque and byte-preserved; absent local-only sections
are not merged into another player's imported data. Required missing sections,
newer schemas, invalid/cross-inconsistent data and oversized payloads fail before
publication. This is an explicit complete-replacement primitive, not an automatic
cloud merge policy. Callers must authorize the source, hold a safe route boundary
and request durable-before-publish for a restore. Those Game/provider gates remain
pending; no restore button or remote-data entry point was added in this slice.

Current-source request `cb6c6b0199154ccbb9020ca001ccb699` passed 35/35
PlayerProgressSession contract cases with zero compiler errors/warnings, no skips
or inconclusive results. It bound the changed draft and fixture at source hash
`4c437596b42482f267378ca11a3d22152854db51e9d6b6573308dbbdd8f06ae1`.
Eleven added cases cover complete replacement/reopen without old-profile mixing,
opaque payload retention, late-download stale rejection, invalid candidates,
write failure/retry, frozen submission, no-op replacement and foreign-session
rejection. Domain/test and dependent Game/test generated-project compilation
passed with zero warnings/errors. This is context-free
contract evidence on the Unity host, not route, account, cloud or device proof.
P2 remains incomplete and is not phase-committed.

The subsequent integration below shares exclusion with ApplicationRouteNavigator's
existing operation gate. A Menu/IsNavigating check alone is not a safe apply boundary.

### P2 local Load and play-session restart

Approved scope: `80844e9e1c0c73ac647249afdd4ddb73d69321de19dfea6b508fd5cbbd24222e`.
No new post-load route config, scene, bootstrap pipeline or provider is introduced.
IApplicationRouteRestart is a narrow application-shell capability implemented by
the existing navigator and registered once by ApplicationRoutingModule. It owns
the existing navigation gate, input suspension and an IGameClock pause handle.
Loading uses the configured navigation loading owner (including pair overrides)
or the existing startup loading owner when navigation uses transitions only.
Callback implementations must not reenter navigation/restart while that gate is held.

GamePlayerProgressLoadFlow coordinates the registered Persistent progress owner:

1. Under loading, block new progress operations and drain already-started work.
2. Capture the active owner's last successful durable checkpoint. This local
   action does not read arbitrary externally modified files or invoke cloud.
3. Unregister/drain old Data editors, flush the current runtime and preserve its
   snapshot in the profile-keyed `-reload-backup` schema-1 recovery record.
4. Release all known route consumers/scenes, including retained routes.
5. Durably apply the selected checkpoint, close the old session and reopen from
   local storage. No old-session flush can write over the accepted replacement.
6. Recreate InitialRoute using existing scene load/prepare/enter mechanics, then
   resume progress access, input and only this operation's game-clock pause.

Application, authentication and unrelated Persistent/SDK services are not restarted.
The real startup fixture verifies shared owner/service identity and a new scene
instance across the handoff. Old repositories/drafts/editor leases cannot mutate
the new session. Ordinary Diagnostics edits remain direct, without scene restart.
Modules > Player Progress exposes confirmed Load local and contextual Retry Load.
Data remains the per-key runtime editing and stored-preview surface.
This is a developer/QA entry point; normal player-facing cloud/auth UI is later work.

Before teardown, failure resumes the old session. Once teardown starts, the
navigator retains loading/cover, input and clock pause for retry; it refuses other
navigation. Route-entry retry does not apply progress or replace its session twice.
Caller cancellation is honored before teardown; application shutdown remains the
owner thereafter. Shutdown can close a pending recovery without waiting for a UI
retry. Draining commits defer observer refresh until readable state is available.

Current-source request `aff5b13ef74945a1a4f9c4841926d2b1` passed 48/48:
28 routing, 7 Load flow, 10 Data adapter, 2 real-file integration and 1 actual
startup/load/shutdown case. The actual case loads from both initial route and
gameplay into the configured InitialRoute using isolated save files. Compiler
errors/warnings, skips and inconclusive counts are zero. Source hash:
`80b42adf3a4bfe4fa7107c54fa9dd206b1a3b8afc2744ae394c514760afeeb98`.
Generated Game/Game.Tests compilation also passed with zero diagnostics.
The first run was 45/47: a redundant loading-scene activation failed in Unity and
one stale-editor test incorrectly expected a synchronous exception from a Task.
The current run supersedes both failures; it does not establish device or cloud behavior.

Reward drain regression request `e2c2a0129fb54c1f9bc45f166e1b953f` passed
10/10 MissionRewardedAdClaimService cases against that same source hash, with zero
compiler diagnostics and no failed/skipped/inconclusive cases. Together these
current runs establish 58 passing cases; both request/active markers cleared.

Remaining boundaries: phone interaction/layout, target-device timing, OS-kill
recovery, user-facing backup import, account switching, external snapshot source
authorization and real UGS. The backup is retained data, not a separately verified
restore UI. Automatic sync is not implemented yet; its coordinator must honor
this load/recovery boundary rather than introducing an independent writer.
P2 remains incomplete; no phase commit is authorized as complete by this slice.

### P2 Diagnostics progress page

Approved scope: `87504f1c5d16ce1bd87a573e3ddba2faa3b7c51ae4970b4a3842cb91c3681c86`.
The Game-owned PlayerProgressDebugPageProvider is registered under Modules, separate
from Data's key search, drafts, Apply and Apply & Save. It displays the current
profile, operation status, dirty state and last action result/error. Save local
uses GamePlayerProgressService.SaveAsync: it rejects non-idle/reloading/stopping
owners and holds the existing operation lease while flushing the active session.
It does not replace the session or introduce another persistence writer.

Load local, recovery Retry and legacy mission import retain their existing flows
and eligibility; only their Diagnostics placement changes. Load remains confirmed
and rebuilds the play session at InitialRoute. Legacy import retains its existing
untouched-guest/Menu restriction. There are no cloud placeholders, new configs,
scene changes or provider calls. This page does not imply Identity/cloud completion.
Phone layout/input remains a manual checkpoint, separate from automated page actions.

Validation request `b2dd40a8a65648e5b1c2f6a43f687e47` passed 36/36 with zero
compiler errors/warnings, failures, skips or inconclusive results. Source hash:
`b023784eb1994975d1e8f4e2fbc67e6949e734964d442caf0620063e4703c4d1`.
Coverage: 5 page actions, 4 real-file integration, 7 existing Load/retry,
10 Data adapters, 7 Diagnostics composition gates and 3 existing Data page workflows.
Game/Game.Tests also compiled locally with zero diagnostics. Save local persists
applied runtime data, not an unapplied Data-page draft. Existing route restart
implementation and its previous Play Mode evidence are unchanged; this slice did
not rerun Play Mode or establish phone interaction/performance. P2 remains open.

### P2 existing-local-profile handoff

Approved scope: `1729355a94f89f7646d2887731f2e798ff1b08a2c5c3c5abdc361c9b727c911e`.
GamePlayerProgressLoadFlow.SwitchProfileAsync uses the same route restart gate,
loading, retry and InitialRoute policy as local reload. It is an internal Game
integration boundary, not authentication, administrative lookup or cloud restore.
The future Identity coordinator must establish the account independently before
requesting a local profile handoff. No editable player-ID switch is added to UI.

The progress owner refuses the current profile and cross-environment switches.
It blocks new operations, drains acquired ones, then opens the target's existing
local journal without permission to initialize defaults. Schema validation and
supported migrations use the ordinary session Open contract; a supported migration
can checkpoint the target before activation, but missing/corrupt data cannot be
replaced with defaults. The staged target is not published to gameplay or Data.

After target validation, old Data editors drain and the original session flushes.
A save failure or pre-teardown cancellation releases the staged target and restores
access to the original owner. Once route teardown begins, the original closes and
the staged target becomes the owner. Its data is never copied into the original
profile's journal. Retry reuses that target rather than applying/replacing twice.
Shutdown closes both the staged and current sessions, including pending recovery.
Existing Load saved progress keeps its same-profile replacement/backup semantics.

This is a prerequisite for Identity integration, not completed sign-in/out. Unknown
account profiles must first pass the later authorized cloud/new-account decision;
this operation deliberately cannot create them. No scene, provider, config or
Diagnostics control was added. P2 remains incomplete.

Validation request `6286276872d146dea824200f824e7b91` passed 39/39 at source hash
`4023da09f0b81761ce3e3dbe984845b0f8467147e0e56ddfe3077c69e4353bb9`:
12 profile-switch cases, 7 existing Load/retry cases, 4 real-file integration,
10 Data adapter, 5 Diagnostics page actions and 1 existing actual startup/Load/
shutdown case. Compiler errors/warnings and failed/skipped/inconclusive counts
were zero. Local Game/Game.Tests compilation and exact-path authoring/meta/GUID/
diff checks passed. Request markers cleared.

Profile-switch cases use real isolated file storage and a recording route-restart
boundary: A/B persistence, stale consumers, missing/corrupt targets, same-profile/
environment rejection, failed A save, cancellation before/after teardown, operation
draining, retry without duplicate replacement, and staged/active shutdown. The
actual startup case protects the existing same-profile Load path; it does not
prove an authenticated A/B switch in production UI. Real Identity/cloud, phone
interaction, OS termination and device performance remain unverified.

### P1 opt-in Authentication sandbox probe

The user confirmed that environment `sandbox` was created in the linked
Game Architecture UGS project. Approved scope:
`c38002a8cc58b2bf8fd246fcf8cf70214f69fd946931e5ab132980e9d1aab17d`.
UnityAuthenticationSandboxTests is an explicit, individually selected external
integration test, not part of normal suite execution or application startup.
It verifies the exact linked project and queries the environment list before
entering an empty temporary Play Mode scene. Runtime initialization explicitly
selects sandbox and a dedicated SDK credential profile; it refuses an already
initialized runtime SDK rather than guessing its environment.

Only `playerprogress-p1-a` and `playerprogress-p1-b` may create/restore anonymous
test accounts. Creation is attempted once per slot, guarded by a persistent
non-secret EditorPrefs intent marker. Lost-response or missing-credential cases
after an attempted creation stop for investigation, not a fresh account retry.
Logout preserves SDK credentials; restore explicitly disallows account creation.
Tokens and player IDs are not printed. SDK faults report only type/code, not raw
response bodies. No Cloud Save calls, game progress changes, Google/Apple linking
or account deletion are included. The two SDK credential profiles are not game
progress profiles, and this probe does not establish cross-service isolation.

The fixture drains an in-flight request before changing SDK identity or reports
its outcome as unresolved. It exits Play Mode and restores the play-start scene;
Unity Test Runner owns restoration of the prior Editor scene setup. Retained test
credentials and creation-intent markers are deliberate recovery state, not
permission to delete accounts or reset all PlayerPrefs. Real-provider outcome is
recorded separately from the successful local compiler/authoring preflight.

Real-provider request `e9c629b2094d4543b9dcf382de27b903` passed the exact explicit
test (1/1, zero failed/skipped/inconclusive) at source hash
`70e8bc1b53a6e729864cec75e424b7036eaf00c4d328564b3e33187fdc84c207`.
Compiler errors/warnings were zero. The test queried the project environment list,
entered isolated Play Mode, initialized sandbox, signed into distinct A/B subjects,
verified logout retains credentials, restored each without account creation,
and completed teardown/Play Mode exit. Initial Editor assembly reload delayed
request acceptance; only one test request was issued, not repeated SDK creation.

This establishes real Authentication behavior for the installed SDK and this
authorized project/environment. It does not establish Cloud Save isolation,
initial-create atomicity, stale-write rejection, provider timeout behavior,
in-flight cloud/auth switching, expiry, Google/Apple/native linking, fresh-install
recovery, normal game integration or mobile devices. P1/P2 remain incomplete.

### P1 opt-in Cloud Save sandbox probe

Approved scope: `025bd8fdca027fd4aeca088bdd8bd19fa7f59eb03467f42dcbbc2d5af29b5112`.
UnityCloudSaveSandboxTests is a separately selected explicit external test. It
restores the existing `playerprogress-p1-a` and `playerprogress-p1-b` credentials
with account creation disabled; it does not alter production application code.
It checks the project/environment and uses an empty temporary Play Mode scene.

Only A's default-access keys `ua_p1_progress_cas` and
`ua_p1_progress_create_probe` may be created/updated, using small synthetic strings.
Both must initially be absent; existing data causes refusal before any write.
There is no cloud deletion or broad key listing. B is read-only and is queried
only for these same two key names. Artifacts remain deliberately after the test;
an unchanged rerun must not silently reset or overwrite them.

The probe checks a valid locked update, rejection of an old lock with unchanged
read-back, and two concurrent updates against the same revision with only one
winner. A separate key demonstrates the omitted-lock boundary: both writers had
an absent baseline, but the second null-lock save is attempted after the first
has committed. This deterministic ordering tests whether a later writer can
overwrite; it is not a claim of an atomic create primitive or a two-device test.
After all pending cloud requests settle, the probe switches to B and back to A
to check per-account visibility and restored read-back. Caller timeout prevents
subsequent SDK calls; it does not claim to cancel requests already sent.

No game snapshot upload, account creation/deletion, production environment request,
Google/Apple linking, autosync or trusted-backend change is part of this scope.
Successful compiler preflight is separate from the real-provider outcome below.

Real-provider request `64783eafd36a4f66a18075a8c23c31f4` passed 1/1 explicit
test with zero failures/skips/inconclusive cases and zero compiler errors/warnings.
Source hash: `1ee4ce3d0d7a03bea82fe85b92553da04f4b0bd9f2dd2edef68a83f6b3e0d3d6`.
The observed backend accepted the locked update, rejected the stale update without
changing its value, and accepted exactly one of two concurrent updates using the
same lock. Read-back matched the accepted writer. B could not read either key;
restoring A recovered both expected values. Teardown exited Play Mode and the
automation request/active markers were cleared. Local compilation and authoring,
meta/GUID/diff checks passed. No account was created or deleted by this probe.

The separate creation probe accepted both sequential null-lock writes, leaving
`second-unlocked-writer`. This confirms that the tested client path is an upsert,
not safe create-if-absent; a prior absent read does not prevent a later overwrite.
Do not enable automatic first upload with that path. A verified initial-creation
mechanism or explicitly approved alternative policy is still required before
integrating player progress. Both synthetic keys remain on test A intentionally.

Limits: this is one installed-SDK/backend run, not multi-device stress, environment
isolation, forced network loss/ambiguous commit, SDK-global identity switching
while cloud work is pending, normal-game restore or mobile evidence. The test
keeps identity stable until pending writes finish; it does not prove switching
early would be safe. P1/P2 remain incomplete; no phase commit is implied.

### P1 candidate-preserving alternative — 2026-10-02

The user selected Unity Cloud Save and approved preserving competing first-save
candidates with explicit conflict selection rather than requiring one atomic
first-create winner. This revises the proposed single-cloud-snapshot behavior
in sections 2 and 3; it does not claim the current SDK supports create-if-absent.
Existing locked-update and no-default-overwrite requirements remain intact.
Runtime implementation must not silently choose by timestamp or merge economies.

Approved probe scope:
`0b96ec398e686e5ccfe07269f883b7c4c40bb19b8cc77568503397db8adb2eb7`.
The new explicit method on UnityCloudSaveSandboxTests restores existing account A
only and writes `ua_p1_candidate_left_v1` and `ua_p1_candidate_right_v1` in sandbox.
It refuses preexisting keys, creates both concurrently, discovers their names
through key metadata, and reads only these two payloads. It updates the left
candidate with its lock, rejects a stale update, and checks that the right value
and lock remain unchanged. Earlier probe keys and account B are untouched.
Both new artifacts remain; no deletion, account creation or backend deployment.

Creation responses are deliberately not used for acknowledgment; read-back checks
the exact synthetic snapshot identity/content without another creation request.
This models reconciliation after losing the response value, not real packet loss,
process termination, retry safety or a durable production operation journal.
Two concurrent tasks on one authenticated client are not two physical devices.

The initial source compiled with zero errors/warnings and passed authoring checks.
The user then authorized opening Unity and declining recovery of scene backups.
Request `be8574781ca94494b9a43a75fd08ef1d`, source hash
`57a4349a6a5c15826e447bffec2e7a7ae82d40c63f2f71c0f291ea7e0426f233`, ran
the exact new method: 0/1 passed, zero compiler errors/warnings. Setup failed
before Play Mode, player sign-in or cloud writes because the Editor environment
list was null after RefreshAsync. Request/active markers cleared; Unity remained
open. The installed SDK can return null when it cannot obtain a Services gateway
token; the test does not establish why the Editor credentials were unavailable.
The fixture now explicitly rejects a null list with an actionable assertion,
without skipping the sandbox guard. The corrected Game.Tests source compiles
with zero errors/warnings and passes bounded authoring checks.
On October 3 the user reported sandbox visible. Request
`a8d62b2fc8414e679e27f9758b0f1435`, source hash
`940eabbc8058799f21c790bafbd8edebbd6c6e8289a4eb00852d6051035af0c6`, failed
0/1 at the explicit null-environment-list assertion, with zero compiler
errors/warnings. No player sign-in or candidate write was reached. Seeing the
environment in a UI does not establish that this Editor API has working Services
credentials after reload. Do not repeat unchanged: diagnose Editor Services
access or propose a separately justified preflight without weakening sandbox
isolation. Candidate preservation was still unverified at that checkpoint;
the later October 3 result below supersedes this execution blocker.
No runtime cloud contract, gameplay code or autosync is changed by this slice.

#### October 3 new-computer continuation — bounded probe passed

The user confirmed moving to a new computer and authorized sandbox test-account
creation followed by the existing candidate probe. Execution scope fingerprint:
`1dfb569d9aab1f1af03629606b3d0486ec0798239be5f3cd6db3db90796512e0`.
The current Editor is Unity 6000.3.25f1. Existing package/project-setting changes
were preserved. No fixture was added and no production account or data was reset.

The existing Cloud Save setup now checks only whether an Editor access token is
present, without printing credentials. Request
`35346133844f48f08be6a7900f299d70` passed environment discovery and SDK
initialization, then stopped before player sign-in or cloud writes because profile
A had no session token. This supersedes the environment-list blocker for this
Editor session; it does not establish the historical null-list failure's cause.
The user's computer change explains why the old anonymous player's locally held
credential was unavailable. Reusing a profile name does not recover that player.

The existing Authentication test then passed 1/1 in request
`be136dc8c6b94c1b8b6efa21bc3509d5`, source hash
`8a304dbf804ea4612f7244a17d21944d6dba96b39be62ecde8d89d3963834058`.
It created missing sandbox test identities under the existing one-attempt guards,
verified distinct A/B subjects, logout with retained credentials, and restore.
This establishes the new computer's test profiles, not recovery of the previous
computer's anonymous player or its data.

Candidate request `41876370c63d49f08567d70391e4df4c` passed 1/1, source hash
`ef430b7149f07508ee05025b9389e3c7c218b9664f8152920ffb7a9123cb150c`.
The test restored A, required both allowlisted keys to be absent, created both
synthetic candidates concurrently, discovered them through key metadata, and
verified their exact payloads by read-back. A locked left-candidate update passed,
its stale update was rejected, and the right candidate's value and lock remained
unchanged. Both requests reported zero compiler errors/warnings, no skipped or
inconclusive tests, and completed teardown; request/active markers were cleared.

The two candidate keys intentionally remain on the new sandbox test account A.
Do not rerun the creation probe unchanged or delete these artifacts automatically.
P1 remains incomplete: define the production candidate protocol and close the
restart/reinstall identity, bounded discovery, conflict-selection, late-writer,
retention, timeout and auth-session gates before adopting it. Platform sign-in,
old-account recovery, two physical devices and measured performance remain open.

Before adopting the protocol, define and verify candidate identity across restart,
reinstall and cloned local data; bounded payload/count budgets; discovery during
concurrent writes; lineage and conflict selection; late writers; safe retention;
and cancellation/auth-session ownership. Listing keys is not proof of an atomic
view of all candidates. No partial listing may authorize destructive resolution.
Do not introduce one new key for every autosave or silently delete unresolved data.

### P1 SDK source audit and offline fault checks — 2026-10-03

Scope: installed Cloud Save 3.4.1 package fingerprint
`53bc6d7e30698e4202789016ece15f31bb0e54f1`, current compiled
`Library/ScriptAssemblies/Unity.Services.CloudSave.dll` SHA-256
`3387929aca731162e7a805f47c709854fffa929209de852156c2a676b42511aa`.
This is version-bound SDK evidence, not a claim about all Unity SDK versions or
the not-yet-implemented PlayerProgress cloud adapter. No provider data, Unity
scene, package source or runtime assembly was changed for these checks.

Source call chain inspected: CloudSaveInitializer wires PlayerDataService and
ApiErrorHandler to PlayerDataApiClient, generated DataApiClient and HttpClient.
ApiErrorHandler invokes its delegate once and maps errors. SaveWithErrorHandlingAsync
splits large dictionaries into sequential batches; each generated SetItemBatchAsync
invokes MakeRequestAsync once. HttpClient schedules one UnityWebRequest with
CancellationToken.None and DownloadHandlerBuffer. RetryPolicy/AsyncOpRetry types
exist in the package but are not called by this Player Data save path. This proves
no managed SDK retry loop on the inspected path, not exactly-once server execution.

ListAllKeysAsync follows Links.Next, uses the last returned key as its cursor and
accumulates metadata in a list. It has no exposed cancellation token, caller page
budget, candidate-count budget or repeated-cursor guard. Load uses similar paging
and materializes responses before application payload validation. Default-access
PlayerDataApiClient reads the current authenticated player for each page/batch;
the convenience operation does not pin that identity across awaits. A single
request captures its target before dispatch, but this does not bind later pages.

An isolated temporary console probe used the existing SDK friend-assembly name
Unity.Services.CloudSave.Tests to execute the real compiled PlayerDataService,
ApiErrorHandler and, for the identity scenario, PlayerDataApiClient. Generated API
or API-client fakes supplied deterministic responses; a fake rate limiter avoided
Unity time/native services. No real credential, SDK initialization or network call
was used. Final probe compilation succeeded and all eight checks passed:

| Scenario | Observed boundary |
| --- | --- |
| Save API throws a synthetic transport error | One API invocation, then mapped CloudSaveException; no service retry |
| Conditional single-key save | Supplied lock reaches the API; returned lock reaches the caller |
| 21-key save, second batch fails | First 20 keys can be committed while the overall call fails; no cross-batch transaction |
| Discovery returns 17 candidate keys | All 17 are returned; the application's 16-candidate budget is not enforced by SDK |
| Repeated nonterminal cursor | SDK requests the same cursor repeatedly; the fake stops it at request five |
| Second discovery page fails | Overall task faults; no successful partial-list return or service retry |
| Auth subject changes A to B between pages | Real PlayerDataApiClient targets A then B; one service result contains both fake pages |
| Caller cancels its wait on pending save | Original SDK task stays pending, then returns a successful acknowledgment when the fake API completes |

Final temporary probe source SHA-256:
`2fa4d6627721ee1326a7909c3508cb8f3c31d42479c024c4a4c4014c35b8463c`.
The probe is an investigative artifact, not a committed regression suite or
Unity NUnit result. The auth scenario changes a fake subject provider and intercepts
the generated API; it does not claim a real cross-account data disclosure. The
cancellation scenario cancels an outer wait, not a nonexistent SDK cancellation
parameter. No test here simulates UnityWebRequest's real native transport, process
termination, a delayed server commit or mobile behavior.

Consequences for implementation: send one coherent candidate per write; retain
the exact intent on all ambiguous failures; never wrap unlocked creation in a
generic retry; keep the auth owner until the entire SDK task finishes; require a
supported bounded pagination/response surface rather than the convenience list;
and reject incomplete discovery before interpreting cloud absence or conflicts.
Do not expose or reflect into SDK internals in production merely because the
temporary compatibility probe can access them.

Next proof must cover transport/process loss and the supported adapter surface.
Inspect the official page-level API, cancellation and response-size boundaries
before selecting an adapter. A named external fault-injection scope or trusted
idempotent creation design is needed if the existing client boundary cannot
establish the required outcome. Do not promote these eight checks into full P1
completion, remove the ambiguous-create guard, or implement autosync around it.

### P1 supported reader surface and next implementation slice — 2026-10-03

The official Cloud Save REST client API provides a supported alternative to SDK
internals: GET player keys with an `after` cursor (documented pages of 100), and
GET player items with an explicit `keys` filter. Both accept player bearer
authentication. Use only the configured project and captured player subject.
Source: [Cloud Save API](https://docs.unity.com/en-us/oas-cloud-save/1.0.0).
This is documentation/source evidence; no direct REST request with player
credentials was performed during this review.

Selected implementation proposal: a Unity-platform PlayerProgress reader using
UnityWebRequest and a bounded DownloadHandlerScript, with a narrow HTTP transport
boundary for tests. Keep it in the PlayerProgress module's Unity assembly; the
engine-independent journal must not reference Unity, HTTP or provider credentials.
The public Cloud Save SDK remains available for existing probes. Do not modify
vendor code or use its internal generated clients in production.

The first slice is GET-only and is not registered in application startup. It
captures one project/environment/subject/token and session generation per read,
checks generation before each request and before returning, and never refreshes
or switches authentication itself. Keep credentials in memory only and sanitize
all failure output. Construct URLs under the fixed official HTTPS origin; never
follow a returned next-page URL or send bearer headers to redirects.

Initial reader limits: 32 metadata pages, 2048 metadata keys, 256 KiB per response,
16 admitted candidate keys, 128 KiB per encoded candidate value and 2 MiB combined
candidate values. These are application policy, not service guarantees. Stop
before the next request when any budget is exhausted; count unrelated metadata
toward traversal budgets while loading payloads only from the candidate namespace.
Reject repeated cursors/keys and nonterminal empty pages. A missing requested item,
malformed response, HTTP failure, changed generation or budget overflow returns
an incomplete/failed observation; it must never become ObservedEmpty.

Use a fixed receive buffer and check the accumulated byte count before retaining
each chunk. Parse with explicit depth/container bounds only after the byte cap.
Treat Content-Length as a hint, not the enforcement mechanism. Disable redirects;
abort on cancellation/deadline but retain request ownership until completion and
disposal on the Unity main thread. Official API capabilities: [redirect control](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Networking.UnityWebRequest-redirectLimit.html),
[streaming receive callback](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Networking.DownloadHandler.ReceiveData.html),
and [Abort](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Networking.UnityWebRequest.Abort.html).
Byte caps bound retained application buffers; native transport and device memory
still require measurement rather than a zero-allocation claim.

Acceptance for this slice: bounded multi-page discovery; filtered item retrieval;
repeated/empty cursor rejection; exact and exceeded limits with chunked bodies;
malformed/deep JSON; partial-page/item failure; canceled and late completion;
captured identity across pages; stale generation rejection; and no redirect or
credential/body leakage. Use fake HTTP responses for reader tests and loopback
HTTP with synthetic credentials for native Unity transport tests. No UGS player
creation, cloud writes, sandbox key reset or process termination is in this slice.

Unknown creation remains an explicit unresolved journal outcome. Neither a
timeout/Abort nor an absent read authorizes another unlocked creation. An exact
read-back can confirm payload presence, but remains distinct from permission to
reuse an ambiguously created mutable key until its safety gate is met. A successful
reader therefore does not complete P1 or resolve process-loss recovery. After this
slice, design the durable creation/acknowledgment transition against its real
transport boundary before enabling writes or implementing autosync.

### P1 bounded reader implementation — 2026-10-03

Implemented the approved GET-only slice in
`UnityArchitect.Platforms.Unity.PlayerProgress`, with only the Threading contract,
Unity networking and the already-installed Newtonsoft JSON dependency. The reader,
HTTP boundary, transport and result types are internal; the Game test assembly has
friend access. There is no new public API, installer, runtime registration, SDK
internal dependency, package installation or change to the local journal schema.

The reader captures one immutable project/environment/subject/token/generation
context and checks the generation before and after requests and before returning.
The future authentication owner must supply a matching context and advance its
monotonic generation for every identity/environment change. Cloud Save player
requests use the captured bearer token; the environment ID is retained as local
context, not sent as an invented routing header. Actual REST authentication and
environment isolation remain a separate real-provider proof.

Discovery counts all metadata toward the 32-page/2048-key traversal budget,
admits at most 16 version-1 candidate keys with 32 lowercase hexadecimal ID
characters, and loads only those keys. It constructs cursors from returned keys,
never follows a server-provided URL, rejects repeated/out-of-order keys, and
requires item keys/write locks to match discovery. The follow-up correction below
also rechecks the candidate set and locks after all item reads. Any partial or failed read
returns no candidates. A complete empty traversal yields only `ObservedEmpty`;
this is not an atomic cloud snapshot or permission to upload defaults.

Candidate values are opaque envelope **strings**. The reader preserves their
decoded contents exactly, including Unicode and embedded numeric text, instead
of parsing and reserializing the envelope. Its 128-KiB encoded-value limit counts
the compact JSON string representation; combined values are capped at 2 MiB.
Envelope integrity, schema and snapshot validation belong to the later consumer.
Responses have a 256-KiB byte cap, strict UTF-8 decoding, parser depth 16 and
8192 tokens; duplicate properties, unsupported value types and partial item sets
fail closed. The entire read has a 30-second deadline.

The native transport accepts the official HTTPS origin and disables redirects.
A constructor opt-in permits numeric HTTP loopback solely for tests. It owns a
fixed receive buffer and retained byte buffer, checks capacity before copying,
and ignores Content-Length as an enforcement mechanism. Cancellation/deadline
aborts the native request; request disposal runs on the dispatcher before the
returned task completes. The dispatcher owner must keep it alive until all these
tasks drain. Failures expose a bounded status and HTTP code, never native error
text or response bodies. Device memory/frame-time and dispatcher shutdown
integration have not been verified by this isolated slice.

Verification on Unity 6000.3.25f1: both affected assemblies compiled with the
Editor-shipped C# compiler, followed by a focused Unity Test Runner run with
**41/41 passed**, zero failed/skipped/inconclusive and zero compiler errors or
warnings. Request `ff530ad64b09465082d25cf0d3f808d5` has current-source aggregate
`789a4116de2fc0106d2d864d44ef0022aa53ffea4dfad1b17e308f46ab758d1e`.
The NUnit XML is retained under the automation TestResults directory for that
request. Coverage includes complete/partial discovery, key/page/payload/parser
limits, UTF-8 and exact string preservation, stale sessions, late cancellation,
and native loopback chunking, redirect rejection, HTTP error-body suppression,
origin restrictions, timeout/abort and connection release. No real credentials,
UGS account creation or cloud writes were used.

An earlier run passed 36/36 tests but the automation summary failed because its
assembly filter incorrectly included the non-test runtime assembly. The final
run corrected the filter and added explicit error-body/origin checks; the earlier
summary is not treated as a successful automation run. Exact-path authoring and
new GUID checks passed. That run verified its then-current source. The final-metadata gap and later
source-matched evidence below supersede it for current reader completeness.

Architecture tooling remains a separate open maintenance item: the current
manifest is stale, and its profile already lacks mappings for the domain
PlayerProgress/runtime-test assemblies. The new Unity adapter also needs inclusion
when that profile/manifest maintenance is approved. This slice used current source,
assembly references and compilation to inspect dependency direction; it does not
claim a passing global architecture-doctor result or module completion.

### P1 final discovery recheck correction — 2026-10-03

Review for crash recovery reopened the reader's completeness claim: item locks
were checked during each GET, but there was no final metadata traversal required
by section 3.1. A key appearing, disappearing or changing after item load could
therefore escape detection; an initially empty view could still report
`ObservedEmpty` after a candidate appeared. The earlier 41 passing tests did not
cover this interval. A temporary fake-transport executable using the actual
compiled reader reproduced all four cases before the fix and passed all four
after it; this is supplemental local evidence, not a real-provider run.

The reader now enumerates metadata again after loading candidates, even when
initial discovery was empty. It compares the complete candidate key/write-lock
set and returns `Incomplete` with no payloads on a difference. No automatic retry
was added: a caller may later request one fresh observation under section 3.1's
churn policy. Unrelated metadata is counted for traversal bounds but does not
become part of the candidate-set equality comparison.

Both traversals share the **total** 32-page and 2048-metadata-entry allowance and
the existing 30-second deadline; repeated enumeration counts again. Thus 1024
keys observed twice fit the entry budget, while 1025 observed twice fail closed.
The candidate/payload limits are unchanged. A failed/canceled/stale final sweep
cannot return previously loaded candidates. Two matching traversals are still
bounded observations, not an atomic snapshot or proof that no writer exists.

Both affected assemblies compiled locally. Unity 6000.3.25f1 request
`16673198dafa404f9cb65cc72810fd98` passed **51/51**, zero failures/skips/inconclusive
and zero compiler errors/warnings, at source aggregate
`7f2fdd64a64cef622db4031f68e447333ee7d749c2b6b492b1ca5f4172b9842f`.
Regression coverage now includes post-load additions/deletions/lock changes,
empty-to-populated discovery, later final-page failure, cancellation/session
change during the final sweep, and shared page/key budgets. Existing native
loopback tests remain in the same bounded group. No UGS reads/writes, accounts,
startup registration, journal schema or additional files were changed.

### P1 creation recovery gate and journal implications — 2026-10-03

Design analysis, not an implemented migration or verified server capability.
Current `PlayerProgressLocalSession` persists only the latest snapshot, local and
acknowledged revisions, `CloudRevision`, and `CloudSnapshotId` in schema 1. It
cannot restore the exact bytes of an older in-flight snapshot after a newer local
checkpoint, its destination candidate key, or its submission state. Do not encode
these missing fields into `CloudRevision` or infer a key from a snapshot ID.

A future single journal transaction needs to retain the latest local checkpoint
**and** a bounded immutable pending operation: authenticated profile identity,
candidate/operation/snapshot IDs, captured local revision, exact versioned envelope
bytes and hash, operation kind, expected complete cloud reference for updates,
and durable submission/reconciliation status. Later local checkpoints preserve
that frozen operation rather than replacing its bytes. Operation and checkpoint
must share the journal's atomic save boundary; a separate intent file would
introduce a cross-file crash window. This requires a separately approved schema
migration and public API coverage update before implementation.

The required recovery distinctions are:

| Durable/evidence state | Allowed transition and acceptance observation |
| --- | --- |
| New intent saved, no submission authority granted yet | Persist the may-have-submitted marker before sending. A save failure causes no network submission. Process-local ownership cannot be reconstructed solely from imported/cloned journal data. |
| May-have-submitted creation; response lost, canceled or process ended | Preserve exact intent and later local revisions. A missing/failed/partial read remains unresolved; no unlocked retry or automatic replacement key. |
| Exact creation payload observed, submission still ambiguous | Record payload presence separately from mutable-reuse permission. Preserve the pending/recovery record; do not let ordinary acknowledgment clear this gate. |
| Different content, missing expected version, or incomplete discovery | Preserve local data and expose unresolved/conflict state; do not adopt a new lock automatically. |
| Provider supplies verified settled/idempotent outcome | Acknowledge only the captured revision and its exact cloud reference. Newer checkpoints remain pending. |
| Local acknowledgment save fails after remote success | Keep durable pending intent and retry reconciliation/local acknowledgment; never convert this into another unconditional remote create. |
| Restored schema-1 cloud baseline | Preserve local history but treat the candidate reference as unresolved. Missing key/hash/submission fields cannot be fabricated by migration. |

The reviewed [Cloud Save API](https://docs.unity.com/en-us/oas-cloud-save/1.0.0)
still describes omitted write locks as bypassing conflict checks on existing
items. The official [Cloud Code save/load example](https://docs.unity.com/en-us/cloud-code/modules/use-cases/save-and-load-data)
wraps Cloud Save calls; it does not establish an atomic idempotent-create contract.
Inference: relocating read-then-create into such a wrapper would not itself close
this gate. The review has not found a verified provider guarantee that settles
unknown creates; this is an evidence gap, not a claim that every possible provider
implementation is incapable of it.

Before enabling automated mutable recovery, a selected provider must demonstrate
one durable outcome for a replayed account/candidate/operation tuple; rejection
of the same identity with different bytes; no overwrite of an already advanced
candidate on delayed create replay; and recoverable outcome lookup after process
loss. A separate deduplication record followed by an unconditional Cloud Save
write is insufficient unless their crash/concurrency boundary is established.
Neither an in-process server lock nor a timeout/TTL alone supplies that proof.
Design/deployment of a trusted operation, or an explicitly different recovery
policy, remains a separate scope. Keep ordinary local saving available meanwhile.

### P1 creation replay feasibility — 2026-10-03

Read-only follow-up to the recovery gate; no provider writes, backend deployment,
new runtime API or journal migration. Inspection of the installed SDK's
`SetItemRequest` confirms that it serializes the supplied item body and auth/content
headers; its ability to attach arbitrary configuration headers is not evidence
that the service implements an idempotency header. The reviewed public API does
not establish the required create-once/replay contract for this implementation.

Unity's [Cloud Code module limits](https://docs.unity.com/en-us/cloud-code/modules/reference/limits)
state that calls may use different workers and shared state need not persist.
Consequently a singleton/in-memory lock or completed-operation cache cannot be
the durable cross-worker authority. This does not exclude Cloud Code as an API
host; it requires a suitable durable storage operation beneath that host.

A temporary local model enumerated four causal schedules for each of three
abstract strategies (12 schedules total): unconditional initial creation,
unconditional batched creation plus a receipt, and an assumed atomic create-once
record. Both unconditional strategies admitted the counterexample
`initial create -> exact read-back -> successful locked update -> delayed create
replay`, ending with the older snapshot after the newer one was acknowledged.
The assumed create-once contract did not overwrite that update in these schedules.
This is a counterexample and contract sanity check only; it is not a provider,
native retry, crash-recovery or production concurrency test, and is not retained
as a permanent regression suite. Atomic execution of an unconditional batch does
not itself make the batch conditional or suppress a later replay.

Proposed trusted-operation requirement: derive the account/environment from
validated authentication, validate and bound the exact envelope, then atomically
create a candidate record containing both its immutable creation identity/hash
and its initial payload. A repeated identical create returns the original
creation outcome without rewriting the current payload; a different identity or
hash targeting the same candidate is rejected. Later conditional updates preserve
the creation identity. Outcome lookup must survive worker/process restart, and
receipt retention/deletion must not permit an old create to become new again.
Do not claim this guarantee for an operation receipt in one store followed by
an independent unconditional Cloud Save write in another store. Selecting the
storage primitive and proving its crash/concurrency behavior remain open.

At the time of this analysis, the architecture choice was pending: (a) investigate this trusted backend
contract before enabling automatic ambiguous-create recovery, or (b) deliberately
retain a client-only policy that freezes cloud mutation for ambiguous creations,
keeps local saving available, and uses separately designed explicit recovery.
Option (b) is a product availability tradeoff, not proof of automatic recovery.
No backend vendor, new dependency or deployment was selected by this analysis.
The subsequent user decision below selects the conservative recovery policy.

References used to shape the contract (not provider execution evidence):

- [Unity Player Data](https://docs.unity.com/en-us/cloud-save/concepts/player-data)
- [Unity write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks)
- [Unity anonymous identity/linking](https://docs.unity.com/en-us/authentication/anonymous-auth-and-linking)
- [PlayFab conflict units](https://learn.microsoft.com/en-us/xbox/playfab/player-progression/game-saves/conflicts)
- [Supercell account recovery experience](https://supercell.com/en/news/supercell-id-never-lose-your-game/7102/)

### Selected local and Cloud Save policy — 2026-10-03

User-approved direction after reviewing offline and server-authoritative save
models. This updates the implementation contract, not runtime behavior or provider
evidence. Continue with the existing local Save storage, UGS Authentication and
Cloud Save. PostgreSQL, Supabase and the proposed custom backend are deferred.
No service installation, deployment, provider migration or economy authority
change is part of this decision.

The intended user workflow is:

1. A local guest can play, save and load without a cloud login. That local guest
   identity is distinct from a UGS anonymous authenticated account.
2. Cloud operations require a valid authenticated session. Cross-device recovery
   additionally requires recoverable account credentials or a linked identity;
   a newly created anonymous account does not recover an old account's progress.
3. Before applying or uploading data, observe the account's cloud candidates and
   compare them with the local profile. Unavailable or incomplete cloud data is
   Unknown, never permission to upload defaults. Conflicting coherent snapshots
   require explicit selection under the existing preservation rules.
4. Persist the exact intended upload before sending it. If initial creation may
   have been submitted but its outcome is unresolved, preserve that operation
   across restart and freeze cloud mutation for the affected profile. Local
   checkpoints continue and must not replace the frozen operation's payload.
5. Reading back identical content establishes payload presence only. It does not
   authorize unlocked replay, a replacement candidate or subsequent mutable use
   of an ambiguously created candidate. Status remains unresolved until evidence
   meets the selected recovery contract; timeout or elapsed time does not clear it.

This consciously trades cloud availability after an ambiguous create for data
preservation. There is no automatic recovery or manual reset workflow established
yet. A usable explicit recovery path and its acceptance evidence remain a release
decision; this approval does not mark cloud save/load ready for release.

Next bounded implementation proposal: extend the existing profile journal with
an immutable pending operation and explicit candidate reference, preserving the
latest local checkpoint in the same atomic storage transaction. Migrate schema 1
without inventing missing cloud identity or discarding local progress. Prepare an
exact code/API/test scope before mutation; do not add a writer, autosync, login UI,
new database or service deployment to that journal slice.

Acceptance scenarios for the journal slice: reopen after submission intent;
checkpoint newer local progress while an older upload remains pending; restore
an ambiguous creation without granting resend authority; preserve state on local
persistence failure; reject foreign profile/operation acknowledgments; acknowledge
only the captured revision; and preserve valid schema-1 local saves. These are
local storage and contract checks, not proof of provider commit or device recovery.

Current evidence remains the previously recorded 51/51 reader/transport tests.
At this decision checkpoint the journal was still schema 1, and the production
cloud writer and authenticated save/load integration were unimplemented. No Unity or provider test was rerun
for this documentation-only decision update.


### P2 durable pending-upload journal — 2026-10-03

Implemented within exact scope
`e9e58c0e258f248bb3996f00617082571db4f748cd1874d50ed4d249302bb467`.
Schema 2 now preserves the newest local snapshot and one immutable pending upload
in the same Save transaction. Valid schema-1 local data and legacy acknowledgment
history remain readable; opening alone does not rewrite a file. Missing candidate
identity is explicitly unresolved and cannot be inferred from the old cloud token.
This supersedes the earlier schema-1 implementation boundary, not the historical
provider evidence or incomplete recovery gates.

`PlayerProgressLocalSession` owns journal state, and `PlayerProgressSession`
forwards cloud-journal operations through its existing single-owner gate.
Preparation captures profile/candidate/operation/snapshot identity, local revision,
bounded exact UTF-8 envelope bytes/hash and the expected full reference for updates.
Later commits, flushes and close retain those bytes even when gameplay advances.

Submission requires the original live preparation object. The journal commits
MayHaveSubmitted before issuing an opaque one-shot submission capability. Restored
or copied pending records grant no capability. Exact read-back records presence
without clearing the gate. A settled completion must match the original acquired
live submission and full payload identity. Local acknowledgment failure pins that
completion for local persistence retry; it does not allow another send. Closing
revokes unacquired submission capability, while provider draining remains the
future coordinator's responsibility. The legacy acknowledgment API cannot bypass
pending state or an explicit candidate baseline.

No cloud HTTP writer, identity flow, automatic scheduling, database, backend or
service deployment was added. This local API still trusts its future caller to
encode the captured snapshot and prove a settled provider response. It cannot
prove server commit/replay behavior. Prepared and submitted operations restored
after process loss remain blocked pending separately designed recovery.

Validation result is recorded with the current source in the coverage ledger.
The local contract tests use the actual Save envelope/checksum service with
in-memory storage and Newtonsoft serialization; existing Game regression fixtures
exercise isolated files and the Unity serializer for local save/load/handoff.
At this journal implementation checkpoint, pending-upload serialization on the
production Unity serializer remained unverified; the focused continuation below
closes that gap. Real process kill, authenticated cloud integration and physical-
device behavior remain separate gates.

Final verification: five affected assemblies compiled sequentially. Unity request
`9fca5a3ab8d04b819345173656512f1a` passed 116/116 focused Edit Mode tests, zero
compiler errors/warnings; source hash
`3b1f80dfed867661f1bd698d2899c63ded0d8088bbd8ec5b22f1b3f186aadbe7`. Journal tests 54, typed-session
tests 39, existing Game integration 4, local Load 7, profile switch 12. The initial
101/113 run exposed a nullable-record representation failure in the Unity serializer
path. Using validated zero-or-one arrays for optional records closed all 12 Game
regressions in the final run. Current-source identity and cleared automation markers
were checked; this is not evidence of cloud submission or real process termination.

Resume: this approved local journal slice is implemented and its focused tests
pass. The next incomplete stage is the authenticated manual cloud coordinator and
its codec/provider proof, with exact source scope before edits. Preserve the
conservative ambiguous-create gate and the remaining process/device boundaries;
the production-serializer continuation below is now verified. Do not add PostgreSQL
or revive the backend prototype implicitly.


### P2 production serializer and real-file proof - 2026-10-03

Exact approved scope:
`27f52ee851f4b3fd7b5f937dfb5e16e9371945582ee5cb9def38e0c7e82d7e03`.
Only the existing Game integration fixture and three documentation owners changed;
runtime source, assemblies, package configuration and production save files did not.
No UGS calls, account creation, remote writes or backend work were performed.

Seven new cases use the fixture's actual SaveModule/UnitySaveModule serializer and
file storage in isolated test directories. They verify Prepared, MayHaveSubmitted
and PayloadObserved creation intents; pending updates and complete expected cloud
references; failed local acknowledgment; and schema-1 files with/without legacy
acknowledgment history. Exact UTF-8 envelope bytes (including Vietnamese and emoji),
hashes, operation/profile/candidate/snapshot identities, revisions and newer local
progress survive close/reopen. Restored records cannot acquire send authority or
accept the prior live token. An acknowledgment write failure leaves the physical
file unchanged. Schema-1 open is read-only; the next gameplay save upgrades the
journal while retaining legacy cloud history without inventing a candidate.

Game.Tests compiled successfully. Unity request `6f82ee460b184e0ab6aa63ba0c75e272`
passed **30/30** focused Edit Mode cases: integration 11, local Load 7 and profile
handoff 12; zero compiler errors/warnings, skipped or inconclusive tests. Source
hash: `b6a4ae5b0ccadbf047dda26e51fc8e890eb1c24ead189af7f5f9363bf9bfca35`.
NUnit XML: `Library/UnityArchitect/Automation/TestResults/6f82ee460b184e0ab6aa63ba0c75e272.xml`.
Current source identity, unchanged prior runtime batch, cleared automation markers
and removal of the run's isolated test directories were verified. This is a
focused continuation of the earlier 116-case journal run, not 146 unique tests.

The pending-record production-serializer/file round-trip gate is closed for these
histories. Closing/reopening a session inside the same Unity Editor does not prove
OS termination, power loss, mobile/IL2CPP behavior or a real provider response. The
synthetic completion used by these tests is not cloud-commit evidence. Cloud codec,
authenticated manual coordination and provider/recovery proof remain unimplemented.
Next: define the bounded codec and authenticated manual flow scope while preserving
local saving and the unresolved-create gate. PostgreSQL/backend work stays deferred.


### Cloud envelope and manual account flow - design continuation, 2026-10-03

User-approved continuation of the existing protocol plan-edit scope
`9ab64f3b2785a3cb9484de755445b6082f1031042f4d3b825ec1e52cb51bdcd2`.
This section specifies the next implementation boundaries; no codec, production
sign-in, cloud writer or external-candidate load is implemented by this edit.

Current source evidence: the GET-only candidate reader returns a key, write lock
and opaque string value. The journal hashes its captured UTF-8 envelope bytes and
accepts a settled completion only through its acquired live submission. Game's
Load flow currently reloads local checkpoints or existing local profiles; it does
not authenticate or accept an external cloud candidate. The runtime Identity
folder contains the local guest store/installer; UGS sandbox tests do not supply
a production sign-in coordinator. These are separate missing consumer boundaries.

#### Envelope v1 and integrity

Cloud Save stores one envelope as a string under the existing candidate prefix.
The versioned JSON object has these explicit fields:

| Field | Meaning and validation |
| --- | --- |
| formatVersion | Integer 1; unknown versions block use rather than imply empty data. |
| profileKey | Must match the profile derived from the captured authenticated context; payload data never chooses the account. |
| candidateId | Lowercase nonempty GUID; must match the provider key suffix. |
| operationId | Lowercase nonempty GUID for this exact submission; retries never change its bytes. |
| snapshotId | Lowercase nonempty GUID for the coherent section snapshot. |
| sections | 1-128 unique sections, each with id, schemaVersion and payloadBase64; preserve opaque bytes. |
| parents | Bounded references to exact prior versions, using profile/candidate/snapshot/hash/opaque-lock fields. |
| selections | Explicit references to the exact versions shown during a conflict choice; never permission to delete them. |

Parents and selections share the existing maximum of 32 references per envelope.
Empty arrays are explicit. Repeated, foreign-profile or directly self-referencing
entries are rejected. Establishing ancestry, detecting multi-candidate cycles and
interpreting selection receipts belong to reconciliation, not successful decoding.
A parsed reference does not authorize upload, suppress a conflict or grant ownership.

Encode with fixed property order, ordinal section order, deterministic reference
ordering, invariant integer formatting, canonical padded Base64, no insignificant
whitespace and strict UTF-8. Decode with bounded streaming validation before DTO
materialization: reject duplicate/unknown properties, duplicate section IDs,
invalid identifiers/types/Base64, newer versions and exceeded depth/count/byte
budgets. Retain the exact admitted source bytes; never reserialize before computing
the hash used for read-back or the pending operation. Game's registered section
schemas, migrations and cross-section validator remain a separate required gate.

`ContentHash` is lowercase SHA-256 of the exact UTF-8 bytes of the envelope string,
before that string is escaped into the REST JSON request. It is the same boundary
used by PlayerProgressPendingUpload. Do not put this hash inside its own hashed
object. Ancestor hashes refer to other already captured envelopes. Hashes are
integrity/version identifiers, not authentication or anti-cheat proof. Across
candidates, comparing section content requires the decoded section bytes; differing
operation metadata alone can change the full-envelope hash.

Both the raw envelope byte length and its JSON-encoded string-value length must
fit 128 KiB. This reconciles the journal's raw-byte limit with the reader's encoded
value limit; escaping overhead counts. Enforce the Game profile's decoded section
budget before Base64 allocation as well. Keep the reader's existing total response,
page, item, depth and deadline budgets. Unsupported or oversized candidates make
the observation unusable; never discard them and choose a winner from the remainder.

The codec should live beside the Unity Cloud Save adapter, using its existing JSON
library and an explicit dependency on the engine-independent PlayerProgress domain.
Domain code must not gain a Unity/Newtonsoft dependency. The codec is a pure bounded
conversion: no SDK call, storage write, registration or gameplay apply. Adding its
source, tests and assembly reference is covered by the bounded implementation below.

#### Manual user flow

1. Continue playing and saving the local guest without a cloud login. A sign-in
   action establishes a valid UGS session and captures project/environment,
   authenticated subject and generation. A cached local guest ID is not sign-in.
2. Sign-in alone neither replaces gameplay data nor uploads it. Observe the cloud
   under that captured account, decode all admitted candidates and validate their
   sections. Unknown, incomplete or incompatible observations leave local progress
   usable and block cloud mutation. No defaults are uploaded on a failed read.
3. Existing cloud progress requires an explicit load decision. Preserve current
   local data, revalidate the selected cloud version and local revision, then use
   the existing route restart owner to stage, durably accept and open the selected
   profile. Add a dedicated external-candidate preparation path; do not call the
   current local-only switch method as if it already implements cloud loading.
4. Observed-empty cloud with existing guest progress requires an explicit choice
   to copy that guest progress into the authenticated profile. Keep the original
   guest save. Creating new account defaults is also explicit; a different account
   or lost anonymous credentials never imply ownership of an old local/cloud save.
5. Manual cloud Save first commits the current local gameplay state. With a fresh
   coherent observation and no unresolved conflict/operation, encode that captured
   checkpoint, persist preparation and the submission marker, acquire the one-shot
   send capability, then submit once. Existing candidates require their exact lock;
   first creation keeps the existing conservative unknown-outcome restrictions.
6. A settled, validated response can acknowledge only the captured revision.
   Local acknowledgment failure retries local persistence with the same completion.
   Timeout, cancellation, lost response or restored intent is not success: keep
   the pending operation, allow local saves and block another cloud write. Matching
   read-back alone never makes an ambiguous create safe for mutable reuse.
7. Multiple independent versions show Conflict. Never choose by timestamp, maximum
   values or account login order. Explicit conflict resolution must retain backups
   and exact selection receipts under the existing protocol before it can enable
   another upload. Until that consumer path is implemented, block the operation
   rather than expose a selection button that merely overwrites a candidate.
8. Account switching stops new operations and drains owned work before changing
   SDK identity. Reject stale-generation results. An unresolved SDK submission
   cannot be treated as canceled merely because the caller stopped waiting.

Present local durability and cloud outcome separately: Saved locally, Checking
cloud, Saved to cloud for the captured revision, Conflict, or Cloud outcome unknown.
Do not display Synced based on authentication, HTTP submission or payload presence
alone. Existing local Save/Load keeps its meaning; cloud actions must identify their
account and destination. Final UI placement follows the existing product workflow
when that integration is scoped; this design adds no Debug page or login screen.

#### Next bounded implementation and proof

Implement and test the codec first, then the captured-auth session boundary, then
manual provider coordination and external-candidate route loading. Enable each
consumer only after its gate passes; no autosync or backend/database expansion.
Codec acceptance: exact-byte/hash round trip, deterministic encoding, opaque section
preservation, malformed/duplicate/newer/foreign/key-mismatched rejection, escaping
and Base64 budget boundaries, bounded references, and agreement with the reader and
journal. A schema parser pass is not proof of valid gameplay, auth or provider writes.

Before any live write, retain a separately named sandbox account/key scope and the
settled-create/update evidence requirement. Process termination, mobile behavior,
explicit unresolved-operation recovery and retention remain open release gates.

### Cloud envelope codec v1 - implementation, 2026-10-03

Approved scope: internal Unity adapter codec, its focused Game test fixture, the
adapter-to-domain assembly reference, metadata, README and this plan. Approval
fingerprint: `6af3e11b6926fc36511acd47e56884af137aa79a69a5e41badc8bccbfb4184f9`.

Implemented the v1 fields above with deterministic encoding and exact admitted-byte
hashing. Decode checks the expected Player profile and candidate key, strict JSON
syntax/UTF-8, exact property sets, canonical Base64 and section identities. Both wire
budgets are 128 KiB, plus the caller's decoded payload limit, 128 sections, 32 combined
references, depth 16 and 8192 syntax tokens. Numeric v1 fields require integer literals;
fractions/exponents and JSON.NET extensions are rejected. Repeated candidate/snapshot
reference identities are rejected across both arrays even if hash/lock differs.

The codec retains unknown sections without claiming gameplay compatibility. It has no
storage, HTTP, account-switch or gameplay side effects. The Game fixture compares its
bytes/hash with real SaveModule journal prepare and reopen using Unity JsonUtility and
memory storage; it does not add physical termination or provider-write evidence.

Next unimplemented step remains the captured-auth session boundary, followed by manual
provider coordination and a dedicated external-candidate route-loading path. Existing
local Save/Load remains available; this codec alone does not enable cloud Save/Load.

Verification: final codec run passes 60/60 cases, request
`ec154824832e42e3a5a6d5cd69e14ac6`, source hash
`c23120c68fd6276b493103f459647932929cc48583d2d8bf624bd2fcd7d38a65`.
Both affected assemblies compile and Unity reports zero errors/warnings.
The earlier combined request `3d612b2400fe4a3890c3fe874ba76ea7` passed all
51 reader and 54 journal cases. Its only failure was the new codec test attempting
to reopen a closed session instance; the test now creates a fresh session owner and
the complete codec fixture passes. Only that fixture changed after the combined run;
the codec, reader and journal implementation remained unchanged. These are 165 distinct
passing cases across the two runs, not a single 165-case green request.

NUnit XML is under `Library/UnityArchitect/Automation/TestResults/<request>.xml`.
The final source hash and cleared automation markers were checked. Exact-path authoring,
unique metadata GUIDs and diff hygiene pass; unrelated dirty work is preserved.

### Captured authentication session boundary - implementation, 2026-10-03

Approved fingerprint:
`37d20015640729c1b23fb417e0f1a551c960b7bd7f95e5711edd5cfb23a8d478`.
Scope is exactly two internal Unity adapters and metadata, one Game test fixture and
metadata, the adapter assembly reference to the installed Authentication SDK, README
and this plan. No domain/public API or serialized data changed.

The source borrows an initialized SDK service and exact project/environment routing
context from its initialization owner. Cached PlayerId is insufficient: capture requires
signed-in and currently authorized, nonexpired state plus a nonblank token/subject.
Lifecycle events invalidate captured generations even if a later login restores the
same subject. A token-only refresh keeps identity while freezing each operation's token.
SDK capture and lifecycle methods require the main thread; reader generation callbacks
only inspect synchronized local state. Tokens are neither logged nor persisted.

The session owner blocks captures and invalidates results before draining. Every acquired
operation must stay owned until its underlying task settles; cancellation of a wait does
not release it. Account changes may proceed only after drain. Resume is explicit and
requires zero active operations; closing is permanent and unsubscribes events. Event
invalidation protects against stale results from external SDK changes but does not make
an uncoordinated external account switch safe. The future Game coordinator must own all
account changes and check the captured operation again at its result-commit boundary.

Acceptance uses a synthetic implementation of the installed SDK interface (no UGS
initialization) and a gated transport passed to the actual candidate reader. This checks
SDK property/event mapping, A-B-A, authorization loss, token refresh, thread boundaries,
close/drain ownership, and cancellation or invalidation while a request remains pending.
Live provider sign-in, initialized project/environment binding and production Game
account-switch behavior are not established by these local fixtures.

Next consumer work: Game-owned authentication/composition and manual cloud coordination,
followed by external-candidate load through the route owner. Existing guest Save/Load
continues unchanged. Cloud writes, automatic sync, login UI, backend and PostgreSQL
remain outside this slice. Process termination and mobile/provider release gates remain open.

Validation: Unity request `8dbbd4abb80e47528f0e3a9900d31fd9` passes 75/75 cases
(24 session-owner/SDK-adapter tests and 51 reader regression tests), with zero compiler
errors/warnings. Current-source hash:
`1fc499dab42e97b411a661064001ba11c3cd4b00b141e9c2d11aad81c7146c50`.
Both affected assemblies compiled sequentially before the single Unity import/test
batch. Exact source freshness, nonzero NUnit fixture counts, cleared automation markers,
unique metadata GUIDs, exact-path authoring and diff hygiene pass. All changes stay
within the nine approved paths; unrelated dirty work is preserved.

### Game login-provider selection - implementation, 2026-10-03

Approved fingerprint:
`ce6f53f762d4515be772ff1ab49060fcc5f8256b2e8ebaa7586f7f267c447374`.
This slice implements Game-owned provider metadata, configuration and choice snapshots
under `Runtime/Persistent/Identity`. It adds no Authentication module, assembly edge,
SDK package, scene registration, provider authentication or cloud operation.

`GameLoginProviderCatalog` captures the immutable metadata that Game composition
supplies for its included adapters. Each descriptor declares a stable lowercase dotted
provider ID, display name and explicit supported execution-host IDs. Provider IDs are
not an enum or a switch. Duplicate registrations/host declarations and malformed IDs
are rejected. The catalog does not discover SDKs or prove an adapter is installed;
composition must register truthful metadata and provide its readiness query.

`GameLoginProviderConfig` is a ScriptableObject available from
Create > Game > Identity > Login Provider Config. Use the default Inspector: each host
has an ID and ordered provider entries, each with an ID and enabled flag. Empty/missing
optional configuration supplies no login choices. New entries are disabled by default.
The asset stores no SDK reference, credential or session. Its public `Validate()` checks
all authored identifiers and duplicates, including disabled entries, before selection.
No config asset or Inspector window is created or edited by this implementation slice.

`GameLoginProviderSelection.Create` captures enabled IDs for the requested execution
host, validates their catalog registrations/support as a whole, then obtains an immutable
readiness result for each in authored order. Supported-but-unready choices retain an
explicit MissingConfiguration or Unavailable reason; they never become an implicit guest
login. Readiness queries must be local, side-effect-free checks; refresh selections on
relevant changes, not every frame. An availability snapshot is not authentication or
permission to load progress; the real operation must revalidate the session boundary.

The current-host mapping prioritizes `Application.isEditor` over platform, so a mobile
build target cannot enable native mobile login in Editor. Built-in player mappings cover
Android, iOS, Windows, macOS, Linux and WebGL. Additional hosts can be passed explicitly
by future composition without changing provider selection. Unknown automatic platform
mapping fails explicitly. Editor support must be declared and proved by each adapter;
synthetic descriptors in tests are not real Google/Facebook support claims.

One asset can contain Android and iOS choices, while a build only includes the adapters
for its execution host. Missing/unsupported enabled providers fail for the selected host
before any readiness query; other-host SDKs and disabled uninstalled providers are not
required. Validate each intended build's composition separately. Structural errors in any
host still invalidate the asset. Captured config/catalog/choices do not change when their
input collections, the authored asset or subsequent readiness results change.

Consumer proof uses synthetic google/facebook metadata plus a newly named provider on
a newly named host, without editing catalog/selection source. Tests cover authored order,
Unity serialization/default Inspector properties, immutable snapshots, duplicate/invalid
configuration, absent providers, unsupported hosts, explicit readiness failures and
Editor-vs-player resolution. They do not establish a real sign-in or account load.

First incomplete step: register real provider adapters and connect this Game configuration
to account presentation and the shared sign-in/out owner. Then implement authenticated
cloud observation and external-candidate Load through route restart. Provider setup,
real Editor/browser login, device login, account linking and correct cross-device saves
remain open. The previously verified session owner and codec are unchanged.

Validation: Unity request `4ff26f62b0d04b8db3e46f8f86b59219` passes 48/48 tests
(21 config cases and 27 selection cases), with zero compiler errors/warnings.
Source hash: `27f3a27c085d652ffedfb6a444ad60b7135ee257c25ae638e0967391b3a1e9d3`.
Game, Game.Editor and Game.Tests compiled sequentially before one Unity test batch.
NUnit XML: `Library/UnityArchitect/Automation/TestResults/4ff26f62b0d04b8db3e46f8f86b59219.xml`.
Exact-path authoring, source freshness, unique metadata GUIDs, diff hygiene and cleared
automation markers are verified. Changes stay within the twelve approved paths.


### Replaceable cloud read/session boundary - 2026-10-03

User-approved direction: providers authenticate through a selected account service,
and progress uses a replaceable storage adapter. Unity Authentication/Cloud Save
remain the first implementation; custom-server authentication/storage may follow.
Provider buttons remain Game-owned. Do not assume arbitrary auth/storage pairs are
compatible, or copy/migrate an account automatically when switching adapters.

First implementation slice introduces engine-independent `IPlayerProgressCloudSession`
and `IPlayerProgressCloudReadOperation`, immutable candidate/result/status types, and
public `UnityCloudSaveProgressSession` over the existing Unity reader, codec and
session owner. Public composition borrows initialized authentication/dispatcher;
SDK credentials and transport details remain private. Unity profiles explicitly
bind project, environment and Player ID. Existing profile keys/journal/envelopes
are unchanged; historical profiles are not silently remapped to this new binding.

Acceptance boundary: one captured read per operation, immutable same-profile
candidates only on a successful observation, immediate invalidation on account
change/close, and retained ownership until transport settles and the consumer
closes the operation. The consumer rechecks validity before any Game commit.
Stop/drain and permanent close cannot equate cancellation with settlement.
The operation close API itself is asynchronous and safe to repeat.

Validation: all six affected runtime/editor/test assemblies compiled sequentially.
One Unity Edit Mode group passed 188/188 tests with zero compiler errors/warnings:
24 domain result/consumer tests, 29 Unity adapter tests, and 135 existing
reader/codec/session-owner regression tests. Current-source hash and cleared
request/active markers were verified. The exact 19-path scope, authoring and eight
new unique metadata GUIDs passed checks. No unrelated baseline content changed.
Request token: `46feb60231494dc48c1b3433582d179f`.
Source hash: `f2b1c570aba12679dcf8eeebb0c340231b30f0e7c071858dc8f3025bcdc1488f`.
New fixtures are PlayerProgressCloudReadResultTests and UnityCloudSaveProgressSessionTests; Synthetic
alternative adapters demonstrate consumption without Unity SDK contracts; real
custom-server, login, device and Game account-switch workflows remain unverified.

First incomplete step after this slice: authentication command boundary and first
real Editor provider integration, then external-candidate route load and cloud
write coordination through provider-neutral contracts. No cloud writer, custom
server/database, auto-sync, scene registration or login UI is added here.


### Authentication command boundary and first UPA adapter - 2026-10-03

Implementation adds an independent Authentication module: provider-neutral
IPlayerAuthenticationService and credential-free session/result/outcome values,
UnityPlayerAuthenticationService with explicit provider registration, and
UnityPlayerAccountsSignInProvider. Custom-server auth replaces the domain service;
new login methods for Unity auth implement the Unity-layer provider contract.
No PlayerProgress/Cloud Save dependency or implicit Game registration is added.

The service serializes identity mutations, requires explicit sign-out before
switching accounts, confirms SDK authorization, clears local credentials on
logout and sanitizes operational outcomes. Canceling an active caller can return
CleanupPending while ownership remains retained. The UPA adapter waits for both
launch and callback outcome plus the UGS exchange. A late success after cancel is
cleaned up before another command may begin. Game must drain existing cloud work
before requesting auth mutation; this slice does not implement that coordinator.

SDK evidence boundary: installed UPA has no complete cancel/join API. Missing
callbacks can leave shutdown pending; launch failures without an outcome retain
recovery state. Neither timeout nor UPA SignOut is proof of settled SDK work.
Real browser account selection and cancellation recovery remain external evidence
gates. The existing UPA settings asset still has no Client ID. It is not changed.

Validation: all three new assemblies compiled sequentially, then one focused
Unity Edit Mode batch passed 49/49 tests with zero compiler errors/warnings in
UnityPlayerAuthenticationServiceTests and UnityPlayerAccountsSignInProviderTests.
Token `f1a028ad44de45d48f2aa63eb67c760f`; source hash
`28feec2765b524c897bc31dd2d37078184e55b37d6d9c4cb65e3cc436f0d0608`.
Current source identity and cleared request/active markers were verified.
The exact scope (34 files and six folders), authoring, 19 new unique metadata
GUIDs and assembly dependency boundaries passed; unrelated baseline content was
preserved.
The tests use synthetic SDK instances and controlled callback/exchange gates.

First incomplete integration step: GameFlow-owned UGS initialization, compatible
auth/cloud composition, configured provider selection and an Editor/runtime entry
point for real sign-in/out proof. Then connect external-candidate route loading and
provider-neutral cloud writes. No SDK installation, backend deployment, account
linking, cloud writes, autosync or account/data migration occurred in this slice.


## Game account UI integration (2026-10-03)

Approved scope fingerprint:
`04b9f29d31adfe90cf9eeba245361a89449010288b8113cabe95bbd2b44acdc4`.

Implemented: Settings opens an account subpanel using shared controls and MVP.
Provider choices follow GameLoginProviderConfig, with the first UPA choice enabled
for Editor only. The generic Unity runtime does not require UPA's Client ID for
other provider factories; the Game composition checks that requirement for UPA.
No SDK initialization is started when the selected host has no enabled providers. Authentication initialization is started by its own GameFlow step
after local guest progress is opened. A persistent Game owner retains initialization,
commands and shutdown; unavailable account services leave local play usable.
Missing Client ID disables the choice with its configuration reason.

Every requested sign-in/out checkpoints current local progress first. Checkpoint
failure prevents the identity command. Existing sign-in requires explicit logout
before another account. This slice keeps the current progress profile unchanged:
authentication identity and currently loaded local progress are displayed as separate
concerns. No guest upload, cloud load/apply, linking or implicit profile migration.
Closing the account panel cancels its attempt intent; unsettled SDK work remains
owned and blocks another attempt. The UPA missing-callback shutdown limitation
still applies. A one-second visible-panel refresh observes expiry and SDK cleanup;
there is no per-frame polling. Allocation/performance on a device remains unmeasured.

The Unity runtime refuses an already initialized/initializing foreign global SDK
owner, validates project identity at startup, and checks the SDK's authenticated
environment ID before exposing sign-in. It uses the installed Core SDK's public
IEnvironmentId component in its Internal namespace; package changes require
revalidation. At this initial UI checkpoint, Editor composition compared a game-owned
Client ID with SDK settings. The configuration simplification below supersedes that
duplicate-input design; the SDK-owned Client ID remains blank.

Verification for this slice is recorded below. Real browser
login and account picker behavior remain unverified until valid UPA configuration
is supplied. The next implementation is cloud save/load coordination and explicit
progress application, followed by authorized Player ID lookup. No database/server
or additional native provider is introduced here.


Production-host checkpoint: the attempted Settings popup Play Mode test timed out
while entering that host and produced no complete NUnit report. The successful
Edit Mode prefab proof uses explicit activation callbacks; real pointer interaction,
layout and browser login remain unverified. Account UI target is 60 FPS / 16.7 ms,
with device measurements pending. Do not substitute the simulated proof for this
checkpoint when resuming cloud progress integration.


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

User approved using Unity's linked project and SDK settings instead of entering
IDs again. UnityPlayerAuthenticationConfig now contains only environmentName.
Project identity is captured from the host's linked Unity project; the UPA adapter
reads the SDK-owned Resources settings through Unity serialization. The SDK Editor
can synchronize Client ID when refreshing configured identity providers. No SDK
settings, Dashboard provider or credentials were changed by this implementation.

UGS initialization selects the environment name; after successful authorization,
the authentication service resolves the SDK's actual environment ID and pins it
for this service lifetime. It rejects absent/invalid IDs and scope changes before
publishing an account; the runtime also checks project/SDK session correspondence.
Tests cover late environment availability, environment changes before commit and
between accounts, linked-project changes and missing SDK configuration. Existing
explicit environment constructor remains supported. Player saves are unchanged.

The setup path is now link project, configure/refresh the UPA provider in Services,
choose an existing environment name and enable the provider for the host. Missing
configuration directs the user to Unity settings and leaves local play usable.
The default sandbox name has not been attested against Dashboard; actual provider
configuration, browser login, Game view interaction and cloud progress remain open.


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


### Cloud owns login configuration — approved migration (2026-10-04)

User correction: choose a cloud first; each cloud lists its supported reusable login
assets and owns authority-specific exchange and storage. The global login choice
asset and independent installer authentication field are replaced by a single
PlayerProgressCloudSelectionConfig reference. The selected UnityCloudConfig owns
its login asset references and Unity environment config; the first UPA login asset
is enabled for Editor. The cloud Inspector reports unsupported combinations.

Neutral login credential acquisition is now separate from UGS exchange. The selected
cloud constructs authentication and a lazy read-backend factory; Game registers the
result as the cloud session and drains owned reads before account mutations. The
same login asset may be reused by two cloud configs without sharing runtime sessions.
Configuration selection is captured per application lifetime; editing it is not a
live migration or permission to copy progress. No cloud writer, custom deployment,
Google/Facebook SDK, account linking or automatic load/upload is added.

Prior scene-registration regression result was recovered from the owning bridge:
13/13 GamePlayerAccountServiceTests passed under token cf482cb0634c4e36bcbec937c7c3f994.
This establishes the repaired imported scene at that source checkpoint, not the
previous timed-out Play Mode or full pointer-flow tests. Those host gates remain open
until fresh production-host evidence is obtained for this migration.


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

### Approved account/cloud workflow update — 2026-10-04

This slice supersedes the earlier reader-only Game integration and the no-auto-save
exclusion. User approval is bound to exact scope
`6f64a13c6f3fcaee9685a966e7bf45922ffb714c5b3815a4f5bb4aabcb7f83ca`.
The user explicitly requires confirmation before every cloud **application**,
including a new device, and restart through the configured **InitialRoute**, not
a hard-coded Menu destination. ApplicationRoutingConfig currently selects
MenuRoute as its InitialRoute; this slice respects that composition and does not
change the configured route asset.

- Root selection is renamed to PlayerCloudConfig with original script/asset GUIDs.
  Each cloud owns reusable provider references plus enabled platform checkboxes.
  Legacy provider arrays remain readable; the current Unity cloud asset uses the
  new entries. Provider brand IDs remain extensible.
- The Unity authentication Inspector lists cached environments through the installed
  public Unity Services Editor API. Explicit Refresh fetches the project list;
  selecting a value changes only the serialized asset, not global Services settings.
  Unknown/offline selections remain visible and are not silently replaced.
- Sign-in triggers a complete read. One compatible cloud candidate prompts for
  load; multiple candidates block mutation; failed/incomplete reads never mean empty.
  Deferring is persisted per account and local profile. Manual Load rechecks and
  reopens the decision; elapsed time never grants cloud-write permission.
- Confirmed load rechecks the exact cloud reference and local session/revision.
  Unique durable local backups precede import. Pending upload journals cannot be
  replaced. Route restart owns suspension, release, import and rebuilding its
  configured InitialRoute. Interrupted accepted reloads retain recovery ownership.
- Empty-cloud first save requires explicit confirmation, preserves the guest,
  binds a separate player profile, and refuses copying another account's data.
- Manual/automatic cloud Save first checkpoints locally, rechecks cloud, writes
  once using the durable submission capability, and acknowledges only the captured
  revision after a settled response. Existing keys require the exact write lock.
  Unknown/rejected/conflicting submissions conservatively retain pending bytes and
  block further cloud mutation; matching readback alone cannot acknowledge them.
- Auto Save Cloud defaults off, with a 60-second configured interval; enabled
  intervals must be 5–86400 seconds. It starts only for an accepted Ready profile,
  does not overlap manual work, and skips unchanged progress. This is not a new
  independent local auto-save timer. Existing local persistence/manual Save remains.
- Account UI hides provider buttons after sign-in and exposes distinct local/cloud
  Save, explicit load/initial-save confirmations, Later, Retry and sign-out. Login
  cancellation ends the user's attempt; unsettled SDK ownership still blocks a
  competing login. The installed UPA API has no public cancel/join primitive for a
  browser closed without a terminal callback. Real browser cancellation/recovery
  remains an explicit provider acceptance gate; no timeout fabricates settlement.

The writer's POST endpoint and settled response follow the installed Cloud Save
SDK and official write-lock contract:
https://docs.unity.com/en-us/cloud-save/concepts/write-locks
https://docs.unity.com/en-us/oas-cloud-save/1.0.0
Initial creation uses a unique candidate key. Competing devices may create
independent candidates; the next full read reports conflict rather than selecting
one or overwriting another. Conflict resolution UI, ambiguous-write recovery after
process loss, backup retention policy, real sandbox writes and physical-device
acceptance remain release gates. No real player cloud writes are part of these tests.

Implementation is present. Source-bound final automated and production-host results
are recorded below when available; this section alone is not a completion claim.


Resumed automated validation (2026-10-04): **426/426** Unity Edit Mode cases
passed, with no compiler errors/warnings, failures, skipped or inconclusive cases.
Token `70ce80cdd0b64d5fb1b679478551c2d2`; bound source hash
`906132bc8d560756bb01752ae8a2fa0b8627cb1d7e126b496be6223f6bcaade4`.
The 19 fixtures include authentication cancellation/drain, account separation,
cloud-read failures, deferred decisions, changed local/remote versions, backup and
route failures, one-shot writes, local-ack recovery and auto-save consent. Actual
local files are isolated test storage; external cloud operations use controlled
transports. This evidence does not establish real provider or two-device behavior.


Final Play Mode validation (2026-10-04): **2/2** passed with zero compiler
errors/warnings and no skipped/inconclusive cases. Token
`658b8ccc84dd47608ba67928c8a163fc`; source hash
`794f14b0553694f38d8e638b3d1c243969b6cbb3ac1ccefda34839278e1d7e48`.
The startup and complete Settings/account-panel interaction use the real application
composition. The pointer fixture follows the serialized Menu button and dispatches
through EventSystem in the player Update loop; an Edit Mode continuation had read
a different viewport from the Canvas. No runtime layout workaround was added.
Popup reuse, localization and shutdown also pass. Runtime sources and the 19 prior
regression fixtures did not change after their 426-case pass. Real provider login,
confirmed cloud import through the live application on two devices, cancellation
of an externally closed browser and process-loss recovery remain unverified.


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

## R6P: conditional update recovery boundary (2026-10-05)

A lost response to an existing-candidate conditional update can now be reconciled
through the optional IPlayerProgressConditionalUpdateRecoveryOperation capability.
The trusted adapter must certify its own completed, current read: one exact pending
operation, profile, candidate, snapshot and envelope hash, the original parent, no
merge selections, and a write lock different from the expected base. It must also
guarantee that a delayed write with the old lock cannot replace that observed or a
later version. Unity's documented write-lock conflict semantics support this design;
the recovery interpretation is a project inference verified with controlled transport.
See [Unity write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks).

This is a narrow refinement of the conservative unknown-upload policy above.
Ordinary read-back and ObserveUploadAsync remain non-acknowledging. Unconditional
initial creation remains excluded: delayed duplicate creation may overwrite a newer
value. Providers without this optional capability retain normal login/save/load,
while uncertain submissions remain blocked until another supported recovery exists.

ReconcileConditionalUploadAsync verifies the proof against the journal and persists
acknowledgement of the frozen upload revision, preserving newer durable and dirty
local progress. It also supports a reopened journal. This is a historical receipt,
not permission to overwrite cloud state: subsequent saves still check their baseline.
Local persistence failure retains Recovery and account-change protection; retry only
commits the local proof and checks cloud again. No recovery path resends a write.
The existing account Check action is visible for Unknown so users can request this
observation. Real UGS delivery, physical UI/device input and OS-kill behavior require
separate evidence; controlled tests do not close those boundaries.

## R6Q: release live preparation when submission cannot begin

CancelPreparedUploadAsync is available on local and typed sessions. It accepts
only the exact live preparation still owned by the current journal, while its state
is Prepared. The same gate serializes cancellation and BeginUploadSubmissionAsync;
only one may consume that preparation. Clearing the intent is persisted before
releasing ownership. Failed persistence permits retry and leaves newer local data
and the existing cloud baseline intact. A copied/restored preparation or one that
already became MayHaveSubmitted/PayloadObserved cannot use this API.

Game retains preparation ownership between PrepareUploadAsync and successful begin.
If begin fails or is canceled, it attempts local cleanup independently of the caller's
canceled token. Cleanup failure keeps Recovery and blocks account changes until
local retry completes. Primary begin diagnostics are preserved and cleanup failure
is reported separately as LocalPersistence. Successful cleanup does not acknowledge
a cloud save; a fresh cloud check precedes another user save. Existing R6O/R6P
submission and conditional-update recovery retain their separate authority.

This path covers the current live owner only. Restart recovery of a persisted
Prepared intent, uncertain initial cloud creation, real-provider delivery and
OS-kill outcomes remain separate checkpoints. No serialized schema changes,
provider switches, cloud deletions or recovery uploads are introduced.

## R6R: real sandbox save/load acceptance (2026-10-05)

The explicit CloudSave_WhenGameDataRestored_VerifiesWholeSnapshotAndAccountIsolation
test now uses GamePlayerCloudProgressService, the registered Game settings/progress
model, production UnityCloudSaveProgressSession and its real HTTP transport against
the linked project's sandbox. Existing A/B SDK credentials are restored with account
creation disabled. The fixture exposes the actual SDK subject to the Game coordinator
through a test authentication bridge; this is not provider login-button evidence.

The run refuses existing production-prefix progress candidates before any write.
It writes one new candidate on A, updates it using its cloud baseline, then removes
only its isolated test local directory. A fresh local owner defers cloud loading
without applying or overwriting data, explicitly accepts restore, and compares every
registered section's schema and payload. Separate assertions check language, master/
music/sound volume, quality, vibration, mission sequence and reward balance. B is
read-only and must not expose A's candidate. Restored A and a subsequent local restart
retain the accepted progress without another unchanged-cloud prompt. The cloud write
lock remains unchanged through defer, restore and an unchanged save.

Real run d5571a3dc0554b88832db0b7f25afa93 passed 1/1 with zero compiler diagnostics.
Source hash: a84e55fb3219c210b4b377c4551b1229675f6fbc00971c9ed5cfa3c30b50932a.
The candidate remains on sandbox A; no remote cleanup was performed. Its non-secret
candidate ID is retained in the Editor session under
UnityArchitect.Tests.CloudSaveAcceptance.Candidate. Do not rerun creation against
that account expecting an empty namespace or reset it automatically.

The route replacement callback in this real-cloud test is controlled; real Init and
Settings/EventSystem behavior is checked separately by the existing startup scenario.
Fresh isolated local installation is not evidence of physically clicking Save
Manager's Clear All button. Mobile login UI, actual second device, network packet
loss, OS kill and performance remain separate boundaries. These do not require new
runtime APIs or further rare-recovery expansion to close the bounded core workflow.

## Editor Player ID lookup and local QA copy (2026-10-06)

> Historical evidence, superseded on 2026-10-10: the Game Editor lookup
> interface, registry, controller, Unity adapter and their dedicated tests were
> removed. The Manager now authors configuration only. Runtime QA lookup/copy
> remains in the game dialog; the reusable platform read-only session is retained.


The Player Progress Manager now separates cloud configuration, provider-owned
lookup access, observed snapshots and runtime QA actions. Enter a Player ID and
fetch snapshots. Explicitly choose a candidate before applying it; absence or
failure never becomes usable empty progress. Changing ID, config, environment or
credentials invalidates the preview; canceled and late requests cannot revive it.
Lookup cleanup drains before another request or Editor-owned resources close.

`IPlayerProgressEditorLookupProvider` is an Editor-only adapter contract. A cached
registry discovers public concrete parameterless adapters and rejects multiple
matches. A future cloud implements that contract without editing the Manager or
QA flow. The existing Unity cloud adapter is concrete; an alternate controlled
provider exercises the shared consumer in tests, not a claim of deployed backend
support.

Unity lookup requires the linked project, a discovered environment and an
authorized short-lived bearer read token. This token stays masked in memory; it
is not saved to an asset, EditorPrefs, a file or a client build. Provision read
access externally using the provider documentation. Player ID alone cannot read
another player's protected cloud data. The read-only session reuses candidate
pagination, provider budgets, complete envelope verification and decoding; it
does not use the game's authentication session and exposes no writer capability.

In Play Mode, start the game from Bootstrap, connect the running game, fetch and
choose a snapshot, then use **Use local copy and restart Init**. The normal progress
owner validates the whole snapshot before staging, preserves current progress and
creates a distinct `QaCopy` profile with a new snapshot ID. The existing route
restart owns teardown, apply and Init entry. Source Player ID and snapshot ID stay
in transient QA provenance. **Exit QA and restore previous profile** uses the same
route. A failed committed route offers **Retry QA transition**. Startup receipts
retain the exact previous profile so restarting the app does not resume a QA copy;
shutdown also restores startup intent. An account switch cannot cause QA exit to
replace the newly selected account.

Verification boundary: local compilation and focused controlled-provider, real
local-file, ownership, cancellation and route-callback tests establish their
bounded contracts. The live arbitrary-player Unity request needs configured
read access. The production game route, real UI button interaction and target
device remain separate acceptance observations; helper tests cannot establish
those outcomes.

Current-source local verification passed 112/112 tests across the lookup controller,
QA service, progress integration, local load flow, Unity cloud session and Manager
Editor fixtures; no skipped/inconclusive results and zero compiler errors/warnings.
The four affected assemblies compiled sequentially. Request `439576fb23854fd8bac6261b31cb194f`
binds source hash `5f259fa1543ec20425991e51455f70138977e90e9df293399f0cb2c7d745abd1`.

QA staging uses the local checkpoint path for `QaCopy`, preserving the existing
cloud-import rule that only authenticated player profiles may use that path.
Settings and mission progress round-trip together; account navigation abandons
obsolete QA return intent before another copy is entered. The cache authoring test
uses its explicit refresh because the runner did not deliver the queued Editor
callback in that coroutine. Actual deferred UI refresh remains an interactive
Editor observation, not a claim established by that helper.

## Runtime dialog player lookup

Modules > Player Progress now includes Player ID, Fetch player data, explicit
snapshot choice, Use player copy, Exit player copy and recovery retry. The
provider-neutral service invalidates results after ID or cloud-caller changes,
cancels obsolete reads and drains ownership before shutdown. Apply uses the
existing distinct QA namespace and Init route owner; normal account ownership
and original local progress remain intact. Ordinary game features have no new
QA restrictions.

Each cloud config exposes an optional Lookup Provider asset reference. Create a
Unity asset through Create > Game > Cloud > Lookup > Unity Cloud Code, configure
Script Name, then drag it into the cloud's Lookup Provider field. The asset is the only lookup configuration source.
Removing it disables lookup while normal login/save/load remains available.
Unity Cloud Config has no inline Script Name field or legacy fallback.

To add another implementation, derive a configuration asset from
PlayerProgressLookupConfig, validate the owning cloud and return a fresh
IPlayerProgressQaLookupProvider from CreateProvider. The asset stores settings;
the provider owns requests, credentials and shutdown. The existing dialog,
complete snapshot selection, local QA copy and Init flow need no provider-specific
changes. The default serialized Inspector supports object selection and Undo.
Unity Cloud Code assets accept Unity cloud configs and capture their capacity
and timing settings. Other assets define their own compatibility and access.

For the Unity Cloud Code implementation, device cross-player reads require deploying the
readonly Cloud Code gateway and configuring its server-owned protected caller
grant. No privileged credential is embedded in the build. See
`Tools/UnityArchitect.PlayerProgressQa/README.md` for server capacity policy,
deployment and device acceptance. Local compilation/tests do not close deployed
cloud access or physical device keyboard/network/Init acceptance gates.

Runtime-dialog local verification: 166/166 focused Edit Mode tests passed,
0 skipped/inconclusive and 0 compiler errors/warnings. Current source token
`32377300042d4c89bbd146627ab9911a`, hash
`f309c9f7b6edc06c7556ce9b0710efdbc6b328f184cdfc64f50e71e198edc823`.
Eight gateway node tests passed. Four affected/downstream assemblies compiled
sequentially. The first 165/166 run was superseded after its assertion assumed
section ordering instead of selecting by section ID. Deployment/device gates
above remain open.

### Provider ownership clarification

The runtime dialog accepts a Player ID and delegates to the selected cloud's
`IPlayerProgressQaLookupProvider`. The common service does not require a login,
endpoint, Unity SDK or a particular transport; `UnavailableReason` and opaque
`ContextId` belong to the provider. Each provider resolves its own identifier,
checks access, loads and validates complete data, and returns the common cloud
observation. The common UI owns selection and local QA apply/exit via Init.

Cloud Code is the current Unity adapter implementation only. It is not a
project-wide requirement or a prerequisite for another cloud provider. Cloud
specific configuration stays on the owning cloud config. No backend deployment
is performed by this local review.

Review corrections: generic failures no longer instruct every provider to check
an endpoint; pre-canceled requests do not call the provider or discard an
existing result; repeated shutdown shares one drain/close operation. Regression
cases include providers needing no login and no authentication context.

Provider-boundary review verification: 29/29 focused lookup, runtime-dialog
and QA session cases passed; 0 skipped/inconclusive and 0 compiler
errors/warnings. Token `21ee3ed1bc8248a897904ac205deda4b`; current-source hash
`5fc13d963229d6e7bf38bd77315a0617ff477dfdac9792ba5dcf86290ad37f4f`.
Four affected/downstream assemblies compiled. This supersedes the earlier
evidence for the changed generic lookup lifecycle; unchanged provider and
decoder checks retain their narrower historical evidence. Actual cloud/device
acceptance remains open.

### Lookup asset composition verification — 2026-10-10

Added optional cloud-owned PlayerProgressLookupConfig assets and the concrete
UnityCloudCodeProgressLookupConfig. Existing runtime interface, dialog and QA
apply/Init path remain unchanged. Explicit asset selection takes precedence;
legacy inline Unity routing was retained at that point and has since been removed.

Sequential Game, Game.Editor and Game.Tests compilation passed. Unity ran 72/72
focused configuration, lookup, dialog and QA session tests with zero compiler
errors/warnings. Request e9c48749bcd54d0cb88951e8dfe2987e binds Assets source hash
8be67a2f1b9e55c30d687d7367118b2c3eb5f98b16eac99ab22f4b629e45720e.
Serialized assignment and Undo are tested; physical Inspector drag/drop,
deployed Cloud Code and device interaction remain distinct acceptance gates.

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
