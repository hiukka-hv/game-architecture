# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.

MVP has no external package, configuration asset, or service-registration
requirement. Scene integration is optional; the package does not depend on
Scene or GameFlow.

Use `IPresenterView` when another system owns visibility. Use `IView` when the
presenter owns synchronous `Show` and `Hide` behavior.

## Adoption

Create an `IPresenterView` (or visibility-owning `IView`), a presenter derived
from `Presenter<TView>`, and a
`PresenterBinder` that combines serialized view references with scoped
services. Place binders under their owning `ViewRoot` in explicit authoring
order.

The `ViewRoot` Inspector collects binders owned by that root and validates
null, duplicate, missing, and nested-root ownership errors. When Scene is
installed, register the root as a Core lifecycle participant on
`UnitySceneRoot`; otherwise another composition owner may drive the same
contract.

Initialization and activation run in authoring order. Rollback, deactivation,
and disposal run in reverse order and aggregate cleanup failures. Keep
asynchronous loading and animation in explicit cancellable operations rather
than hiding fire-and-forget work in synchronous MVP lifecycle hooks.

## Validation boundary

Compilation validates API and assembly compatibility. Validate feature input,
visible UI behavior, allocations, and lifecycle transitions in Play Mode and on
target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
