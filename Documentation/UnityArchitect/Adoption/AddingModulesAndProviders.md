---
document_id: "UA-ADOPTION-MODULES"
title: "Adding Modules and Providers"
document_type: "adoption"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-30T15:31:35.8769130Z"
project_fingerprint: "a540e37557cc688d1ad21f3eb5877c13f4833c5212f7a8746d87349e4642ebf0"
source_scope:
  - "Tools/UnityArchitect.Packaging/packages/core.json"
  - "Tools/UnityArchitect.Packaging/README.md"
  - "AGENTS.md"
---
# Adding Modules and Providers

Use one explicit extension semantic: `Configure`, `Replace`, ordered `Add`, or `Decorate`. Module dependencies order capabilities; provider packages adapt external SDKs without moving provider policy into base modules.

## Package catalog

| Package | Version | Capability | Internal dependencies |
|---|---|---|---|
| `com.unityarchitect.advertising` | `0.1.0-beta.26` | Provider-neutral advertising contracts, placement policy, lifecycle-safe presentation ownership, Unity catalog authoring, and validation tooling. | com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.advertising.admob` | `0.1.0-beta.11` | Google Mobile Ads provider adapter for Unity Architect Advertising, including Google UMP advertising consent, AdMob-native callbacks, and placement assets. | com.unityarchitect.advertising, com.unityarchitect.editor-ui |
| `com.unityarchitect.advertising.applovin-max` | `0.1.0-beta.18` | Complete AppLovin MAX provider for Unity Architect Advertising, including shared SDK initialization, advertising consent coordination, provider-native callbacks, and placement assets. | com.unityarchitect.advertising, com.unityarchitect.editor-ui |
| `com.unityarchitect.analytics` | `0.1.0-beta.4` | Provider-neutral analytics contracts, immutable typed requests, Variable-backed User Properties, bounded pre-initialization queueing, lifecycle-aware delivery, and Unity composition. | com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.events, com.unityarchitect.lifecycle |
| `com.unityarchitect.analytics.firebase` | `0.1.0-beta.8` | Google Analytics for Firebase provider adapter with event and User Property validation, collection synchronization, platform build checks, and shared Firebase initialization. | com.unityarchitect.analytics, com.unityarchitect.editor-ui, com.unityarchitect.integration.firebase |
| `com.unityarchitect.audio` | `0.1.0-beta.6` | Engine-independent audio contracts, lifecycle-safe Addressable music and SFX playback, pooled Unity sources, and focused audio authoring tools for Unity Architect projects. | com.unity.addressables, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.lifecycle, com.unityarchitect.resource, com.unityarchitect.threading |
| `com.unityarchitect.core` | `0.1.0-beta.15` | Engine-independent application lifecycle, dependency injection, module ordering, and diagnostics contracts for Unity Architect projects. | com.unity.nuget.newtonsoft-json |
| `com.unityarchitect.editor-ui` | `0.1.0-beta.1` | Shared Editor-only authoring controls and layout contracts for Unity Architect tools. | — |
| `com.unityarchitect.events` | `0.1.0-beta.4` | Authoring-friendly ScriptableObject event channels, runtime variables, constant-or-variable references, and inspectable ownership-safe subscriptions. | com.unityarchitect.editor-ui |
| `com.unityarchitect.gameflow` | `0.1.0-beta.5` | Ordered application startup, scene-flow steps, progress, diagnostics, failure policy, and Editor pipeline authoring for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.scene |
| `com.unityarchitect.haptics` | `0.1.0-beta.2` | Semantic haptics contracts, enable and rate-limit policy, and a main-thread-safe Unity mobile vibration provider for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.threading |
| `com.unityarchitect.iap` | `0.1.0-beta.7` | Provider-neutral purchase contracts, Unity IAP v5 adapter, explicit idempotent fulfillment, bounded lifecycle handling, and focused configuration authoring. | com.unity.purchasing, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.threading |
| `com.unityarchitect.input` | `0.1.0-beta.2` | Engine-independent input maps, typed actions, reference-counted ownership and suspension, and an isolated Unity Input System adapter for Unity Architect projects. | com.unity.inputsystem, com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.integration.firebase` | `0.1.0-beta.5` | Shared process-wide Firebase App dependency validation and initialization for optional Unity Architect provider adapters. | — |
| `com.unityarchitect.lifecycle` | `0.1.0-beta.1` | Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.logging, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.threading |
| `com.unityarchitect.local-notifications` | `0.1.0-beta.7` | Provider-neutral local notification ownership and data-driven scheduling with Android/iOS Unity adapters, explicit permission lifecycle, and focused setup tooling. | com.unity.mobile.notifications, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.save, com.unityarchitect.threading |
| `com.unityarchitect.localization` | `0.1.0-beta.8` | Immutable localization tables, deterministic fallback and formatting, config-driven composition, and an Editor workflow for locale authoring, CSV exchange, and reviewed Google Cloud translation. | com.unity.modules.unitywebrequest, com.unity.ugui, com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.logging` | `0.1.0-beta.2` | Engine-independent logging contracts, Unity console output, optional data-driven filtering, and focused Editor validation for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.mvp` | `0.1.0-beta.5` | Scene-owned presenter composition, deterministic lifecycle, binder validation, and focused Unity Editor authoring for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.network` | `0.1.0-beta.4` | Engine-independent network status, retry, and connectivity contracts with lifecycle-aware Unity interface monitoring and backend endpoint probing. | com.unity.modules.unitywebrequest, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.lifecycle, com.unityarchitect.threading |
| `com.unityarchitect.platforms.unity.bootstrap` | `0.1.0-beta.8` | Unity application bootstrap, installer composition, scene consumer initialization, and initial-scene release ownership for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.player-progress` | `0.1.0-beta.1` | Typed player progress sections, profile sessions, validation, and durable local checkpoints backed by Unity Architect Save. | com.unityarchitect.save |
| `com.unityarchitect.pooling` | `0.1.0-beta.2` | Engine-independent object pools and ownership-safe Addressables GameObject pooling with explicit scene or application lifecycle integration for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.lifecycle, com.unityarchitect.platforms.unity.bootstrap, com.unityarchitect.resource, com.unityarchitect.scene, com.unityarchitect.threading |
| `com.unityarchitect.presentation` | `0.1.0-beta.3` | UI button and value-control contracts plus a shared Unity scope lifecycle without a concrete rendering dependency. | com.unityarchitect.core |
| `com.unityarchitect.presentation.localization.ugui` | `0.1.0-beta.2` | Optional TextMeshPro localization bindings driven automatically by the shared Presentation UI scope. | com.unity.ugui, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.localization, com.unityarchitect.presentation |
| `com.unityarchitect.presentation.mvp` | `0.1.0-beta.1` | Optional MVP lifecycle integration driven by the shared Presentation UI scope. | com.unityarchitect.core, com.unityarchitect.mvp, com.unityarchitect.presentation |
| `com.unityarchitect.presentation.ugui` | `0.1.0-beta.4` | UGUI adapters for Presentation buttons, value controls, feedback, loading, and safe areas. | com.unity.ugui, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.presentation |
| `com.unityarchitect.privacy` | `0.1.0-beta.6` | Provider-neutral privacy consent contracts, fail-closed policy, lifecycle-safe operation ownership, and Unity catalog composition. | com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.quality` | `0.1.0-beta.3` | Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.threading |
| `com.unityarchitect.remote-config` | `0.1.0-beta.3` | Provider-neutral typed Remote Config snapshots, JSON, platform provider-key mapping, optional cache fallback, optional Scriptable Variable outputs, Unity composition, and cached Editor authoring. | com.unity.nuget.newtonsoft-json, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.events, com.unityarchitect.save, com.unityarchitect.threading |
| `com.unityarchitect.remote-config.firebase` | `0.1.0-beta.3` | Firebase Remote Config provider adapter with typed schema conversion, configurable fetch policy, active-config build validation, and shared Firebase initialization. | com.unityarchitect.editor-ui, com.unityarchitect.integration.firebase, com.unityarchitect.remote-config |
| `com.unityarchitect.resource` | `0.1.0-beta.3` | Engine-independent resource ownership contracts, Addressables-backed Unity loading and instantiation, explicit handle cleanup, and leak diagnostics for Unity Architect projects. | com.unity.addressables, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.lifecycle, com.unityarchitect.threading |
| `com.unityarchitect.save` | `0.1.0-beta.2` | Versioned save contracts, migration and corruption detection, atomic Unity file storage, JSON serialization, shared SaveKey authoring, and focused Editor save management for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.scene` | `0.1.0-beta.6` | Scene contracts, Addressable Unity loading, scoped scene services, catalog assets, and Editor authoring for Unity Architect projects. | com.unity.addressables, com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.scheduling` | `0.1.0-beta.1` | Budgeted Unity-thread scheduling with scaled or unscaled time, cancellation-safe handles, repeating callbacks, and bounded failure policy for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.lifecycle, com.unityarchitect.logging, com.unityarchitect.time |
| `com.unityarchitect.threading` | `0.1.0-beta.2` | Bounded worker-to-main-thread dispatch, cancellation-safe async invocation, backpressure, and configurable PlayerLoop budgets for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.logging |
| `com.unityarchitect.time` | `0.1.0-beta.1` | Wall-clock and monotonic time, Unity frame timing, time-scale control, and ownership-safe pause handles for Unity Architect projects. | com.unityarchitect.core, com.unityarchitect.lifecycle |
| `com.unityarchitect.transition` | `0.1.0-beta.6` | Persistent startup and scene-handoff cover with serialized, cancellation-safe transitions and guided Unity setup. | com.unity.ugui, com.unityarchitect.core, com.unityarchitect.editor-ui |
| `com.unityarchitect.ui-navigation` | `0.1.0-beta.18` | Scene-scoped screen and popup navigation, Addressable target ownership, rollback-safe transitions, catalog authoring, and transactional popup tooling for Unity Architect projects. | com.unity.addressables, com.unity.ugui, com.unityarchitect.core, com.unityarchitect.editor-ui, com.unityarchitect.lifecycle, com.unityarchitect.presentation, com.unityarchitect.resource, com.unityarchitect.scene |


## Adoption review

For every module/provider identify package references, assembly references, module dependencies, installer/config assets, scene objects, Addressables/catalog entries, provider credentials and platform settings. Setup tools should be discoverable, idempotent and safe to rerun; do not add a custom Editor for a few clear fields.
