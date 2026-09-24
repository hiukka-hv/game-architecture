---
knowledgeType: plan
topics: foundation verification, campaign sequencing, public api coverage
scope: foundation phase 1a verification campaigns
claimState: approved
confidence: high
verifiedAt: 2026-09-04
evidence: approved campaign order, completion gates, coverage ledger, and dated validation history
freshness: policy-bound
invalidatedBy: an approved campaign scope, order, obligation, completion gate, or closure change
---

# Foundation Module Verification Campaign Plan

## Status and current checkpoint

This is the canonical execution plan for campaign scope, order, obligations,
completion gates, and detailed evidence history. Keep it until every campaign
is complete. Archive or remove it only after the user confirms the complete
plan has finished.

Use the compact
[Foundation module verification checkpoint](foundation-module-verification-checkpoint.md)
to select or resume the first incomplete Work Order. Update that checkpoint
only after validated progress. Read this full plan when changing campaign
design, reviewing detailed evidence history, or applying a completion gate.
Status blocks below remain source-bound historical evidence and must not be
treated as proof that the current working tree or Editor state is fresh.

The [public API verification standard](public-api-verification-standard.md)
defines evidence and completion. The
[coverage ledger](module-public-api-coverage-ledger.md) records verified facts.
This plan owns execution order, real-task scope, integration flows, and change
control; it does not duplicate per-module evidence.

## Goal

Verify all 27 reusable modules through useful Game-owned vertical slices while
covering every project-authored public and protected API. A real task is the
integration spine, not a substitute for negative, lifecycle, Editor, provider,
or device evidence that the happy path cannot establish.

Do not create one trivial test per member. One cohesive test or consumer flow
may cover several related members when the evidence mapping identifies every
signature it proves. Registration, compilation, test-file presence, and raw
coverage percentages never prove behavior by themselves.

## Evidence Model

Every owned public or protected API must map to at least one current evidence
record before its module completes:

- contract behavior and validation;
- initialization, cancellation, retry, shutdown, and disposal;
- Unity integration, serialization, main-thread, scene, input, or Addressable
  behavior;
- Editor authoring, discovery, validation, Undo, idempotence, and Play Mode
  safety;
- provider simulation;
- target-device, sandbox, store, platform-console, or SDK checkpoint;
- owning-contract evidence for passive immutable values or simple accessors.

The evidence matrix identifies APIs by assembly, fully qualified type, and
stable member signature. It records the evidence class, fixture or real flow,
current-source identity, outcome, and any explicit device boundary. An API
surface change invalidates only its affected evidence and dependents.

## Per-Campaign Working Loop

For each campaign:

1. Inventory the primary modules' complete owned public and protected surface.
2. Map fresh existing evidence before proposing new tests.
3. Audit responsibility, naming, ownership, dependency direction, lifecycle,
   adoption, Editor workflow, and module composition.
4. Design the smallest complete Game-owned task that exercises the modules
   together.
5. Identify API paths the real task cannot prove and add focused evidence only
   for those gaps.
6. Produce one bounded Work Order with exact paths, negative scope, affected
   assemblies, manual boundaries, validation, and SHA-256 approval fingerprint.
7. Implement only the approved paths.
8. Compile affected generated projects sequentially and run focused module and
   campaign integration tests against current imported source.
9. Run Play Mode, provider, external, or device checkpoints only where the
   behavior requires them.
10. Reconcile every primary module API in the coverage ledger and leave any
    unresolved boundary explicit.
11. Mark the campaign complete only when its completion gate passes.

## Campaign 0 — API Inventory and Evidence Mapping

### Outcome

Create a deterministic inventory and evidence matrix before broad feature
mutation. Reuse all current verified evidence and expose actual gaps instead of
assuming that test presence equals coverage.

### Foundation areas

- Core
- Platforms.Unity.Bootstrap
- GameFlow
- Application shell

These are Foundation or Game composition areas, not part of the 27 reusable
module count. Core already has local runtime verification. Bootstrap and
GameFlow retain their explicit device-pending boundaries. The Application
shell remains open until the complete reference flow passes.

### Progress

Campaign 0A completed the deterministic member-level baseline. The canonical
[Foundation public API inventory](foundation-public-api-inventory.json) covers
91 project-authored product assemblies, 680 accessible public types, and 3,589
type or member entries. Eighty-nine assemblies use current compiled metadata.
The two Google AdMob assemblies are disabled by their optional SDK define and
therefore use an explicit source-declaration fallback; their provider behavior
and compiled compatibility remain pending rather than inferred.

The current API-surface fingerprint is
`4ad180bafdcd036d3641fddf1d5611a9edbb0771e1b650b4c86879019d216ccf`.
The inventory tool checks source, scope, and API fingerprint drift and fails
closed for an unexplained missing required assembly. Inventory proves surface
identity only. It does not promote a module or establish behavior.

Campaign 0B1 completed the deterministic
[evidence-candidate map](foundation-public-api-evidence-candidates.json). It
reconciles all 3,589 stable API identifiers exactly once against 26 Unity test
assemblies and three Game-owned consumer assemblies. Twenty-five test
assemblies and all three consumer assemblies are current; the SDK-gated AdMob
test assembly is explicitly missing. The current map contains 1,225 fresh
compiled-reference candidates, 655 passive owning-contract review candidates,
86 provider or source-fallback pending entries, 1,623 entries with no compiled
candidate, and no stale evidence assembly. It assigns zero semantic, verified,
or not-applicable decisions.

The candidate-map fingerprint is
`d9557bb0337f40ad14c0dea319fa003ed149498452b0e51918a57f640ae7e0bb`.
Compiled references prove navigation and availability only, not behavior.

Campaign 0B2A completed the
[27-module readiness matrix](foundation-module-readiness-matrix.md). It
classifies every reusable module by adoption category, records its minimum
setup and tooling decision, reconciles its candidate counts, and exposes the
Campaign 1 foundation and composition blockers. It does not assign semantic
evidence or promote any module.

Campaign 0B2B is complete. It turned the first Campaign 1 blocker into the
bounded, approved, and validated Slice A Work Order. Semantic evidence review
remains part of each owning campaign: candidates must be checked against
current test semantics and ledger evidence, assigned an applicable evidence
class and owner, and classified as verified, missing, device-pending, or
not-applicable before that module completes.

### Required output

- exact API signature inventory per project-authored assembly;
- evidence class and evidence owner for every signature;
- stable API-surface fingerprint and drift report;
- fresh, stale, missing, device-pending, and not-applicable classifications;
- module adoption category and shortest working setup path;
- unresolved naming, ownership, dependency, lifecycle, or tool blockers;
- no automatic promotion based only on reflection, compilation, registration,
  or coverage percentage.

## Campaign 1 — Real Settings Feature

### Entry gate and execution slices

