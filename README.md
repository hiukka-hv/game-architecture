# Unity Architect

A reusable Unity architecture for mobile games: an application core with dependency injection and module ordering, a startup pipeline, and optional modules (save, audio, ads, IAP, analytics, UI navigation and more) that you add one by one. `Assets/Game` is a reference game that shows how to compose them.

Target engine: **Unity 6000.3.10f1** (`ProjectSettings/ProjectVersion.txt`). Current version: see [CHANGELOG.md](CHANGELOG.md).

## Layers

```
Core -> Systems (engine-independent modules) -> Platforms.Unity (Unity adapters) -> GameFlow -> Game
```

| Location | Purpose |
| --- | --- |
| `Assets/UnityArchitect/Foundation` | Core (DI, application, modules), Unity bootstrap, GameFlow, shared Editor UI |
| `Assets/UnityArchitect/Modules` | Optional capabilities; each has tests and, where needed, provider adapters (most have a README) |
| `Assets/UnityArchitect/Providers` | Shared SDK integration (Firebase, AppLovin MAX, Adjust) |
| `Assets/Game` | Application shell: composition, configuration and presentation from boot to the Menu |
| `Tools` | Packaging, public API inventory, source checks, Editor automation |
| `Documentation` | [Architecture](Documentation/Architecture.md), [Project Structure](Documentation/ProjectStructure.md) |

No runtime code under `Assets/UnityArchitect` references `Assets/Game` types; the only link left is a test-assembly exception in PlayerProgress (see the changelog). Your own content goes under `Assets/Game` (scene, config and popup authoring tools default to that folder).

## Game templates

`main` is the core plus the application shell. Each game genre is a `template/<genre>` branch that adds its own feature folder; `template/level-base` is the first. Changes to the core or the startup flow are made on `main` and merged into the templates. Rules and steps: [Templates and branches](Documentation/Templates.md); scaffolding and branch checks: [Template tools](Tools/UnityArchitect.Templates/README.md).

## Start a new game

Create a starter project that contains the Foundation packages and a minimal `Assets/Game`:

```sh
python -B Tools/UnityArchitect.Packaging/create_foundation_starter.py <new-project-path>
# Review the selection, then repeat with --apply.
```

Open the new project with Unity 6000.3, run **Tools > Foundation > Create Starter Scenes**, then play the Bootstrap scene. Add capabilities later with `update_foundation_packages.py`. Details: [Packaging tools](Tools/UnityArchitect.Packaging/README.md).

## Add a module to your game

Each module README under `Assets/UnityArchitect/Modules/<Module>` explains setup, an installer example and its tests. The Core README ([Foundation/Core](Assets/UnityArchitect/Foundation/Core/README.md)) shows how an application is built from modules and installers.

## Modules

