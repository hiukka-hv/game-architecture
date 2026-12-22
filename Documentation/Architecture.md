# Architecture

## Purpose and status

Unity Architect is a reusable Unity game architecture. This document records the
requested target and constraints; it is not a claim that every rule has been
implemented or verified. See [Project Structure](ProjectStructure.md) for source
locations. Preserve existing behavior and compatibility during
bounded, individually approved refactors.

## Responsibilities and dependencies

- **I1** A consumer depends only along the arrows below. An arrow means the consumer may depend on the named
  responsibility, not that every assembly must reference every lower layer.

```text
Game composition and features -> GameFlow, Unity adapters and reusable systems
GameFlow                      -> Core, scene contracts and required Unity adapters
Unity adapters                -> owning system contracts, Core, Unity and SDKs
Reusable systems              -> Core and explicitly declared system contracts
Core                          -> no Unity or game dependencies
Editor tools                  -> the owners they author or validate
```

| Responsibility | Owner |
| --- | --- |
| Application, dependency injection, modules and engine-independent lifecycle | Core |
| Reusable contracts and capability logic | Reusable systems |
| Unity objects, MonoBehaviour hosts, Addressables and SDK integrations | Unity platform and provider adapters |
| Application startup phases, ordered steps, progress and failure policy | GameFlow |
| Composition, product configuration, presentation and game-specific gameplay | Game |
| Repeated configuration, authoring and diagnosis | Editor tools |

`Assets/UnityArchitect` owns the reusable platform. `Assets/Game` owns each project's composition and content, one
folder per project. When a part moves into the core is [Reusable Parts](ReusableParts.md) (G2); folder placement
alone does not justify an assembly, service, interface or abstraction (B2, C17).

## Frozen Core

- **I2** Dependency Injection, Packages, Application and Modules are frozen boundaries. Preserve their public APIs and
  contracts and use the existing DI system; a proposed contract change, its impact and migration get separate
  approval.
- **I3** Core runtime is pure C#: no UnityEngine, MonoBehaviour, ScriptableObject, Addressables, UniTask or ZLinq.
  Core asynchronous APIs use `Task` and `CancellationToken`.

## Composition and lifecycle

Bootstrap constructs the application and starts GameFlow. Composition chooses services and providers before
execution.

- **I4** Order by declared dependencies, never by Inspector, hierarchy or component order. Module `Dependencies`
  order service registration; installer `InstallAfter` orders only builder side effects (for example configuration
  an installer applies before others install). Do not use one for the other's job.
- **I5** GameFlow owns the startup sequence; feature startup never bypasses it.
- **I6** Every mutable state, scope, subscription and resource has one explicit owner. Validate input before an
  observable change. A caller's cancellation never abandons cleanup after ownership commits; cleanup and failures
  stay observable; retry only work whose contract permits it. Keep a valid visual owner until a scene or screen
  handoff commits.
- **I7** Release Addressables handles exactly once, touch Unity objects on the main thread only and never block that
  thread synchronously.
- **I8** Use calls for operations that need a result and events for committed facts observed independently. Modules
  communicate through C# events and service calls; ScriptableObject event channels are a designer-facing bridge
  that lives in Game or in an optional bridge assembly, never in a module's required path.
- **I9** Service events reach observers on the Unity main thread unless the interface documents otherwise, and are
  raised so that one failing observer cannot stop the others; the failure is logged (`SafeEventInvoker`).
- **I10** Every reusable module exposes one documented way to install it. A Unity module registers everything it
  needs and never declares a dependency on a module it registers itself.

Game owns business rules, route policy and feature data meaning. Shared Save mechanisms do not own feature schema or
entitlement policy. Configuration owns variable content, provider choices and tunable values.

## Current composition flow

The following is a source observation, not a verified runtime result:

1. [UnityApplicationBootstrap](../Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs)
   discovers installers, validates configuration, builds the application and
   initializes consumers before starting its startup owner.
2. [GameApplicationCompositionRoot](../Assets/Game/Shell/Bootstrap/Runtime/GameApplicationCompositionRoot.cs)
   orders feature installers by their declared `InstallAfter` dependencies.
3. [ApplicationBuilder](../Assets/UnityArchitect/Foundation/Core/Runtime/Domain/Application/ApplicationBuilder.cs)
   builds modules and then the service resolver. Core's runtime asmdef has no
   explicit assembly references and disables engine references.
4. The current GameFlow assembly references Core, Scene, Bootstrap and UniTask;
   it is not an engine-independent assembly. Scene steps delegate to Scene, and
   Game-owned routing coordinates later route transitions.

Scene scopes use Core child scopes. Transition owns its visual effect and input
blocker; UI Navigation operates within a UI/scene scope. Player Progress owns a
profile-scoped session and local journal; Game coordinates identity and cloud
workflows. Presentation provides UI contracts and scope lifecycle, with an
optional MVP adapter. These observations cover representative source owners,
not every caller, configuration or failure path. `ApplicationStartupFlowTests` plays the Bootstrap scene through
startup and shutdown.

## Compatibility and verification

What must not change and how to find its users is A3 in [AGENTS.md](../AGENTS.md); moving and renaming is
[Naming › Renaming](Naming.md#renaming); what to trace and report before a change is [Workflow](Workflow.md).

- **I11** Measure target-device frame time and allocations before claiming performance.

Templates and their extension points are described in [Templates](Templates.md).

## Architecture decisions (2026-12-02)

Recorded after a system-level review. Module audits apply these decisions.

Done: Unity Lifecycle and Pooling take the host object or root transform instead of the bootstrap context; one
Play Mode test covers Bootstrap, GameFlow, the initial route and shutdown (`ApplicationStartupFlowTests`). The other
changes decided that day are open work in [Backlog](Backlog.md).

The conventions decided that day are I4 and I8–I10 above; class size is B1 in [AGENTS.md](../AGENTS.md).

Deferred: crash reporting, deep links, forced app update, Addressables catalog
updates, build environment configuration; sharing one fade primitive between
Transition and UINavigation; folding PresentationMVP into MVP.