The readiness review found two concrete prerequisites. Slice A completed the
reusable value-control foundation. Slice B completed the Game-owned Menu
composition: one local scene scope, one UI Navigation installer, one resident
screen, one UI scope, and one localization scope now form the application
presentation boundary. The installer auto-discovers same-root resident screens
while retaining explicit Additional Targets for non-hierarchical composition.

Execute Campaign 1 in these bounded slices:

These slices remain inside the current Foundation **Phase 1A module
verification**. They are not the later Phase 1B module-attachment stage.

1. **Campaign 1 / Slice A — reusable controls (complete):** package-neutral
   Slider and Toggle contracts, current UGUI adapters, and Game-owned neutral
   prefab atoms. Labeled consumers compose the shared localized-text prefab.
2. **Campaign 1 / Slice B — Menu composition (complete):** Game-owned UI
   Navigation, resident screen, UI scope, and localization scope composition at
   the Menu application boundary, with automatic same-root screen discovery.
3. **Campaign 1 / Slice C — Settings feature (complete):** the Game-owned
   Addressable popup, Menu and Settings presenters/binders, persistence
   notifications, shared prefab composition, localization catalog, and
   KeepAlive navigation flow are implemented and verified.
4. **Campaign 1 / Slice D — assurance (complete locally, device checkpoints
   deferred):** close remaining contract,
   negative, lifecycle, integration, Play Mode, and target-device evidence
   required by each API. The current bounded batch also makes application UI
   input ownership explicit and gives the Game prefab library a scalable
   controls/text/screens/popups taxonomy.

Slice B passed 9/9 focused Edit Mode tests against source hash
`98e6d00179d55d65891f196d608115caa4ba0d0790826b06ce9e350661fe2d2f`
(request `92b80581d2b94fca8f899d31c871d354`), with no compiler warning or
error. Four affected generated projects built cleanly. UI Navigation
`0.1.0-beta.17` exported and verified as 106 files; all 44 packaging tests,
the 37-package acyclic catalog, Architecture Doctor 9/9, and architecture
evaluation 6/6 passed. Visual quality, Play Mode input, target-device,
allocation, and frame-budget evidence remain Slice D boundaries.

Slice C composes `MenuScreen.prefab` as the only resident screen and
`SettingsPopup.prefab` as catalog-owned route `settings`, Addressable key
`ui/popups/settings`, KeepAlive, and no preload. The popup owns one navigation
target, fade transition, shared UI scope, Localization and MVP participants,
three shared sliders, one shared toggle, five shared ActionButtons, and shared
localized text. Menu presents through `IUIPopupService`; Settings dismisses
through the same service. The presenter binds current values, language and
quality cycling, reset, explicit save, persistence status, interaction
serialization, error logging, and listener cleanup. Persistence publishes
isolated `Changed` notifications so the status remains reactive.

Unity imported the complete Slice C batch with 0 compiler errors and 0
warnings. After two test-fixture expectation corrections, the unchanged ten
passing cases were retained and the one previously failing lifecycle case
passed against source hash
`cb708c7787a60e33e7c9d08e372b6fa98a70a984e4d2715831f993b924dd50e1`
(request `e8626ea2a1424040ada5f223bd3c57d6`). The generated Game runtime
and test projects then built sequentially with 0 errors and 0 warnings.
Architecture Doctor passed 9/9 with a fresh manifest and architecture
evaluation passed 6/6. This establishes Edit Mode composition, presenter,
persistence-notification, open/dismiss, KeepAlive reuse, and shutdown release
evidence; visual quality, real pointer/touch input, animation feel, audio and
haptic output, allocation, and target-device frame budget remain Slice D.

Slice D currently preserves every moved prefab GUID while organizing shared
atoms under `Controls` and `Text`, the resident Menu under `Screens/Menu`, and
Settings under `Popups/Settings`. The popup now exposes a semantic
`ViewRoot/Panel` tree with Header, Content sections, and Footer. The Persistent
application scene owns one `EventSystem` and `InputSystemUIInputModule`, so
transient scene Canvases and Addressable popups share the same input bridge.
Settings view methods distinguish selectable values from `SaveStatus` instead
of naming rendered text as generic labels or persistence internals. Focused
negative and lifecycle cases plus a real pointer-driven Play Mode KeepAlive
flow are authored. Current generated Game runtime and test projects compile
with 0 errors and 0 warnings. Unity imported source hash
`84ad16b9213c642c9e170b39520ac1217384655d87a431f5f61b3e73a4e0bf3c`
with no compiler diagnostic, and 22/22 focused Edit Mode cases passed with no
skip or inconclusive result (request
`cfcd308517c94312bed8260c3e6e7f82`). Architecture Doctor passes 9/9 on
a fresh manifest and evaluation passes 6/6. The public-API snapshot and
candidate map were current for that slice, and all six tool tests passed. The
filesystem bridge intentionally supports Edit Mode only, so the exact
`PointerFlow_WhenApplicationRuns_UsesSharedInputAndKeepAlivePopup` case ran
through Unity's headless command-line Test Runner instead. It passed 1/1 with
no failure, skip, or inconclusive result, exercising the shared EventSystem,
pointer raycast, Settings open/change/close, KeepAlive instance reuse, and
application shutdown. The fixture resolves `GameSettings` through the shared
scene-service provider while observing the public ActionButton busy contract
until each Menu-local navigation operation commits. A fresh architecture
manifest with project fingerprint
`632590a74a3af5587c712fcdcf2288a3613edb1938b1e5913b7cbce039b005d3`
passes Doctor 9/9 and evaluation 6/6. Earlier bridge timeouts and diagnostic
fixture failures remain excluded from product evidence. Physical touch,
visual quality, font coverage, allocation, audio/haptic output, and
target-device frame budget remain Slice D boundaries.

Presentation base must not gain hard dependencies on Localization, MVP, Audio,
Haptics, UINavigation, or Game. UGUI is the current implementation adapter;
optional integrations and future UI technologies remain separate packages or
adapters. Each slice requires its own exact-path approval fingerprint.

### Real task

Build a complete Game-owned Settings popup or screen with master, music, and
sound volume; vibration; language; quality preset; reset; explicit save;
persistence status; and close behavior. Use the shared UI scope, ActionButton,
localized text, required slider and toggle controls, UI Navigation, settings
synchronizers, and the existing persistence flow.

### Primary modules

- Presentation
- MVP
- UINavigation
- Localization
- Audio
- Haptics
- Quality
- Save
- Logging

### API and integration obligations

- Presentation: button, text, slider, toggle, sensory contracts; no-notify
  presenter writes; user events; visible, busy, and interactable state; scope
  ordering, rollback, nesting, repeated lifecycle, and adapter separation.
- MVP: binder validation and discovery; presenter construction, activation,
  deactivation, rollback, and disposal; ViewRoot engine lifecycle; listener
  cleanup after popup dismissal.
- UINavigation: screen and popup operations, queue and stack policies, typed
  payload validation, cancellation, rollback, KeepAlive and ReleaseOnDismiss,
  scope ownership, and Addressable release exactly once.
