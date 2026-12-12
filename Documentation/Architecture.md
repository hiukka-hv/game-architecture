# Architecture

## Purpose and status

Unity Architect is a reusable Unity game architecture. This document records the
requested target and constraints; it is not a claim that every rule has been
implemented or verified. See [Project Structure](ProjectStructure.md) for source
locations. Preserve existing behavior and compatibility during
bounded, individually approved refactors.

## Responsibilities and dependencies

Arrows below mean that the consumer may depend on the named responsibility, not
that every assembly must reference every lower layer.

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

`Assets/UnityArchitect` owns the reusable platform. `Assets/Game` owns each
project's composition and content, one folder per project: `Shell` for the
application shell, then a template's or game's own folder. A feature moves into a shared module
only for a demonstrated common responsibility. Folder placement alone does not
justify an assembly, service, interface or abstraction.

## Frozen Core

Dependency Injection, Packages, Application and Modules are frozen boundaries.
Preserve their existing public APIs and contracts; report any proposed contract
change, impact and migration for separate approval. Use the existing DI system.
Core runtime is pure C#: no UnityEngine, MonoBehaviour, ScriptableObject,
Addressables, UniTask or ZLinq. Core asynchronous APIs use `Task` and
`CancellationToken`.

## Composition and lifecycle

Bootstrap constructs the application and starts GameFlow. Composition chooses
services and providers before execution. Use declared module and installer
dependencies for ordering, not Inspector or hierarchy order. GameFlow owns the
startup sequence; feature startup must not bypass it.

Every mutable state, scope, subscription and resource has an explicit owner.
Validate input before observable mutation. Cancellation of a caller must not
abandon cleanup after ownership commits. Cleanup and failures remain observable;
retry only work whose contract permits it. Release Addressables handles exactly
once, keep Unity object access on the main thread and do not synchronously block
that thread. Preserve a valid visual owner until a scene or screen handoff commits.

Game owns business rules, route policy and feature data meaning. Shared Save
mechanisms do not own feature schema or entitlement policy. Configuration owns
variable content, provider choices and tunable values; preserve saved IDs and
serialized references. Use calls for operations needing a result and events for
committed facts observed independently.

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
not every caller, configuration or failure path. The Bootstrap scene exists,
but its live composition and startup experience have not been revalidated.

## Compatibility and verification

Preserve public APIs, serialized data, scene and prefab references, asset GUIDs,
save keys and other persisted identifiers. Do not move or rename assets without
their `.meta` files and an explicit migration plan. Review and refactor for a
concrete problem rather than file count or line count.

For each component identify its owner, consumers, end-to-end flow, lifecycle,
dependencies, protected contracts, evidenced problems, exact changed files and
verification before requesting approval. Report source analysis, automated
checks, actual-host workflow verification and remaining work separately.
Measure target-device frame time and allocations before claiming performance.

Genre templates and extension points follow demonstrated consumer needs after
the platform is stable; they are not required layers or evidence of reuse.

## Architecture decisions (2026-12-02)

Recorded after a system-level review. Module audits apply these decisions.

Changes to make:

1. Done: Unity Lifecycle and Pooling do not depend on Bootstrap. Their modules
   take the host object or root transform instead of the bootstrap context.
2. Unity RemoteConfig depends on the Save contracts (`Systems.Save`) only, not
   on the Unity Save adapter.
3. ScriptableObject event bridges of Analytics and RemoteConfig move to
   optional assemblies, so those modules do not require Events.
4. One Play Mode integration test covers Bootstrap, GameFlow, the initial
   route and shutdown.
5. Publishing a scene service scope reports a scene service that hides a
   shared service of the same type.

Conventions:

- **Ordering.** Module `Dependencies` order service registration. Installer
  `InstallAfter` orders only builder side effects (for example configuration
  an installer applies before others install). Both stay; do not use one for
  the other's job.
- **Events.** Modules communicate through C# events and service calls.
  ScriptableObject event channels are a designer-facing bridge only and live
  in Game or in optional bridge assemblies, never in a module's required path.
- **Event thread.** Service events reach observers on the Unity main thread
  unless the interface documents otherwise.
- **Observer failures.** C# events are raised so that one failing observer
  cannot stop the others, and the failure is logged (`SafeEventInvoker`).
- **File size.** Split a class by responsibility, not by line count. A
  cohesive class may exceed 500 lines (up to about 800) instead of being cut
  into partial files that each show part of one behavior. Methods still aim
  for about 60 lines.
- **Module registration.** Every reusable module exposes one documented way to
  install it. A Unity module registers everything it needs and never declares
  a dependency on a module it registers itself. A guide for adding a service or feature end to end is to be
  written with the first module audit.

Deferred: crash reporting, deep links, forced app update, Addressables catalog
updates, build environment configuration; sharing one fade primitive between
Transition and UINavigation; folding PresentationMVP into MVP.
