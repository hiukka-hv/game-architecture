# MVP

MVP provides scope-owned presenter composition for Unity views. It keeps
construction and service resolution out of view components while giving scene
loading one deterministic lifecycle to initialize, enter, exit, and dispose.

Use `IPresenterView` when another system owns visibility, such as a UI
Navigation target. Use `IView` when the presenter owns synchronous `Show` and
`Hide` behavior. `IView` extends `IPresenterView`, so existing visibility-owned
views remain source compatible.

## New project setup

MVP has no configuration asset or service registration. It depends only on
Unity Architect Core for the shared scope lifecycle contract. Add a reference
to `UnityArchitect.Platforms.Unity.MVP` from the feature assembly, then create
an `IView`, a `Presenter<TView>`, and a `PresenterBinder` for the feature.

Place the binder under the owning `ViewRoot`. Its Inspector can collect binders
owned by that root in hierarchy order and validate null, duplicate, missing,
and nested-root ownership errors before Play Mode. `ViewRoot` implements Core
`IScopeLifecycleParticipant`; it can be registered with `UnitySceneRoot` when
Scene is installed, but MVP does not depend on Scene.

## Ownership

The normal scene ownership chain is:

`UnitySceneRoot -> ViewRoot -> PresenterCollection -> IPresenter`

An instantiated target may instead initialize the same `ViewRoot` through an
explicit scope-lifecycle bridge. The bridge, not the Addressable prefab or the
presenter, receives the owning scope's service provider.

When Scene is installed, `UnitySceneRoot` initializes each registered
participant with the scene service provider without knowing about MVP. A
`ViewRoot` builds presenters through its serialized `PresenterBinder`
components and owns those presenter instances exclusively until disposal. A
binder must not return a singleton or presenter shared with another owner.

The presenter references its view but does not destroy the Unity component.
Unity scene ownership destroys the view hierarchy after presenter cleanup.

## Lifecycle contract

Initialization prepares subscriptions and validates state. Activation begins
interactive behavior; deactivation stops it without releasing ownership.
Disposal releases subscriptions and resources permanently. Successful repeated
calls are safe, while activation before initialization and use after disposal
fail explicitly.

`Presenter<TView>` rolls back failed initialization through `OnDispose` and
failed activation through `OnDeactivate`. Therefore:

- `OnDispose` must tolerate partial initialization and disposal before
  initialization;
- `OnDeactivate` must tolerate partial activation;
- subscription and host attachment created in `OnInitialize` must be released
  in `OnDispose`;
- active-only work created in `OnActivate` must be released in `OnDeactivate`.

Collections initialize and activate in authoring order, then roll back,
deactivate, and dispose in reverse order. Cleanup continues after individual
failures and reports aggregated exceptions.

## Authoring a feature

Create an `IView` component, a presenter derived from `Presenter<TView>`, and a
`PresenterBinder` that combines serialized view references with scene services.
Add the binder to its `ViewRoot`, then add that root to the owning
`UnitySceneRoot`. Binders and view roots must belong to their configured owner
hierarchy; duplicate references are rejected during initialization.

The MVP lifecycle is intentionally synchronous and runs on the Unity main
thread. Keep cancellable animation, loading, and other asynchronous work in an
explicit view or GameFlow operation with caller and destruction cancellation;
do not hide fire-and-forget work inside lifecycle hooks.

The module performs setup allocations during scene initialization but has no
per-frame loop. Presenter callbacks should avoid redundant UI updates and
steady-state managed allocations. This module needs neither a custom Editor
window nor a Runtime Debug page; normal scene authoring and focused feature
diagnostics are the appropriate workflows.