- Localization: lookup, fallback, missing key, formatting, locale selection and
  events, literal override, live popup refresh, authoring key selection, and
  explicit font/device boundaries.
- Audio: SFX and music play/stop, replacement and fade, volume policy,
  Addressable ownership, cancellation, missing configuration, and shutdown.
- Haptics: enabled, disabled, unsupported, no-op, play, cancellation, shutdown,
  and target-device effect verification.
- Quality: preset validation, discovery, apply result, fallback, unsupported
  platform behavior, current state, and settings synchronization.
- Save: key validation, serialization, load statuses, migrations, debounce,
  explicit save, concurrency, cancellation, shutdown flush, crash-safe commit,
  newer schema protection, provider failure, and retry.
- Logging: source and severity, filtering, exception behavior, failure
  isolation, and no operational Unity Debug bypass.

### Required integration flow

`Menu -> Open Settings -> Scope Enter -> Bind Current Values -> Change Values ->
Synchronizers Apply -> Save -> Close -> Scope Exit -> Reopen -> Values Persist`

## Campaign 2 — Gameplay Entry and Scene Handoff

### Real task

Build Menu-to-Gameplay entry with loading ownership, cancellation, failure
recovery, back-to-Menu, and deterministic release.

### Primary modules

- Scene
- Resource
- Transition
- Input

### Cross-campaign dependencies

Presentation and UINavigation provide the Menu and interaction surface but
remain owned by Campaign 1.

### API and integration obligations

- Scene: catalog resolution, prepare, load, activate, unload, persistent and
  transient roots, cancellation before and after commit, failure rollback,
  active-scene restoration, repeated operations, and shutdown.
- Resource: asset and instance load, preload, warm instance, cache behavior,
  cancellation, failed acquisition, handle transfer, and exactly-once release.
- Transition: immediate and timed cover/reveal, cancellation, repeated calls,
  failure cleanup, and continuous valid visual ownership.
- Input: action and map ownership, enable/disable, active-feature routing,
  loading and popup suppression, rebinding if public, and touch/controller
  checkpoints.

### Required integration flow

`Menu Active -> Start -> Input Locked -> Transition Covered -> Gameplay
Prepared -> Scene Scope Initialized -> Gameplay Activated -> Ownership Commit ->
Transition Revealed -> Previous Scene Released`

Every failure or cancellation must retain Menu or Loading as a valid visual
owner and release uncommitted scene/resource ownership.

Execute Campaign 2 in these bounded slices:

1. **Campaign 2 / Slice A — real entry flow (complete):** the Menu owns a
   shared-prefab Start ActionButton and Menu input-map lease; Bootstrap composes
   Input and Gameplay features; the Game-owned coordinator uses Loading as the
   visual owner while preparing Gameplay, instantiates one Addressable level,
   commits the active scene, releases Menu, and performs the inverse flow on
   Back. Gameplay owns its UI/localization/MVP scope but reuses the Persistent
   EventSystem.
2. **Campaign 2 / Slice B — local assurance (complete):** reconcile the complete
   changed public API inventory and remaining Scene, Resource, Transition, and
   Input member obligations. Add only missing failure, repeated-operation,
   provider, physical-input, visual-continuity, allocation, frame-budget, and
   target-device evidence; do not duplicate the passing real flow.

Slice A compiles `UnityArchitect.Game` and `UnityArchitect.Game.Tests` with
zero errors and warnings. Seven focused Edit Mode contract/composition tests
pass at source hash
`825f783a9d8512c3e9d10347d8b906641be5bfec83a60e632ea1713d4d874d11`
(request `67dcf0c50f774d23bd037afbcd24d47e`). The exact pointer-driven
Menu-to-Gameplay-to-Menu Play Mode case passes 1/1 in 16.59 seconds and proves
the shared EventSystem, input-map handoff, Loading ownership, active-scene
commit, one live Addressable level instance, inverse navigation, and release.
The filesystem watcher missed the post-Play-Mode callback, so the fresh exact
NUnit artifact is the evidence; no duplicate run is used. Generated Game and
Game Tests projects build sequentially with zero errors and warnings, bounded
authoring validation has no finding, and the fresh architecture manifest
passes Doctor 9/9 and evaluation 6/6.

The deterministic public-API snapshot is current at 680 types and 3,589 APIs,
with API-surface fingerprint
`4ad180bafdcd036d3641fddf1d5611a9edbb0771e1b650b4c86879019d216ccf`
and candidate-map fingerprint
`d9557bb0337f40ad14c0dea319fa003ed149498452b0e51918a57f640ae7e0bb`.
Drift check passes and all six PublicApi tool tests pass. Candidate counts are
navigation evidence only and do not promote module status.

Slice B adds dedicated Input and Resource test assemblies and extends the
existing Scene and Transition assurance boundary. All four generated test
projects build sequentially with zero warnings and errors. Unity imported
current source hash
`bbe4dd6954912c347bed88e647f8dbddc454fb9bda1319569e80bda8436231b5`
and passed 35/35 focused Edit Mode cases (request
`561f293ea47e477eb5c978651682aeba`). The resulting Campaign 2 split is
176 fresh-reference, 24 passive-review, zero provider-pending, and 51 missing
candidates. Remaining entries are carried as explicit owning-contract,
Editor-mutation, provider, physical-input, visual, performance, or device
checkpoints; no module is promoted to Runtime Verified from candidate counts.
The refreshed architecture manifest includes both new test assemblies,
Architecture Doctor passes 9/9, and evaluation passes 6/6 with no stale input.

## Campaign 3 — Gameplay Runtime Loop

**Progress:** Campaign 3 is complete at the local integration gate. Slice 3A1
adds device-neutral `Gameplay/Move` across joystick, keyboard, and gamepad;
route ownership loads and releases the level and player exactly once; movement
is lifecycle-driven, game-clock-aware, and bounded by scene-owned context.
Slice 3A2 adds worker-planned mission spawns, main-thread application, pooled
energy-orb prewarm/rent/return/clear, focus and manual pause handles, scaled
respawn scheduling, and immutable typed snapshots. Slice 3A3 adds the HUD,
Pause and Result popups, milestone toast, low-time banner, localized content,
save-backed result state, and sensory feedback at the owning scene boundary.

The final current-source assurance passed 19/19 Events contract tests and
22/22 Gameplay/Mission Edit Mode tests with zero compiler diagnostics. The
pointer-driven Play Mode round trip passed 1/1 in 20.70 seconds on 2026-08-26:
Menu entered Gameplay, retained the configured mission pool, returned to Menu,
released all Addressable instances to zero, restored input ownership, and shut
down cleanly. The outer filesystem request timed out after the Enter Play Mode
domain reload; the newly written exact NUnit result is the accepted composite
evidence. Physical touch/controller behavior, focus/background behavior on a
target device, visual quality, allocation, and frame-budget profiling remain
explicitly deferred and do not block the local Campaign 3 gate.

### Real task

