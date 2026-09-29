# Player Progress Implementation Plan

## Status and scope

Owner: Identity and PlayerProgress campaign. Decision date: 2026-09-30.
This is a hand-authored implementation contract, not generated API documentation
or evidence that the proposed runtime already exists.

- P0: design and current-data inventory completed; implementation is pending.
- P1: local preflight completed; real provider proof is pending an authorized
  test project/environment and its access/setup.
- P2-P6: not started. Do not treat pending work as runtime-verified.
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
| Diagnostics Data | Status, actions and QA workflow | Data ownership or admin secrets |

Provisional interfaces (names are finalized with P1 evidence, not pre-generated):

- Identity service/provider: restore session, sign in, sign out, link/unlink only
  if supported, query available methods. Do not fabricate a universal credential
  DTO for every platform; platform acquisition stays in provider-owned adapters.
- Progress service: open profile, checkpoint locally, sync, refresh cloud,
  request a safe restore, resolve an explicit conflict, close profile.
- Cloud store: read a complete snapshot with an opaque revision; create only if
  absent; update against an expected revision. No unconditional-write default.
- Game progress binding: validate/capture/apply registered data sections as one
  coherent progress unit. Keep feature runtime owners, not duplicate live state.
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

Apply is a lifecycle operation: quiesce mutation, validate/migrate a copy,
prepare owners, then commit the active snapshot. If cross-owner atomic apply is
not supported, rebuild the progress session at a safe route boundary. On failure,
keep the previous recoverable snapshot and block gameplay entry until recovery;
never continue with partly old and partly new owner state.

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

Extend the existing Data page with a compact account/environment/profile header,
sync status, pending/conflict/error details and contextual actions. Native player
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

Next safe action: P1 capability proof in a named authorized test environment.
Until that is available, local inspection/documentation may continue but P1 must
remain pending. Do not claim replaceable providers or multi-device recovery from
an interface or anonymous-only demo. Preserve old saves and routing changes.

Deferred: scene-navigation frame optimization, production economy/backend,
arbitrary JSON merge, bulk existing-save migration, full admin editor, additional
real cloud providers and automatic backend migration. A supplied Player ID alone
does not grant administrative access.

References used to shape the contract (not provider execution evidence):

- [Unity Player Data](https://docs.unity.com/en-us/cloud-save/concepts/player-data)
- [Unity write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks)
- [Unity anonymous identity/linking](https://docs.unity.com/en-us/authentication/anonymous-auth-and-linking)
- [PlayFab conflict units](https://learn.microsoft.com/en-us/xbox/playfab/player-progression/game-saves/conflicts)
- [Supercell account recovery experience](https://supercell.com/en/news/supercell-id-never-lose-your-game/7102/)
