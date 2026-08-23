# Foundation Module Verification Campaign Plan

## Status

This is the canonical execution plan for completing Foundation module
verification through real Game-owned tasks. Keep it until every campaign is
complete. Archive or remove it only after the user confirms the complete plan
has finished.

- **Active:** Campaign 1 / Slice B Menu composition design and exact Work Order.
- **Complete:** Campaign 0A deterministic API inventory, Campaign 0B1 compiled
  evidence-candidate mapping, Campaign 0B2A module-readiness matrix, Campaign
  0B2B first-blocker design, and Campaign 1 / Slice A reusable value controls.
- **Pending:** Campaign 1 / Slices B through D and Campaigns 2 through 6.
- **Not started:** Phase 1C final reference-application and device gate.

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
91 project-authored product assemblies, 664 accessible public types, and 3,481
type or member entries. Eighty-nine assemblies use current compiled metadata.
The two Google AdMob assemblies are disabled by their optional SDK define and
therefore use an explicit source-declaration fallback; their provider behavior
and compiled compatibility remain pending rather than inferred.

The current API-surface fingerprint is
`889f4b6c331fd6ab4b116306d2d247433c89cefaa61cc1dd263d0d023c92058b`.
The inventory tool checks source, scope, and API fingerprint drift and fails
closed for an unexplained missing required assembly. Inventory proves surface
identity only. It does not promote a module or establish behavior.

Campaign 0B1 completed the deterministic
[evidence-candidate map](foundation-public-api-evidence-candidates.json). It
reconciles all 3,481 stable API identifiers exactly once against 24 Unity test
assemblies and three Game-owned consumer assemblies. Twenty-three test
assemblies and all three consumer assemblies are current; the SDK-gated AdMob
test assembly is explicitly missing. The current map contains 1,060 fresh
compiled-reference candidates, 617 passive owning-contract review candidates,
86 provider or source-fallback pending entries, 1,718 entries with no compiled
candidate, and no stale evidence assembly. It assigns zero semantic, verified,
or not-applicable decisions.

The candidate-map fingerprint is
`e6844702bea9c05b015d34f367b775abadc4bd85c4d87c37219f483aec080320`.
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
first: Presentation now has reusable Slider and Toggle contracts, separate UGUI
adapters, and Game-owned value-control prefab atoms. The Menu scene still has
no UI Navigation installer, resident screen, or shared UI scope composition.

Execute Campaign 1 in these bounded slices:

These slices remain inside the current Foundation **Phase 1A module
verification**. They are not the later Phase 1B module-attachment stage.

1. **Campaign 1 / Slice A — reusable controls (complete):** package-neutral
   Slider and Toggle contracts, current UGUI adapters, and Game-owned neutral
   prefab atoms. Labeled consumers compose the shared localized-text prefab.
2. **Campaign 1 / Slice B — Menu composition (active):** add Game-owned UI
   Navigation, resident screen, and UI scope composition to the Menu
   application boundary.
3. **Campaign 1 / Slice C — Settings feature:** build the Game-owned popup or screen,
   presenter/binder, persistence actions, and existing module synchronizer
   integration.
4. **Campaign 1 / Slice D — assurance:** close remaining contract, negative, lifecycle,
   integration, Play Mode, and target-device evidence required by each API.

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

## Campaign 3 — Gameplay Runtime Loop

### Real task

Build a gameplay sandbox with timed activity, spawn and release, pause/resume,
focus changes, scheduled work, events, main-thread dispatch, and scene exit.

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
- RemoteConfig: defaults, typed access, missing key, type mismatch, refresh,
  cancellation, failure, last-known-good state, provider absence, and runtime
  update notification.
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