Build a bounded midcore-style mission session rather than a synthetic API
sandbox: Lobby/Menu enters a mission, the session drives timed objectives and
spawn/release, supports pause/resume and focus changes, reaches Win/Fail and a
Result boundary, then exits cleanly. Use that real consumer flow to verify
scheduled work, events, main-thread dispatch, lifecycle, and deterministic
cleanup without putting midcore-specific policy into reusable modules.

### Primary modules

- Lifecycle
- Threading
- Scheduling
- Time
- Events
- Pooling

### API and integration obligations

- Lifecycle: focus, pause, resume, quit, registration, repeated initialization,
  repeated shutdown, exception isolation, and Unity main-thread ownership.
- Threading: background-to-main dispatch, immediate main-thread execution,
  cancellation before execution, pending work during shutdown, failure, and
  disposal.
- Scheduling: delayed and repeated work, scaled and unscaled timing,
  cancellation, main-thread callbacks, callback failure, shutdown, and no work
  after owner disposal.
- Time: scaled, unscaled, and realtime clocks; pause and scale policy; events or
  snapshots; interaction with Scheduling and application lifecycle.
- Events: subscribe, unsubscribe, ordering, multiple listeners, failure policy,
  mutation while publishing, no-listener behavior, and disposal.
- Pooling: prewarm, acquire, release, capacity, exhaustion, foreign or repeated
  release, reset hooks, scene exit, shutdown, and no retained dead-scene object.

### Required integration flow

`Gameplay Start -> Pool Prewarm -> Scheduler Spawns -> Events Publish -> Pause
Stops Scaled Work -> Unscaled UI Continues -> Resume -> Exit Cancels Work ->
Pool Releases All Ownership`

## Campaign 4 — Online Configuration and Telemetry

Network slice status: the reference Game configures backend connectivity
through an asset, evaluates it through a Game-owned three-level access policy,
checks `OnlinePreferred` during startup, and presents delayed loss/recovery
feedback through Persistent Application UI. The development endpoint returned
HTTP 204 in a direct external check. The current-source connectivity group
passes 20/20 focused tests with zero compiler errors or warnings; real device
network changes and transport variation remain later checkpoints.

RemoteConfig local slice status: the provider-neutral schema now supports
String, Boolean, Integer, Number, and validated/compact JSON defaults. A stable
logical key owns cache and runtime access while optional Android and iOS keys
are translated only at the provider boundary. Each entry may be consumed
directly from the service snapshot or explicitly write to a compatible
standard Variable; disabling that output preserves the assigned asset without
mutating it. Existing assigned outputs migrate to the explicit enabled state.
The Manager follows the module-scoped tool convention and provides cached
asset/provider discovery, search, typed default editors, JSON validate/format,
platform overrides, optional Variable creation, and provider/cache advanced
setup. Current source compiles with zero errors or warnings, 22/22 focused base
and Firebase Edit Mode tests pass, package catalog validation passes, and both
beta.2 packages export and verify. Actual Firebase fetch/activate, Firebase
console keys, manual Manager layout review, and target-device behavior remain
external/manual checkpoints.

Analytics local slice status: immutable event/property and option validation,
bounded pre-initialization buffering, explicit collection and queue outcomes,
provider failure/retry, flush, cancellation ownership, repeated initialization,
disposal, Unity configuration/composition, and the optional Firebase adapter
boundary now have focused local fixtures. The affected projects compile with
zero errors and warnings; Systems Analytics passes 49/49 Edit Mode tests and
the optional Firebase assembly passes 7/7. The provider-neutral public result
surface exposes only reachable outcomes. Firebase startup, credentials, event
upload, DebugView/Console display, privacy policy, background delivery, and
target-device performance remain external/device checkpoints.

Game-owned integration status: `AnalyticsOperationalCollectionEnabled` is a
typed Boolean Variable whose local and RemoteConfig defaults are both enabled.
`AnalyticsCollectionPolicyCoordinator` applies
`local enabled && operational enabled` before provider startup.
`AnalyticsConnectivityRecoveryCoordinator` independently ignores transient
connectivity `Checking` states, waits until GameFlow has attempted Analytics
startup, and serializes/coalesces later offline-to-online recovery. Recovery
refreshes RemoteConfig, retains defaults or last-known-good values on provider
failure, reapplies policy, retries Analytics initialization, and flushes
accepted work. Shutdown cancels recovery and removes every subscription.
Assigning no operational Variable leaves Analytics on its local config path
and adds no Network/RemoteConfig installer dependency.

The affected Game and Game Tests projects compile with zero errors and warnings.
The current-source Game integration fixture passed 9/9 Edit Mode tests at source
hash `94a8c056ece6e9c926754411c3d840314efea04cc8c12e6608291be73babb02d`
(request `10ef5924490b485392ed16339a9f3fdf`). The terminal bridge result verified the
Game Tests assembly with zero compiler errors or warnings and no failed,
skipped, or inconclusive test. Consent remains a separate higher-priority
policy input for Campaign 5; Firebase upload and target-device behavior remain
external or device checkpoints.

Campaign 5A1 implementation status: Game now owns one Persistent Privacy
installer and initializes Privacy in a sequential GameFlow phase before the
parallel Analytics and Advertising phase. The authored Catalog contains the
stable `analytics` purpose and uses the App-Owned provider. Consent Flow starts
disabled, preserving provider settings while resolving the purpose as
`NotRequired`; a later Game-owned consent presentation slice can enable the
flow without changing Analytics composition. Analytics combines local config,
its optional operational Boolean Variable, and its optional catalog-backed
Privacy purpose. Privacy-only adoption does not pull Network or RemoteConfig;
online recovery remains an independent optional coordinator. Advertising
consent remains owned by Advertising/MAX or Advertising/AdMob and is not
inferred from the app-owned Analytics purpose.

Static validation for 5A1 built Privacy runtime, Privacy Editor, Privacy tests,
Game, and Game Tests sequentially with zero source errors and zero warnings.
The exact-path authoring validator passed with no findings. Privacy
`0.1.0-beta.5` exported and verified with 62 files, and the package catalog
validated with zero errors. Unity then imported the exact 5A1 source at hash
`ba2e21bbd39b895a0b1fe847d725b81c256c59ae5dfd513402f352e2f6d0a39f`.
The first compile bridge reached its operation timeout after a slow domain
reload but still discovered all five required assemblies with zero compiler
errors or warnings; it was not repeated. The subsequent focused request
`158bdd4b999b49a59549f78f2c846a22` verified both required test assemblies and
passed 18/18 Privacy reference, Game composition, policy, recovery, and
startup-order Edit Mode tests in 9.015 seconds, with no failed, skipped, or
inconclusive result. Campaign 5A1 is locally complete. Provider UI, real
persistence choices, and device behavior remain later Campaign 5 checkpoints.

