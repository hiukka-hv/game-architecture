# Module Public API Coverage Ledger

## Purpose

This is the canonical progress record for public API verification. Update one
entry only after reconciling the module's owned public members against
public-api-verification-standard.md. Existing tests are candidates, not proof
of complete coverage until that reconciliation is recorded.

## Status Snapshot

### Foundation

- **Core — Inventory Pending**
  - Evidence candidate: Core safety-net tests exist.
  - Gap: reconcile every public member and lifecycle path.
- **GameFlow — Inventory Pending**
  - Evidence candidate: pipeline and runner tests exist.
  - Gap: reconcile configuration, execution, cancellation, and diagnostics.
- **Platforms.Unity.Bootstrap — Inventory Pending**
  - Evidence candidate: bootstrap lifecycle tests exist.
  - Gap: reconcile public bootstrap and scene-composition APIs.

### Reusable Modules

- **Advertising — Inventory Pending**
  - Gap: simulation, consent, handle ownership, and device provider checkpoints.
- **Analytics — Inventory Pending**
  - Gap: collection policy, buffering, failure, and provider checkpoint.
- **Audio — Inventory Pending**
  - Evidence candidate: runtime startup uses the audio service.
  - Gap: services, handles, settings, and Unity adapter behavior.
- **Diagnostics — Inventory Pending**
  - Evidence candidate: Runtime Debug is exercised by startup.
  - Gap: page, registry, host, and runtime lifecycle APIs.
- **Events — Inventory Pending**
  - Evidence candidate: Edit and Play Mode tests exist.
  - Gap: subscription, ordering, failure, and lifecycle APIs.
- **Haptics — Inventory Pending**
  - Evidence candidate: a Game settings synchronizer is present.
  - Gap: service semantics and device checkpoint.
- **IAP — Inventory Pending**
  - Gap: purchase lifecycle, restore, idempotence, and store checkpoint.
- **Input — Inventory Pending**
  - Gap: action maps, enable and disable, routing, and device input boundaries.
- **Lifecycle — Inventory Pending**
  - Evidence candidate: the application proof uses lifecycle services.
  - Gap: Unity lifecycle bridge and repeated shutdown paths.
- **Localization — Inventory Pending**
  - Evidence candidate: keys, formatting, locale changes, and Unity bindings.
  - Gap: service, binding, scope, font coverage, and authoring evidence.
- **LocalNotifications — Inventory Pending**
  - Gap: scheduling, permission, cancellation, and device checkpoint.
- **Logging — Inventory Pending**
  - Evidence candidate: startup logging is active.
  - Gap: routing, filtering, sinks, failure isolation, and Unity bridge.
- **MVP — Inventory Pending**
  - Gap: presenter and view ownership plus Unity lifecycle integration.
- **Network — Inventory Pending**
  - Gap: connectivity snapshots, changes, failure, and platform behavior.
- **Pooling — Inventory Pending**
  - Gap: ownership, reuse, capacity, release, and disposal.
- **Presentation — Evidence Mapping**
  - Verified (C1A): async interaction gate acquisition, rejection, release,
    repeated disposal, and owner-disposal contracts have focused Edit Mode tests.
  - Verified (C1A): semantic feedback cue values and the provider-neutral
    feedback interface have contract evidence.
  - Verified (C1B): theme validation and lookup, TMP style application,
    safe-area normalization and update suppression, and button feedback scope
    lifecycle, listener ownership, and cancellation have Edit Mode evidence.
  - Validation: current-source Unity compile 0 errors/0 warnings, Presentation
    contracts 33/33 passed, and the generated test project built 0 errors/0 warnings.
  - Gap: the Game feedback adapter, concrete theme asset, prefab variants, and
    runtime screen integration remain in Phase C1C/C2.
- **Privacy — Inventory Pending**
  - Evidence candidate: Editor and composite-provider tests exist.
  - Gap: consent lifecycle, persistence, policy, and provider checkpoints.
- **Quality — Inventory Pending**
  - Evidence candidate: Game applies saved quality during startup.
  - Gap: preset validation, apply results, fallback, and platform behavior.
- **RemoteConfig — Inventory Pending**
  - Evidence candidate: local and Firebase tests exist.
  - Gap: defaults, refresh, typed access, failure, and provider checkpoint.
- **Resource — Inventory Pending**
  - Evidence candidate: startup scene loading uses resource contracts.
  - Gap: load, cancellation, ownership, and exact-once release.
- **Save — Inventory Pending**
  - Evidence candidate: settings persistence uses versioned save.
  - Gap: storage, migration, crash safety, cancellation, and provider behavior.
- **Scene — Inventory Pending**
  - Evidence candidate: the startup and shutdown Play Mode proof exists.
  - Gap: catalog, load, prepare, activation, unload, and failure cleanup.
- **Scheduling — Inventory Pending**
  - Gap: timing, cancellation, shutdown, and main-thread behavior.
- **Threading — Inventory Pending**
  - Evidence candidate: verified lifecycle knowledge exists.
  - Gap: dispatch, cancellation, shutdown, and main-thread ownership.
- **Time — Inventory Pending**
  - Evidence candidate: verified ownership knowledge exists.
  - Gap: clocks, pause and scale policy, scheduling interaction, and lifecycle.
- **Transition — Inventory Pending**
  - Evidence candidate: startup verifies transition handoff.
  - Gap: begin, coverage, cancellation, failure cleanup, and visual ownership.
- **UINavigation — Inventory Pending**
  - Evidence candidate: scope lifecycle tests exist.
  - Gap: navigation, popup ownership, history, cancellation, and handle release.

### Game Application Shell

- **Application shell — Evidence Mapping**
  - Verified: composition, startup and shutdown, and Phase C0 order contracts.
  - Current source reaches Menu after saved settings and quality are applied.
  - Gap: real UI, privacy, provider interactions, and remaining feature flows.

## Phase C0 Evidence Target

Phase C0 protects the application-shell ordering invariant:

    Persistent services
    -> Load saved settings
    -> Apply saved quality
    -> Refresh remote configuration and preload Menu
    -> Initialize Analytics and Advertising
    -> Prepare and enter Menu

The focused contract test must load the authored pipeline asset, validate it,
and assert the phase execution modes and step types. The existing Play Mode
startup test remains the runtime proof that the reordered pipeline reaches
Menu, preserves transition ownership, and shuts down cleanly.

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
