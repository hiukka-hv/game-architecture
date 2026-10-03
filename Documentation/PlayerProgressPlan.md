# Player Progress Implementation Plan

## Status and scope

Owner: Identity and PlayerProgress campaign. Decision date: 2026-09-30.
This is a hand-authored implementation contract, not generated API documentation
or evidence that the proposed runtime already exists.

- P0: design and current-data inventory completed; implementation is pending.
- P1: SDK packages resolved locally, API feasibility inspected and Unity compile
  verification passed. The real Authentication sandbox probe passed initialization,
  two-profile sign-in/out and restore. The real Cloud Save probe passed locked
  updates, stale/concurrent conflict handling and A/B key visibility. It confirmed
  that omitted-lock writes can overwrite existing data; safe initial creation,
  timeout/session-binding and platform sign-in proof remain pending. The approved
  October 2 candidate-preserving alternative below is a bounded probe, not a
  completed replacement protocol. See below.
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
- Cloud store: read a complete snapshot with an opaque revision; create only if
  absent; update against an expected revision. No unconditional-write default.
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

Cloud knowledge has three distinct outcomes: Present, ConfirmedAbsent, Unknown.
Unknown includes offline, timeout, unauthorized, rate limit and service failure;
none authorizes a new default upload. Local dirty and cloud freshness are separate
from authentication success.

| Local / cloud state | Required outcome |
| --- | --- |
| Fresh install / existing cloud | Validate and load cloud before opening upload. |
| Fresh install / cloud unknown | No default upload. Offer retry or a clearly separate offline guest profile. |
| No progress / confirmed absent | Initialize defaults; first write must protect concurrent creation. |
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

Keep Data focused on key search and value editing. Modules > Player Progress owns
the profile header, progress status and contextual save/load/recovery actions;
add sync/conflict details only when those capabilities exist. Native player
sign-in/out UI remains separate where needed; do not require Diagnostics for
normal player authentication. Phone usability is a production-host checkpoint.

Actions: Save local, Sync now, Load cloud, import/export, retrieve snapshot by
Player ID (only when authorized), inspect/edit registered data, exit QA profile.
Unsupported actions are disabled with a reason; do not add an empty page for
every module or provider.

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

Also block production side effects through capability boundaries (rewards,
leaderboards, achievements, purchase fulfillment and analytics as appropriate).
If the selected integration cannot establish isolation, refuse the corresponding
QA action; a UI badge or a client Sandbox flag is not a security boundary.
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

P1 capability proof still requires a named authorized test environment and remains
pending. The user authorized continuing the plan: independent P2-A local isolation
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
isolation. Candidate preservation is still unverified.
No runtime cloud contract, gameplay code or autosync is changed by this slice.
Before adopting the protocol, define and verify candidate identity across restart,
reinstall and cloned local data; bounded payload/count budgets; discovery during
concurrent writes; lineage and conflict selection; late writers; safe retention;
and cancellation/auth-session ownership. Listing keys is not proof of an atomic
view of all candidates. No partial listing may authorize destructive resolution.
Do not introduce one new key for every autosave or silently delete unresolved data.

References used to shape the contract (not provider execution evidence):

- [Unity Player Data](https://docs.unity.com/en-us/cloud-save/concepts/player-data)
- [Unity write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks)
- [Unity anonymous identity/linking](https://docs.unity.com/en-us/authentication/anonymous-auth-and-linking)
- [PlayFab conflict units](https://learn.microsoft.com/en-us/xbox/playfab/player-progression/game-saves/conflicts)
- [Supercell account recovery experience](https://supercell.com/en/news/supercell-id-never-lose-your-game/7102/)