Campaign 5A2 implementation status: Analytics now owns its optional app-owned
consent requirement, localized blocking popup, presenter, and startup step.
When the Analytics consent presentation config is absent, the requirement is
a registered no-op and startup continues without a Privacy decision. When it
is present, the startup step waits only while the catalog-backed `analytics`
purpose is `Unknown`; Allow and Decline persist `Granted` or `Denied` through
the existing Privacy decision service before Analytics initializes. The
Application UI only hosts the visual scope and does not become a generic
privacy manager. Advertising CMP, tracking authorization, age or parental
policy, and account-data rights remain independently optional capabilities
owned by their respective modules.

The exact-path authoring validator passed the final 5A2 source and assets with
zero findings. A sequential build of Game Tests and its Game dependency passed
with zero errors and warnings. Two earlier automation attempts timed out during
slow import or domain reload and are not product evidence. After the Editor
restart and final EOF hygiene, current-source request
`a5486755b21b47db9bbae9381ecdf020`
verified `UnityArchitect.Game.Tests` at exact-path source hash
`d463a3f0d8d910fbdee30bb2c4902987000ec01525c9f6d05a3458129a589076`.
All 23 focused requirement, startup, composition, policy, and localization Edit
Mode tests passed in 1.169 seconds with zero compiler errors, warnings,
failures, skips, or inconclusive results. Campaign 5A2 is locally complete;
the refreshed schema-4 architecture manifest passes Architecture Doctor 9/9
and evaluation 6/6. Target-device visual behavior and later Privacy provider
capabilities remain explicit later checkpoints.

### Real task

Build an offline-first startup and live-refresh flow with connectivity state,
last-known defaults, Remote Config, consent-aware analytics buffering, retry,
and flush.

### Primary modules

- Network
- RemoteConfig
- Analytics

### Cross-campaign dependencies

Logging records operational evidence but remains owned by Campaign 1.

### API and integration obligations

- Network: connectivity snapshots and events, online/offline changes, endpoint
  request, timeout, cancellation, HTTP and transport failures, shutdown, and
  in-flight cleanup.
- RemoteConfig: typed defaults including JSON, logical and platform provider
  keys, direct snapshot access or explicit Variable output, missing key, type
  mismatch, refresh, cancellation, failure, last-known-good state, provider
  absence, and runtime update notification.
- Analytics: collection policy, validation, immutable default properties,
  pre-initialization buffering, batching, queue limits, sent and dropped
  accounting, retry, consent changes, flush, and shutdown.
- Provider-neutral behavior must pass local simulation before Firebase or
  another provider receives an external/device checkpoint.

### Required integration flow

`Start Offline -> Defaults Active -> Allowed Analytics Buffered -> Network
Returns -> Remote Config Refreshes -> Runtime Policy Updates -> Analytics
Initializes -> Buffer Flushes -> Failure Retains or Drops by Explicit Policy`

## Campaign 5 — Consent, Monetization, and Engagement

### Real task

Build the explicit flow from privacy consent through provider initialization,
analytics and advertising policy, rewarded advertising, purchase and restore,
and local-notification scheduling.

### Primary modules

- Privacy
- Advertising
- IAP
- LocalNotifications

### Cross-campaign dependencies

Analytics policy integration reuses Campaign 4 ownership. Provider adapters
and shared SDK integration are validated under their owning base capability;
they do not create hidden dependencies in the base modules.

### API and integration obligations

- Privacy: consent state, request and update, persistence, purposes, composite
  provider, app-owned provider, cancellation, failure, and downstream policy.
- Advertising: initialization, retry, shutdown, consent gating, load, show,
  failure, close, interruption, reward exactly once, and component ownership.
- IAP: catalog validation, initialization, pending and final purchase states,
  project-owned fulfillment, duplicate callback idempotency, restore,
  interruption, restart recovery, and store boundary.
- LocalNotifications: permission, immediate, delayed, daily, and scheduled
  notifications, cancellation, group cancellation, payload, invalid time,
  timezone, reboot, icons, platform settings, delivery, and tap behavior.
- MAX, Firebase, store, notification, and other real SDK behavior remains
  `Device Pending` until the relevant sandbox or target-device checkpoint runs.

### Required integration flow

`Consent -> Providers Initialize -> Analytics and Ads Policy -> Rewarded Ad ->
Reward Commit Exactly Once -> Purchase or Restore -> Fulfillment -> Schedule
Engagement Notification`

### Campaign 5B1 status — complete locally

Four focused fixtures cover the planned Advertising service lifecycle,
operation ownership and policy, public simulation-provider behavior, and value
contracts. The affected generated projects build with zero errors and warnings,
and bounded authoring validation passes. No Advertising runtime implementation
changed in this batch.

Unity Test Runner could not execute the selected fixtures because the installed
Performance Testing package blocked in its global prebuild callback. Package
version experiments and a synchronous prebuild probe did not establish a safe
workaround. Their bounded evidence and cleanup history remain in the
[Automation incident record](unity-filesystem-automation-incident-history.md)
and must not be repeated without new authoritative evidence.

The project-owned asynchronous import/reload repair and explicit
`nunit-contract` backend preserve `unity-test-runner` as the default while
bypassing that package-wide prebuild pipeline only for exact compatible plain
NUnit fixtures. Automation self-check request
`7efc29bb31b3400d8daf0880410de764` passed 14/14; the Python client suite passed
12/12; affected generated projects and authoring validation reported no errors
or warnings.

The first complete Advertising run exposed two test-only exact exception-type
assertions. Both were converted to direct await, narrow
`OperationCanceledException` capture, and caller-token assertions. The
operation-ownership test also replaced post-completion yield polling with its
owned `ShowCompleted` completion signal and a bounded NUnit timeout.

Final request `701ec81908474609a5e1d09d5514e1ba` at source hash
`883a6b1fddf4c27a226b30da752093bba67483a564614664ac78673c13e1a964`
verified the requested test assembly, reported zero compiler diagnostics,
discovered and passed all 28 selected tests, emitted exact NUnit XML, and
completed the test body in 0.165 seconds. It reported zero failed, skipped, or
inconclusive tests. Campaign 5B1 is locally complete; real MAX/provider and
device interruption behavior remains deferred. Campaign 5B2 may now add the
Game-owned rewarded-ad consumer without changing reusable Advertising runtime
ownership.

### Campaign 5B2 status — complete locally

Game now owns the rewarded mission policy and consumer. `GameplayConfig`
selects a typed rewarded Advertising placement and reward amount. Persisted
mission results receive a monotonic sequence, while the reward
repository stores coin balance and last claimed sequence in one versioned Save
snapshot. The claim service serializes overlapping calls, transfers operation
ownership before showing the ad, commits only `RewardEarned`, and makes a
repeated or concurrent claim idempotent. Close, unavailable, failure, access
denial, and cancellation before ownership do not grant a reward; cancellation
after show ownership cannot discard an earned reward.

The result popup owns the Game presentation. It binds the claim service,
disables conflicting navigation while a claim is active, and renders every
state through localized keys. This keeps product policy and presentation under
`Assets/Game` while the reusable Advertising and Save modules retain their
existing contracts and dependency direction.

