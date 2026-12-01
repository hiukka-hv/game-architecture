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

`Assets/UnityArchitect` owns the reusable platform. `Assets/Game` owns the
reference game's composition and content. A feature moves into a shared module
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
2. [GameApplicationCompositionRoot](../Assets/Game/Runtime/Bootstrap/GameApplicationCompositionRoot.cs)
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
