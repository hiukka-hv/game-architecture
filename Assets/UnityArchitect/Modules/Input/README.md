# Input

The Input module exposes engine-independent input maps and actions while the
Unity adapter owns the Unity Input System objects. Game code should depend on
`IInputService`, `IInputMap`, and `IInputAction` rather than directly depending
on `InputActionAsset`.

## Composition

Add `InputModule` and `UnityInputModule` to the application module collection.
`UnityInputModule` requires the project `InputActionAsset` and declares its
dependency on `InputModule`; hierarchy and Inspector component order must not
control initialization.

The core project intentionally does not provide a default input asset. Action
maps, control schemes, bindings, and generated input classes are game content
and should be defined by the project that consumes the architecture.

## Map ownership

Use `AcquireMap` for feature-owned input. It returns an `IInputMapHandle` and
keeps the map enabled until every active handle has been disposed. This allows
a gameplay feature, overlay, and transition to share a map without disabling
one another accidentally. Handles are idempotent.

`EnableMap` and `DisableMap` remain available for long-lived explicit state.
An explicit enable request and active handles are independent owners:
`DisableMap` only removes the explicit request and the map remains enabled while
handles are active. `DisableAll` clears every owner, invalidates existing
handles, and disables all maps.

With the Unity adapter, map mutation and handle disposal belong on the Unity
main thread. Dispose handles at the owning presenter, state, or scene lifecycle
boundary. Do not retain maps or actions after application shutdown.

## Lookup and value actions

Use `TryGetMap`, `TryGetAction`, and `TryGetValueAction` when content is
optional. The throwing `Get` variants are preferable when a missing map or
action indicates invalid project composition.

Value actions currently support `bool`, `float`, `System.Numerics.Vector2`, and
`System.Numerics.Vector3`. Typed readers are cached per value type and do not
box values during steady-state reads. Requesting the same action using two
different value types is rejected.

## Rebinding and persistence

Binding authoring should use Unity's Input Actions editor. Runtime rebinding is
a separate project workflow: the Unity adapter may export and import binding
override data, while the Game layer decides when and where that data is stored
through the Save module. Input must not depend directly on Save, and a custom
Editor or Runtime Debug page should only be added when a repeated project or
device workflow justifies it.