Both affected generated projects built sequentially with zero errors and
warnings, and exact-path authoring validation passed without findings. Fresh
`nunit-contract` request `d18dbbf77d074fa1b865cd8c0046890c` imported source
hash `8341e0fd07014cef57af516d2f1d7470b2a515ac462b0dabdb712986c0d767b2`,
verified the required Game Tests assembly, and reported zero compiler
diagnostics. It discovered and passed all 22 selected Game tests in 0.378
seconds with zero failed, skipped, or inconclusive tests and emitted exact
NUnit XML.

Campaign 5B2 is locally complete. The result does not establish real MAX
delivery, mobile interruption, target-device presentation, or performance;
those remain explicit provider and device checkpoints. Campaign 5C is the next
incomplete slice and must cover IAP contracts plus Game-owned idempotent
fulfillment before LocalNotifications work begins.

### Campaign 5C1 status — complete locally

The Unity IAP adapter now composes project-owned fulfillment and optional
server verification through DI-aware factory assets. New Game implementations
can resolve Save, networking, authentication, or other application services
without creating a reusable-module dependency on Game. The legacy direct
processor and verifier assets adapt to the new factory contracts by returning
themselves, preserving existing source and serialized configuration behavior.

The IAP Manager and generated project scripts follow the factory workflow and
remain fail closed: generated fulfillment and verification return `Deferred`
until the project supplies real behavior. Runtime-created fulfillment is owned
by the application service lifetime, including when verification decorates it.

Fresh `nunit-contract` request `3c83ed9af58f40848a32a4c4ec6c5c63`
at source hash
`fedc31254790e1fdfc18a0bd59cd4b5ec66d92d48e608782caf7ee87a33f3516`
verified all four required IAP assemblies with zero compiler diagnostics. It
discovered and passed all 48 selected tests in 0.141 seconds with zero failed,
skipped, or inconclusive results and emitted exact NUnit XML. The group covers
configuration, legacy and DI factory composition, lifecycle ownership and
retry, purchase and pending-order coordination, restore delegation,
verification decisions, value contracts, disposal, and Editor generation.

Campaign 5C1 is locally complete. It does not establish project entitlement
idempotency, restart recovery, a Shop/Restore presentation, store sandbox
callbacks, backend receipt verification, native interruption, or target-device
performance. Campaign 5C2 is the next incomplete slice and must add the
Game-owned persistence consumer before Campaign 5C3 adds presentation and
store-facing integration.

### Campaign 5C2 status — complete locally

The Game layer now owns a configurable non-consumable entitlement processor
factory under its Persistent IAP boundary. The factory resolves
`IVersionedSaveService` from the application provider and creates a plain
processor plus a Save-backed entitlement repository. The repository commits the
grant and its stable order identity before publishing in-memory ownership, so a
failed or cancelled save remains retryable and cannot be reported as fulfilled.

The processor validates the complete order before persistence, rejects an
unconfigured product without mutation, serializes overlapping callbacks, and
treats an already persisted entitlement as fulfilled without writing a second
grant. Constructing a new repository over the same Save service proves the
restart boundary, including a restored callback for the same order identity.
This keeps product policy in Game while the reusable IAP and Save modules remain
independent of Game.

Fresh `nunit-contract` request `92e91b42d30e4e1a83baea788af7babb`
at source hash
`91967632773031efa9a5af1f5bf79699d3dbadaaa5cb72ecc3cebdd276002d45`
verified the required Game and Game Tests assemblies with zero compiler
diagnostics. It discovered and passed all 9 selected tests in 0.375 seconds
with zero failed, skipped, or inconclusive results and emitted exact NUnit XML.
Both Unity-generated projects then built sequentially with zero errors and
warnings. Bounded authoring validation passed without findings, new GUIDs are
unique, and the refreshed architecture manifest passed Doctor with zero errors
or warnings.

Campaign 5C2 is locally complete. It does not create an IAP Catalog or
Configuration asset, wire startup, expose Shop/Restore presentation, establish
store sandbox callbacks, verify backend receipts, prove native interruption,
or establish target-device behavior or performance. Campaign 5C3 remains the
next incomplete slice and owns those store-facing integration and presentation
boundaries.

### Campaign 5C3 status — complete locally

The Game now owns one real non-consumable `premium_access` Catalog entry, IAP
Configuration, Save-backed processor factory asset, Persistent installer, and
bounded startup step. Startup initializes the store and retries pending orders
inside the parallel Analytics/Advertising/IAP phase. The phase uses
`RetryThenContinue`, so unavailable store infrastructure cannot indefinitely
retain the Loading screen or block Menu entry.

The Menu now exposes a localized Shop action backed by an Addressable,
keep-alive `shop` popup. Its presenter renders service and product snapshots,
delegates purchase and restore to `IIAPService`, serializes interactions, and
keeps entitlement grants exclusively in the already verified processor. The
popup closes through `IUIPopupService`, reuses its retained instance, and
releases it during application shutdown.

Fresh `nunit-contract` request `23c829bf322a4047a2d8f16bb0169d97`
at source hash
`0444c702dcd9388fc57a2986d631ec03d54df5ad1764e285b7fcb94a7d35a9dd`
verified the Game and Game Tests assemblies with zero compiler errors or
warnings and passed 15/15 selected contract and composition tests. Fresh Unity
Test Runner request `c67d6f15a13848bd995c262019038210` at the same source
hash passed 7/7 startup and scene-lifecycle tests with zero compiler errors or
warnings. The exact Shop PlayMode fixture then passed 1/1 through Bootstrap
startup, IAP initialization, open/close/reuse, and shutdown. Its bridge callback
did not survive the Enter/Exit Play Mode reload and timed out after the runner
wrote a fresh passing NUnit XML, so the PlayMode result is retained as
source-correlated composite evidence rather than a passing bridge terminal.
Bounded authoring validation and governance checks passed without findings;
both affected Unity-generated projects built sequentially with zero errors or
warnings;
the refreshed schema-4 architecture manifest is fresh, Architecture Doctor
passes 9/9, and architecture evaluation passes 6/6.

Campaign 5C3 is locally complete. It does not establish store sandbox
callbacks, backend receipt verification, native purchase interruption,
provider-side Restore delivery, or target-device behavior and performance.
Campaign 5D is the next incomplete slice and owns LocalNotifications permission,
scheduling, cancellation, and Game composition without weakening those IAP
provider and device checkpoints.

### Campaign 5D1 status — complete locally

The LocalNotifications domain now exposes an explicit immediate schedule and
restart-safe group cancellation. Immediate means the earliest portable Unity
Mobile Notifications interval of one second, not synchronous in-app
presentation. The existing serialized schedule values remain fixed at 0-2 and
the new Immediate value is appended at 3. Ownership persistence now includes
the stable group key while continuing to load legacy entries without that
field.

