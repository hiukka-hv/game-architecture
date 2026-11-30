# Architecture Map

One-page orientation for people and agents: read this first, then follow the
links for detail. Written on 2026-11-28 from the architecture manifest generated
by the Unity Editor that day (`query_architecture.py doctor`: fresh, 9/9 checks,
no errors), `ARCHITECTURE.md`, the generated module index and current folder
layout. It describes structure, not runtime behavior: performance, device and
provider behavior stay unverified unless a linked record says otherwise.

It summarizes and links; it decides nothing. On any conflict,
[`ARCHITECTURE.md`](../ARCHITECTURE.md) owns approved rules and the linked
documents own their detail (see the [Documentation Standard](README.md)).

Update this map when a layer, module, scene, startup phase or dependency rule
changes. For counts and lists that drift, query the manifest instead of copying
numbers here:

```text
python .agents/skills/unity-architecture/scripts/query_architecture.py summary --compact
python .agents/skills/unity-architecture/scripts/query_architecture.py module <Name>
```

**Contents:** [Context](#1-context) · [Layers](#2-layers) ·
[Module anatomy](#3-module-anatomy) · [Startup and scenes](#4-startup-and-scenes) ·
[Module catalog](#5-module-catalog) · [Where to go next](#6-where-to-go-next)

## 1. Context

A reusable, production-oriented Unity architecture (Unity `6000.3`, Android and
iOS targets) plus a reference game that consumes it. External systems are
reached only through provider-neutral contracts and adapters:

| External system | Reached through |
| --- | --- |
| Firebase | Analytics, Remote Config (`Providers/Firebase`) |
| AppLovin MAX, AdMob | Advertising adapters (`Providers/AppLovinMAX`; AdMob assemblies are declared but not compiled in this configuration) |
| Unity IAP v5, stores | IAP adapter |
| Unity Authentication, Unity Player Accounts | Authentication adapter |
| Cloud save | PlayerProgress upload journal and Game-owned transport |
| Google Cloud translation | Localization Editor workflow only |

## 2. Layers

Arrows point from consumer to dependency. Approved direction (from
`ARCHITECTURE.md`): `Core -> Systems -> Platforms.Unity -> GameFlow -> Genres ->
Game`. `Genres` has no code yet.

```mermaid
flowchart TD
    Game["Game (Assets/Game)<br/>composition, features, content<br/>~400 C# files"]
    GameFlow["GameFlow<br/>startup phases, steps, scopes"]
    Platform["Platforms.Unity foundation<br/>Bootstrap, Automation, Editor UI"]
    Modules["Modules (32)<br/>Systems.X domain + Platforms.Unity.X adapter<br/>~830 C# files"]
    Providers["Providers<br/>Firebase, AppLovin MAX"]
    Core["Core<br/>lifecycle, DI, module ordering"]
    Game --> GameFlow --> Platform --> Modules --> Core
    Game --> Modules
    Providers --> Modules
```

| Layer | Location | Owns | Must not |
| --- | --- | --- | --- |
| Core | `Assets/UnityArchitect/Foundation/Core` | Application scope, DI, module ordering, diagnostics contracts | Reference Unity, SDKs or Game |
| Systems (module domain) | `Modules/<X>/Runtime/Domain` | Engine-independent contracts, policies, state | Reference Unity, SDKs or Game |
| Platforms.Unity | `Foundation/Platforms/Unity`, `Modules/<X>/Runtime/Unity` | `MonoBehaviour` hosts, Addressables, main-thread work, SDK adapters | Depend on Game or Editor at runtime |
| GameFlow | `Foundation/GameFlow` | Ordered/parallel startup phases, cancellation, retries, progress, failure policy | Load scenes directly (delegates to Scene) |
| Game | `Assets/Game` | Final composition, feature installers, presenters, routes, content policy | Be referenced by reusable code |

Rules that every change keeps (full list in `AGENTS.md` and `ARCHITECTURE.md`):
one owner per mutable state; installers stay thin; ordering is declared
(`InstallAfter`, module dependencies), never hierarchy or Inspector order;
Bootstrap constructs the app and starts GameFlow; a visual owner covers every
scene handoff.

Within Game, `UnityArchitect.Game.Gameplay` depends on the
`UnityArchitect.Game` shell. A replacement gameplay feature supplies a
Bootstrap installer, an application route, a progress definition contributor,
and its Addressables groups. The shell collects the feature's registrations,
including an optional legacy progress importer. See the [Game README](../Assets/Game/README.md)
for setup.

## 3. Module anatomy

Each module is a vertical slice in ports-and-adapters style. Example: Save.

```text
Assets/UnityArchitect/Modules/Save/
  Runtime/Domain/   UnityArchitect.Systems.Save           contracts + logic, no Unity
  Runtime/Unity/    UnityArchitect.Platforms.Unity.Save   Unity adapter, composition module
  Editor/           UnityArchitect.Platforms.Unity.Save.Editor   authoring tools
  Tests/Editor/     UnityArchitect.Platforms.Unity.Save.Tests    contract tests
```

Optional SDK code lives in its own assembly behind define constraints so
projects without that SDK still compile.

## 4. Startup and scenes

`UnityApplicationBootstrap` (Bootstrap scene) builds the application →
`GameApplicationCompositionRoot` installs Game feature installers in declared
order → `GameFlowRunner` runs the GameFlow pipeline: splash and loading first,
then persistent services, player, settings and network state, privacy and
consent, the initial route, and optional services last. The exact phase list
and order are owned by [Startup Flow](StartupFlow.md#summary).

| Scene id | Role |
| --- | --- |
| `persistent` | Shared services that survive navigation (shared scene scope) |
| `splash`, `loading`, `navigation-loading` | Visual owners during startup and route changes |
| `menu`, `gameplay` | Routes with their own local scene scope |

Standard: [Application Flow](ApplicationFlow.md). Detail: [Startup Flow](StartupFlow.md),
[generated startup page](UnityArchitect/Flows/StartupAndShutdown.md),
[routing and scenes](UnityArchitect/Flows/ApplicationRoutingAndScenes.md).

## 5. Module catalog

Verification status per module is owned by the curated API ledger and shown in
the [generated module index](UnityArchitect/Modules/README.md); it is evidence
state, not a quality score.

| Group | Modules |
| --- | --- |
| Runtime infrastructure | Logging, Threading, Time, Scheduling, Lifecycle, Events, Diagnostics |
| Data and content | Save, PlayerProgress, Resource, Pooling, RemoteConfig, Localization |
| Presentation | Presentation, MVP, UINavigation, Transition, Audio, Haptics, Quality, Input |
| Application flow | Bootstrap, GameFlow, Scene, Network |
| Services and providers | Advertising, Analytics, IAP, Authentication, Privacy, LocalNotifications |
| Editor only | Optimization |

## 6. Where to go next

| Need | Read |
| --- | --- |
| Where each kind of document lives | [Documentation Standard](README.md) |
| Approved target architecture and migration phases P0–P6 | [`ARCHITECTURE.md`](../ARCHITECTURE.md) |
| Standard application flow, startup targets and consent order | [Application Flow](ApplicationFlow.md) |
| How modules cooperate at runtime, and cross-module gaps | [Runtime Flows](RuntimeFlows.md) |
| Working rules, authoring standard, agent workflow | [`AGENTS.md`](../AGENTS.md) |
| Current refactor step and decisions | [`architecture-refactor-checkpoint.md`](../.agents/knowledge/architecture-refactor-checkpoint.md) |
| One module's purpose, setup and API | `Documentation/UnityArchitect/Modules/<Name>.md` |
| Dependencies and assemblies (generated) | [Architecture and dependencies](UnityArchitect/Project/ArchitectureAndDependencies.md) |
| Composition and ownership (generated) | [Composition and ownership](UnityArchitect/Project/CompositionAndOwnership.md) |
