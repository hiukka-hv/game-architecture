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
  - Verified (C1B/C1C): `IActionButtonView` exposes presentation-neutral label,
    interaction, busy, visibility, and click semantics with contract tests;
    it does not expose UGUI types and remains a future UI Toolkit adapter seam.
  - Verified (C1C): UGUI motion configuration validation, pointer/selection/
    submit state behavior, release motion, view listener ownership, busy tint,
    optional-indicator visibility, spinner validation, safe-area normalization and update
    suppression, and feedback lifecycle/cancellation have focused Edit Mode
    evidence.
  - Verified (C1C): the Game-owned feedback config validates semantic cue
    mappings and the adapter routes mapped audio and optional haptics, handles
    unmapped cues, and honors cancellation with focused Edit Mode evidence.
  - Verified (C1C): `UnityLocalizedText.SetLocalizationKey` and
    `SetLiteralText` update runtime text ownership with focused Edit Mode
    evidence. Existing argument APIs remain evidence candidates rather than
    being promoted by this slice.
  - Authored proof (C1C): the imported base `ActionButton` and `LocalizedText`
    prefabs, motion and feedback configuration assets, Addressable click audio,
    and Persistent `PresentationServiceInstaller` composition are present in a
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
  - Verified (C1D): `IUiScopeParticipant` and `UnityUIScope` provide automatic
    participant discovery with declared ordering, nearest-scope isolation,
    failure rollback, reverse cleanup, and idempotent repeated lifecycle
    behavior. `UGuiButtonFeedback` participates at the sensory-feedback order.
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
  - Gap: no visual-quality, frame-budget, allocation, touch, haptic, audio-device,
    locale-font, or full screen-lifecycle claim exists yet. UI Toolkit and DOTS
    remain evaluated migration options, not implemented runtime dependencies.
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
  - Verified (C1C authoring): Persistent composition registers the Game-owned
    presentation feedback adapter after Audio; Haptics remains optional. Base
    localized text and action-button prefabs provide reusable project-owned UI
    authoring assets without moving product policy into Foundation.
  - Gap: the base UI has not yet been driven through the complete Menu-to-
    Gameplay screen lifecycle on a target device; privacy, provider interactions,
    and remaining feature flows are also pending.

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