Scheduling keeps the crash-safety rule that ownership is persisted before the
native mutation. If that save fails, newly allocated ownership or changes to an
existing entry's group and repeat metadata are rolled back in memory. If the
subsequent native schedule fails, the harmless persisted mapping remains so a
future cancellation can still address the native identifier. Group
cancellation validates before initialization, cancels only matching owned
native identifiers, retains unrelated ownership, and remains usable after a
service restart.

All four affected generated projects built sequentially with zero errors or
warnings. Fresh `nunit-contract` request
`bedc80aa88a34f4088af4933db6b12bb` imported source hash
`cc7440b36b1fee4b6c8d7052f89ad7f062c4f49d9c51545c5453074a341a3a0c`,
verified every required assembly, and passed 29/29 focused tests with zero
failed, skipped, or inconclusive results. Exact diff checking found no
whitespace errors. Bounded authoring validation reported only the existing
legacy multi-type and dotted filename conventions in the touched files; this
slice did not rename or split those compatibility surfaces.

Campaign 5D1 is locally complete. It does not establish a real Game-owned
permission or engagement flow, native permission presentation, delivery,
icons, tap behavior, reboot persistence, timezone behavior, or any Android/iOS
device result. Campaign 5D2 must compose the smallest real Game consumer while
keeping initialization prompt-free and permission requests tied to an
explicit user-facing action.

### Campaign 5D2 status — complete locally

The Game Settings popup now owns the real engagement consumer. A dedicated
presenter and view bind one shared Switch to a Game-authored notification
configuration; the LocalNotifications registry remains the only durable source
of truth. No notification preference was duplicated into `GameSettings` or a
second Save key. The configuration schedules the stable
`settings.daily_engagement` ID every day at 19:00 with localized title and body
content across all five configured locales.

Activating or reopening Settings initializes LocalNotifications and reads exact
logical-ID ownership without refreshing or requesting OS permission. Only an
explicit user enable event may refresh/request authorization and schedule the
reminder. Repeated enable does not reschedule an owned ID, disable cancels that
exact ID, blocked authorization opens platform settings, and the UI distinguishes
loading, enabled, disabled, denied, blocked, unsupported, and failed states.

Fresh `nunit-contract` request `06bdb05828c54877ab7420324f5aac84`
imported source hash
`3a26afd90bedf2b01fcc34860d6109af67ab0105637553e62d62e953ed050b55`,
verified all four required assemblies with zero compiler diagnostics, and
passed 35/35 selected LocalNotifications and presenter tests with no failure,
skip, or inconclusive result. Unity Test Runner request
`26dec96a23c14499a2a60ab6a43d5cc4` passed 3/3 Settings popup composition and
lifecycle tests at the same hash. The regenerated Game runtime and test
projects build with zero errors and warnings. New GUIDs are unique and diff
hygiene is clean; bounded authoring validation reports only the existing dotted
partial filename and multi-type test-file conventions retained from 5D1.
Architecture Doctor retains valid layer coverage, reference integrity, and
dependency order; only manifest freshness remains red because the generated
manifest refresh was outside this slice's approved paths.

Campaign 5D2 and Campaign 5 are locally complete. The filesystem bridge cannot
establish the existing Enter/Exit Play Mode fixture: the attempted request
timed out with zero discovered test results and is excluded from evidence.
Android/iOS permission presentation, native delivery and tap behavior, reboot
and timezone behavior, icons, visual layout confirmation, and target-device
performance remain explicit provider/device checkpoints. Campaign 6 is now the
first incomplete campaign.

## Campaign 6 — Diagnostics and Full Application Integration

### Real task

Complete Runtime Debug and Service Health, then run the full reference
application from Bootstrap through gameplay and deterministic shutdown.

### Primary modules

- Diagnostics

### Foundation and cross-module gates

- Application shell composition and dependency order;
- Bootstrap startup, failure handling, repeated shutdown, and device quit;
- GameFlow retry, continue, abort, timeout, scope, condition, and progress;
- every previously completed module through its real application owner;
- no leaked Addressable handle, listener, scheduled operation, pooled object,
  provider callback, popup lease, scene scope, or service ownership.

### Diagnostics obligations

- page and provider registration, invalid or duplicate ownership, control
  semantics, async cancellation, host lifecycle, Development Build gating,
  service health, operational logging, and bounded mobile usability;
- no god page and no permanent UI for one-off correctness probes.

### Campaign 6A1 — Diagnostics provider registry foundation — Complete

Runtime Debug now validates explicit provider identities before any page is
created, rejects case-insensitive duplicates, orders providers deterministically,
and creates only the selected page. Successful pages and contained provider
error pages are cached for the host lifetime, preventing inactive modules and
repeated provider failures from adding render-loop work. The host preserves its
existing public provider/page contracts and cancels its owned lifetime on
destruction; repeated initialization and destruction cleanup are idempotent.

Unity Test Runner request `6be2f74a166b47289ea9bd807abb6ead`
passed 7/7 focused registry and host lifecycle cases at source hash
`7876c1744834fee1dc31c2c633ed97078e80d6ae3c252d355e856cfab0382f3f`
with zero compiler errors or warnings. The generated Diagnostics and Game test
projects also built sequentially with zero errors and warnings. The refreshed
architecture manifest hash is
`c0f187d486b1f7868f0981e1d4f6e162c662f52a3e3c207cbca398c267e59bc5`;
Architecture Doctor passed 9/9 checks and evaluation passed 6/6 scenarios.

This slice does not complete Diagnostics. Explicit Game service-scope
ownership, scalable phone navigation, touch/keyboard behavior, visible device
QA, allocation/frame-time measurement, release access policy, and the complete
public API reconciliation remain pending.

### Campaign 6A2 — Explicit Diagnostics service ownership — Complete

Game composition now constructs every Diagnostics provider with an accessor
that keeps application and shared scene services as distinct scopes. Each
provider declares the owner of every service it consumes. A missing
registration no longer falls through to the other scope: optional controls
remain visibly unavailable, while required actions report the missing owning
scope. Existing page IDs, control order, Health categories, and public
Diagnostics contracts remain unchanged.

Fresh `nunit-contract` request `c78ee53c43124ece83585304309133e3`
imported source hash
`0c428bea35c6b7fd177f36e9c800ec934840dea8ecb25c93bbfe94a634fc54a1`,
verified the Game test assembly with zero compiler errors or warnings, and
passed 4/4 focused scope-identity, no-fallback, and missing-owner error cases
with no failed, skipped, or inconclusive result. The generated Game runtime and
test projects built sequentially with zero errors and warnings. The refreshed
architecture manifest hash is
`cb0befd7e9063b1b3d6a7dcb5b16a2365a28c81e3612fb2810bbb9952dd783f9`;
Architecture Doctor passed 9/9 checks and evaluation passed 6/6 scenarios.
Bounded authoring validation found only the existing
`DebugPageProviders.cs`/`DebugServiceAccessor` filename-to-primary-type
mismatch; renaming that compatibility asset is outside this service-scope
slice. The new test source and paired meta passed the authoring checks.

