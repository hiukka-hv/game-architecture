---
document_id: "UA-MODULE-INDEX"
title: "Module Index"
document_type: "module-index"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-19T19:10:24.1227590Z"
project_fingerprint: "08fae4e4ce4eb21497c9154af602a1e115a09c73a6a05804a98fc61a085f7d47"
source_scope:
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# Module Index

| Owner | Purpose | Curated ledger status | APIs |
|---|---|---|---:|
| [Advertising](Advertising.md) | Provider-neutral advertising contracts, placement policy, lifecycle-safe presentation ownership, Unity catalog authoring, and validation tooling. | Inventory Pending | 736 |
| [Analytics](Analytics.md) | Provider-neutral analytics contracts, immutable typed requests, Variable-backed User Properties, bounded pre-initialization queueing, lifecycle-aware delivery, and Unity composition. | Evidence Mapping | 157 |
| [ApplicationShell](ApplicationShell.md) | This directory is the editable layer for the current game. | Evidence Mapping | 983 |
| [Audio](Audio.md) | Engine-independent audio contracts, lifecycle-safe Addressable music and SFX playback, pooled Unity sources, and focused audio authoring tools for Unity Architect projects. | Inventory Pending | 102 |
| [Authentication](Authentication.md) | Provider-neutral account commands with a Unity Authentication implementation and Unity Player Accounts (UPA) adapter. This module is independent of PlayerProgress, Cloud Save and Game. Game owns provider visibility/order per platform, local progress preservation, cloud draining, account transitions and load decisions. | Not classified | 126 |
| [Bootstrap](Bootstrap.md) | Unity application bootstrap, installer composition, scene consumer initialization, and initial-scene release ownership for Unity Architect projects. | Evidence Mapping | 27 |
| [Core](Core.md) | Engine-independent application lifecycle, dependency injection, module ordering, and diagnostics contracts for Unity Architect projects. | Evidence Mapping | 135 |
| [Diagnostics](Diagnostics.md) | Diagnostics supplies the Unity runtime host for the engine-independent debug page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page providers and register only recurring workflows that are useful during development or on-device QA. | Evidence Mapping | 38 |
| [Events](Events.md) | Authoring-friendly ScriptableObject event channels, runtime variables, constant-or-variable references, and inspectable ownership-safe subscriptions. | Inventory Pending | 129 |
| [GameFlow](GameFlow.md) | GameFlow is a configured application-startup system. It executes ordered or parallel phases with explicit conditions, scopes, cancellation, retries, timeouts, progress, diagnostics, and failure policy. Scene steps delegate ownership to the Scene package instead of loading Unity scenes directly. | Integration Complete / Device Pending | 164 |
| [Haptics](Haptics.md) | Semantic haptics contracts, enable and rate-limit policy, and a main-thread-safe Unity mobile vibration provider for Unity Architect projects. | Inventory Pending | 49 |
| [IAP](IAP.md) | Provider-neutral purchase contracts, Unity IAP v5 adapter, explicit idempotent fulfillment, bounded lifecycle handling, and focused configuration authoring. | Evidence Mapping | 218 |
| [Input](Input.md) | Engine-independent input maps, typed actions, reference-counted ownership and suspension, and an isolated Unity Input System adapter for Unity Architect projects. | Evidence Mapping | 66 |
| [Lifecycle](Lifecycle.md) | Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects. | Inventory Pending | 15 |
| [LocalNotifications](LocalNotifications.md) | Provider-neutral local notification ownership and data-driven scheduling with Android/iOS Unity adapters, explicit permission lifecycle, and focused setup tooling. | Inventory Pending | 208 |
| [Localization](Localization.md) | Immutable localization tables, deterministic fallback and formatting, config-driven composition, and an Editor workflow for locale authoring, CSV exchange, and reviewed Google Cloud translation. | Inventory Pending | 73 |
| [Logging](Logging.md) | Engine-independent logging contracts, Unity console output, optional data-driven filtering, and focused Editor validation for Unity Architect projects. | Runtime Verified | 39 |
| [MVP](MVP.md) | Scene-owned presenter composition, deterministic lifecycle, binder validation, and focused Unity Editor authoring for Unity Architect projects. | Runtime Verified | 48 |
| [Network](Network.md) | Engine-independent network status, retry, and connectivity contracts with lifecycle-aware Unity interface monitoring and backend endpoint probing. | Evidence Mapping | 111 |
| [Optimization](Optimization.md) | Unity Architect Optimizer is an Editor-only, profile-driven workflow for reducing imported asset cost and build size without hiding quality tradeoffs. It discovers the current Unity version and configured build target at runtime. Supported targets come from verified importer adapters rather than fixed product limits. | Evidence Mapping | 139 |
| [PlayerProgress](PlayerProgress.md) | PlayerProgress owns typed local sessions, durable checkpoints and pending upload journals. Game integrates guest startup, account switching, whole-game cloud save/load (including settings), route-init restoration and provider-owned QA lookup. Authentication and cloud transports remain separate adapters; the domain journal itself performs no network requests. Implementation does not imply that all providers, platforms or recovery paths have completed acceptance; consult the Game guide and dated verification records for those boundaries. | Not classified | 269 |
| [Pooling](Pooling.md) | Engine-independent object pools and ownership-safe Addressables GameObject pooling with explicit scene or application lifecycle integration for Unity Architect projects. | Inventory Pending | 33 |
| [Presentation](Presentation.md) | UI button and value-control contracts plus a shared Unity scope lifecycle without a concrete rendering dependency. | Evidence Mapping | 235 |
| [Privacy](Privacy.md) | Provider-neutral privacy consent contracts, fail-closed policy, lifecycle-safe operation ownership, and Unity catalog composition. | Inventory Pending | 168 |
| [Quality](Quality.md) | Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects. | Inventory Pending | 48 |
| [RemoteConfig](RemoteConfig.md) | Provider-neutral typed Remote Config snapshots, JSON, platform provider-key mapping, optional cache fallback, optional Scriptable Variable outputs, Unity composition, and cached Editor authoring. | Evidence Mapping | 125 |
| [Resource](Resource.md) | Engine-independent resource ownership contracts, Addressables-backed Unity loading and instantiation, explicit handle cleanup, and leak diagnostics for Unity Architect projects. | Evidence Mapping | 44 |
| [Save](Save.md) | Versioned save contracts, migration and corruption detection, atomic Unity file storage, JSON serialization, shared SaveKey authoring, and focused Editor save management for Unity Architect projects. | Evidence Mapping | 88 |
| [Scene](Scene.md) | Scene contracts, Addressable Unity loading, scoped scene services, catalog assets, and Editor authoring for Unity Architect projects. | Evidence Mapping | 110 |
| [Scheduling](Scheduling.md) | Budgeted Unity-thread scheduling with scaled or unscaled time, cancellation-safe handles, repeating callbacks, and bounded failure policy for Unity Architect projects. | Inventory Pending | 24 |
| [Threading](Threading.md) | Bounded worker-to-main-thread dispatch, cancellation-safe async invocation, backpressure, and configurable PlayerLoop budgets for Unity Architect projects. | Inventory Pending | 20 |
| [Time](Time.md) | Wall-clock and monotonic time, Unity frame timing, time-scale control, and ownership-safe pause handles for Unity Architect projects. | Inventory Pending | 24 |
| [Transition](Transition.md) | Persistent startup and scene-handoff cover with serialized, cancellation-safe transitions and guided Unity setup. | Evidence Mapping | 52 |
| [UINavigation](UINavigation.md) | The Create Popup workflow supports three explicit ownership models: | Inventory Pending | 183 |