Parts defined in `Tools/UnityArchitect.Packaging/packages`; games install them grouped in bundles over git
([Packaging](Tools/UnityArchitect.Packaging/README.md#bundles-over-git-what-games-install)):

| Package | Version | Summary |
| --- | --- | --- |
| `com.unityarchitect.adjust-integration` | 0.1.0-beta.1 | Adjust attribution for Unity Architect: an analytics provider for mapped events, ad revenue from the advertising service, attribution user properties and a purchase reporter, started by the game's analytics consent. |
| `com.unityarchitect.advertising.admob` | 0.1.0-beta.12 | Google Mobile Ads provider adapter for Unity Architect Advertising, including Google UMP advertising consent, AdMob-native callbacks, and placement assets. |
| `com.unityarchitect.advertising.applovin-max` | 0.1.0-beta.20 | Complete AppLovin MAX provider for Unity Architect Advertising, including shared SDK initialization, advertising consent coordination, provider-native callbacks, and placement assets. |
| `com.unityarchitect.advertising` | 0.1.0-beta.28 | Provider-neutral advertising contracts, placement policy, lifecycle-safe presentation ownership, Unity catalog authoring, and validation tooling. |
| `com.unityarchitect.analytics.firebase` | 0.1.0-beta.9 | Google Analytics for Firebase provider adapter with event and User Property validation, collection synchronization, platform build checks, and shared Firebase initialization. |
| `com.unityarchitect.analytics` | 0.1.0-beta.5 | Provider-neutral analytics contracts, immutable typed requests, Variable-backed User Properties, bounded pre-initialization queueing, lifecycle-aware delivery, and Unity composition. |
| `com.unityarchitect.audio` | 0.1.0-beta.8 | Engine-independent audio contracts, lifecycle-safe Addressable music and SFX playback, pooled Unity sources, and focused audio authoring tools for Unity Architect projects. |
| `com.unityarchitect.authentication` | 0.1.0-beta.2 | Provider-neutral player account commands with a Unity Authentication implementation and a Unity Player Accounts adapter. |
| `com.unityarchitect.automation` | 0.1.0-beta.1 | Editor-only bridge that lets Tools/UnityArchitect.Automation ask an open editor to refresh, compile, run focused Edit Mode tests, run Editor commands and drive Play Mode through request and result files in Library. |
| `com.unityarchitect.platforms.unity.bootstrap` | 0.1.0-beta.9 | Unity application bootstrap, installer composition, scene consumer initialization, and initial-scene release ownership for Unity Architect projects. |
| `com.unityarchitect.core` | 0.1.0-beta.15 | Engine-independent application lifecycle, dependency injection, module ordering, and diagnostics contracts for Unity Architect projects. |
| `com.unityarchitect.diagnostics` | 0.1.0-beta.2 | Unity runtime host for the debug page contracts in Unity Architect Core: an on-device page menu, log shortcut and allow-list gate. |
| `com.unityarchitect.editor-ui` | 0.1.0-beta.1 | Shared Editor-only authoring controls and layout contracts for Unity Architect tools. |
| `com.unityarchitect.events` | 0.1.0-beta.4 | Authoring-friendly ScriptableObject event channels, runtime variables, constant-or-variable references, and inspectable ownership-safe subscriptions. |
| `com.unityarchitect.integration.firebase` | 0.1.0-beta.7 | Shared process-wide Firebase App dependency validation and initialization for optional Unity Architect provider adapters. |
| `com.unityarchitect.gameflow` | 0.1.0-beta.7 | Ordered application startup, scene-flow steps, progress, diagnostics, failure policy, and Editor pipeline authoring for Unity Architect projects. |
| `com.unityarchitect.haptics` | 0.1.0-beta.3 | Semantic haptics contracts, enable and rate-limit policy, and a main-thread-safe Unity mobile vibration provider for Unity Architect projects. |
| `com.unityarchitect.iap` | 0.1.0-beta.8 | Provider-neutral purchase contracts, Unity IAP v5 adapter, explicit idempotent fulfillment, bounded lifecycle handling, and focused configuration authoring. |
| `com.unityarchitect.input` | 0.1.0-beta.3 | Engine-independent input maps, typed actions, reference-counted ownership and suspension, and an isolated Unity Input System adapter for Unity Architect projects. |
| `com.unityarchitect.inspector` | 0.1.0-beta.1 | Reusable Inspector attributes, Hierarchy decoration and an asset reference finder for Unity Architect projects. |
| `com.unityarchitect.levelbase` | 0.1.0-beta.14 | Level-based game template on the shell: Gameplay scene and route, level modes and catalogs, missions, pause, result and win flow, with AppLovin MAX ads and Firebase analytics and remote config. |
| `com.unityarchitect.level-flow` | 0.1.0-beta.2 | Attempt lifecycle for level-based games: load, play, win with idempotent progress commit, loss, optional revival and Addressable level ownership. |
| `com.unityarchitect.lifecycle` | 0.1.0-beta.2 | Unity application callbacks, thread-safe lifecycle subscriptions, low-memory signaling, and deterministic shutdown for Unity Architect projects. |
| `com.unityarchitect.local-notifications` | 0.1.0-beta.8 | Provider-neutral local notification ownership and data-driven scheduling with Android/iOS Unity adapters, explicit permission lifecycle, and focused setup tooling. |
| `com.unityarchitect.localization` | 0.1.0-beta.9 | Immutable localization tables, deterministic fallback and formatting, config-driven composition, and an Editor workflow for locale authoring, CSV exchange, and reviewed Google Cloud translation. |
| `com.unityarchitect.logging` | 0.1.0-beta.3 | Engine-independent logging contracts, Unity console output, optional data-driven filtering, and focused Editor validation for Unity Architect projects. |
| `com.unityarchitect.mvp` | 0.1.0-beta.6 | Scene-owned presenter composition, deterministic lifecycle, binder validation, and focused Unity Editor authoring for Unity Architect projects. |
| `com.unityarchitect.network` | 0.1.0-beta.5 | Engine-independent network status, retry, and connectivity contracts with lifecycle-aware Unity interface monitoring and backend endpoint probing. |
| `com.unityarchitect.optimization` | 0.1.0-beta.1 | Editor-only, profile-driven import policy and size analysis that reduces imported asset cost and build size without hiding quality tradeoffs. |
| `com.unityarchitect.player-progress` | 0.1.0-beta.3 | Typed player progress sections, profile sessions, validation, and durable local checkpoints backed by Unity Architect Save. |
| `com.unityarchitect.pooling` | 0.1.0-beta.4 | Engine-independent object pools and ownership-safe Addressables GameObject pooling with explicit scene or application lifecycle integration for Unity Architect projects. |
| `com.unityarchitect.presentation.localization.ugui` | 0.1.0-beta.3 | Optional TextMeshPro localization bindings driven automatically by the shared Presentation UI scope. |
| `com.unityarchitect.presentation.mvp` | 0.1.0-beta.2 | Optional MVP lifecycle integration driven by the shared Presentation UI scope. |
| `com.unityarchitect.presentation.ugui` | 0.1.0-beta.8 | UGUI adapters for Presentation buttons, value controls, feedback, loading, and safe areas. |
| `com.unityarchitect.presentation` | 0.1.0-beta.3 | UI button and value-control contracts plus a shared Unity scope lifecycle without a concrete rendering dependency. |
| `com.unityarchitect.privacy.app-owned` | 0.1.0-beta.2 | A privacy consent provider that stores one application-owned consent decision per purpose and invalidates it when the policy version changes. |
| `com.unityarchitect.privacy` | 0.1.0-beta.7 | Provider-neutral privacy consent contracts, fail-closed policy, lifecycle-safe operation ownership, and Unity catalog composition. |
| `com.unityarchitect.quality` | 0.1.0-beta.4 | Stable quality preset contracts, Unity quality-level and frame-rate application, and focused configuration authoring for Unity Architect projects. |
| `com.unityarchitect.remote-config.firebase` | 0.1.0-beta.4 | Firebase Remote Config provider adapter with typed schema conversion, configurable fetch policy, active-config build validation, and shared Firebase initialization. |
| `com.unityarchitect.remote-config` | 0.1.0-beta.4 | Provider-neutral typed Remote Config snapshots, JSON, platform provider-key mapping, optional cache fallback, optional Scriptable Variable outputs, Unity composition, and cached Editor authoring. |
| `com.unityarchitect.resource` | 0.1.0-beta.4 | Engine-independent resource ownership contracts, Addressables-backed Unity loading and instantiation, explicit handle cleanup, and leak diagnostics for Unity Architect projects. |
| `com.unityarchitect.save` | 0.1.0-beta.3 | Versioned save contracts, migration and corruption detection, atomic Unity file storage, JSON serialization, shared SaveKey authoring, and focused Editor save management for Unity Architect projects. |
| `com.unityarchitect.scene` | 0.1.0-beta.8 | Scene contracts, Addressable Unity loading, scoped scene services, catalog assets, and Editor authoring for Unity Architect projects. |
| `com.unityarchitect.scheduling` | 0.1.0-beta.2 | Budgeted Unity-thread scheduling with scaled or unscaled time, cancellation-safe handles, repeating callbacks, and bounded failure policy for Unity Architect projects. |
| `com.unityarchitect.shell` | 0.1.0-beta.13 | The application shell every game starts from: Bootstrap, Splash, Loading, Menu and Persistent scenes, startup flow, services, popups and settings, extended by a game's feature sets. |
| `com.unityarchitect.threading` | 0.1.0-beta.3 | Bounded worker-to-main-thread dispatch, cancellation-safe async invocation, backpressure, and configurable PlayerLoop budgets for Unity Architect projects. |
| `com.unityarchitect.time` | 0.1.0-beta.2 | Wall-clock and monotonic time, Unity frame timing, time-scale control, and ownership-safe pause handles for Unity Architect projects. |
| `com.unityarchitect.transition` | 0.1.0-beta.9 | Persistent startup and scene-handoff cover with serialized, cancellation-safe transitions and guided Unity setup. |
| `com.unityarchitect.tutorial` | 0.1.0-beta.3 | Data-driven tutorials: start and finish conditions, step queue, input gating, saved completion, and a prefab overlay that highlights run-time or UI targets. |
| `com.unityarchitect.ui-navigation` | 0.1.0-beta.20 | Scene-scoped screen and popup navigation, Addressable target ownership, rollback-safe transitions, catalog authoring, and transactional popup tooling for Unity Architect projects. |

All packages are `0.1.0-beta.*`: the API can still change before `1.0.0`.

## Verify

```sh
python -B Tools/UnityArchitect.Validation/check_source.py   # package catalog + Python tool tests, no Unity needed
```

Pick the Unity tests of a change and its users with `find_tests.py`, then run them in a slot of their own with
`unity_slots.py` ([Automation](Tools/UnityArchitect.Automation/README.md)). Source checks do not compile C# or run
Unity tests.

## Before you ship a game

- Replace the Firebase configuration files (`google-services.json`, `google-services-desktop.json`) with your own project's files, and never commit production keys.
- Provide your own AdMob/MAX identifiers, privacy policy and store settings; the template carries no production ids.
- Provider adapters that need an SDK (Firebase, AdMob, AppLovin MAX) are gated by package requirements; install the SDKs you use.
- Run the device tests that your target stores require; Edit Mode tests do not prove provider or device behavior.

## Status and limits

- This is a beta template. Modules were reviewed against source one by one (open items in [Documentation/Backlog.md](Documentation/Backlog.md)), but real provider and device behavior (ads, purchases, notifications, cloud save) needs your own testing.
- The AdMob adapter has not been compiled against the SDK in this repository.
- Released under the [MIT License](LICENSE).