The preceding Unity Test Runner request compiled the same product boundary
with zero diagnostics but stopped during domain reload and produced zero test
results; it is excluded from behavioral evidence. Campaign 6A2 is locally
complete, but Diagnostics remains incomplete. The scalable phone-first shell,
touch/keyboard and safe-area behavior, visible Android/iPhone QA,
allocation/frame-time measurement, release access policy, complete public API
reconciliation, and full-application integration remain pending.

### Campaign 6A3 — Phone-first Runtime Debug navigation — Complete locally

The Runtime Debug host now keeps page creation lazy while replacing the fixed
horizontal tab strip with explicit previous/next navigation and a vertically
scrollable page picker. The current-page control opens the picker without
materializing inactive pages; selecting a page closes the picker and resets
page-local scroll and confirmation state. Compact layouts stack search above
equal-width Copy and Refresh actions, use a minimum 56-logical-pixel touch
target, and close the page picker before closing the hub. Text editing retains
keyboard and caret ownership because navigation handling does not consume
input while a text control is focused.

Unity Test Runner request `addef4ebc1b74eb29155ea5b1d2e5f56` passed 10/10
focused registry, lifecycle, navigation-state, compact-layout, and page-list
geometry cases at source hash
`c6a69e31648150d94aaaaa9fcc4d0afd0b1374432389c5130ea218e1175f4729`
with no failed, skipped, inconclusive, compiler-error, or compiler-warning
result. The generated Diagnostics and Game test projects built sequentially
with zero errors and warnings. The refreshed architecture manifest hash is
`949d5e6d84aed2f22f7cebfbd0a9acf0fd750087a183da5fb7a463033052b0fa`;
Architecture Doctor passed 9/9 checks and evaluation passed 6/6 scenarios.

This local slice verifies deterministic navigation and layout calculations,
not visible Android/iPhone rendering or physical touch, keyboard, back-button,
safe-area, or small-screen interaction. Allocation/frame-time measurement,
release access policy, complete public API reconciliation, control and async
semantics, service availability through the real application, operational
logging, and full-application integration remain pending Diagnostics work.

### Campaign 6A4 — Stable Diagnostics groups and compatible module growth — Complete locally

Runtime Debug now has four stable workflow destinations: Overview, Modules,
Data, and Logs. Providers can opt into a group through the optional
`IDebugPageGroupProvider` contract; legacy providers continue to work in
Modules without migration wrappers or host changes. The registry validates and
indexes group membership during construction, retains deterministic ordering,
and keeps page creation lazy. Group switching, previous/next navigation, and
picker search remain inside the selected group. Empty destinations are visible
but disabled so future Data and Logs work can extend the shell without
pretending those workflows already exist.

The generic host does not depend on Save, Remote Config, Advertising, IAP, or
other module APIs. Those integrations remain Game-owned providers or adapters.
The group navigation preserves 56-logical-pixel actions and reflows across
four, two, or one columns as width shrinks. Application, Health, and Startup
belong to Overview; unchanged providers use the Modules fallback.

Fresh `nunit-contract` request `4b378ed0c3cf4abeb62fa3716e3e708e`
imported source hash
`17ebdb22e2fceab92b4530f8144ce01cbbde5e43f202abe0421e2aa209e6253a`,
verified `UnityArchitect.Game.Tests` with zero compiler errors or warnings, and
passed 13/13 focused registry, compatibility, invalid-group, navigation,
responsive-layout, repeated-lifecycle, and provider-failure cases. Refreshed
manifest hash
`54bc7d54316dbfc8172fca81674492f133b541c78de55f37f771f57894547765`
passed Architecture Doctor 9/9 and evaluation 6/6.

This slice establishes a bounded extension model; it does not add mutable Data
or Logs tools. Complete public API reconciliation, control and async semantics,
release access policy, operational logging, real-application integration,
allocation/frame-time measurement, visible Android/iPhone rendering, and
physical touch, keyboard, back-button, safe-area, and small-screen validation
remain pending.

### Required full flow

`Bootstrap -> Splash -> Loading -> Persistent Services -> Load Settings -> Apply
Quality, Localization, Audio, and Haptics -> Privacy and Online Initialization ->
Menu -> Settings -> Gameplay Entry -> Pause and Resume -> Result -> Menu -> Save
and Analytics Flush -> Shutdown`

Run cancellation and failure at every commit boundary, application pause and
resume, repeated initialization, repeated shutdown, and repeated disposal.
Preserve a valid visual owner throughout every visible transition.

## Module Completion Gate

A primary module completes only when:

- 100 percent of its project-authored public and protected API is inventoried;
- no API remains `Evidence Missing` or `Not Covered`;
- applicable valid, invalid, cancellation, failure, retry, and cleanup paths
  have current evidence;
- affected assemblies compile with zero errors and no unresolved new warnings;
- focused tests run against current imported source with nonzero discovery;
- the owning real-task integration flow passes;
- required Editor and fresh-project adoption workflows pass;
- provider or device work passes or is explicitly classified `Device Pending`;
- the coverage ledger records exact evidence and remaining boundaries;
- no missing meta, duplicate GUID, broken registration, stale source result, or
  automation marker remains.

## Execution Efficiency

- Build and run only affected module fixtures during implementation.
- Run the campaign integration fixture after its approved batch is complete.
- Run all affected assemblies once when closing the campaign.
- Run the full-project suite only at the final campaign or release gate.
- Reuse fresh source-bound evidence; never repeat an unchanged passing check.
- Batch device checkpoints by platform and workflow.
- Add a regression test when a real defect is found; do not add tests only to
  inflate a coverage number.

## Upgrade and New-Module Change Control

A real task may reveal that an existing module needs correction, an API needs
an upgrade, or a missing capability deserves a new module. Codex must stop
before mutation and present a new bounded Work Order containing:

- the concrete consumer failure or missing capability;
- the protected invariant and responsible architecture owner;
- why a Game-owned adapter or existing module extension is insufficient;
- proposed API, compatibility, serialization, migration, and adoption effects;
- dependency direction and optional-package impact;
- exact create, edit, move, rename, or delete paths;
- affected assemblies, packages, scenes, assets, and consumers;
- focused, integration, Editor, provider, and device validation obligations;
- negative scope and manual boundaries;
- a new canonical SHA-256 fingerprint and explicit user approval.

Do not silently widen the current campaign. Prefer improving an existing owner
over creating an overlapping module. Add a new module only when the capability
has independent ownership, lifecycle, adoption, and package value. Record the
approved change in this plan only when it changes campaign order or scope; put
verified behavior evidence in the coverage ledger.

## Progress Maintenance

- The next task is always the first incomplete campaign or its first incomplete
  Work Order.
- Update only validated progress; do not mark a campaign complete from a plan,
  implementation alone, or stale evidence.
- Preserve deferred device and provider work visibly.
- Do not clear this plan after one module or campaign. Archive or remove it only
  after all campaigns finish and the user confirms the complete plan is done.
