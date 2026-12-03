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

The package requires Unity Input System `1.19.0`. Unity Package Manager resolves
that Registry dependency during package import, while Unity Architect Package
Setup reports whether the requirement is ready. In a fresh consumer, set Active
Input Handling to **Input System Package (New)** (or **Both** only when legacy
input is deliberately retained) and complete Unity's requested Editor restart.

Author bindings with Unity's Input Actions editor; this module intentionally
does not duplicate that workflow with another Editor window. A mobile joystick
can use Unity Input System's `OnScreenStick` targeting a control such as
`<Gamepad>/leftStick`, while gameplay reads the same `System.Numerics.Vector2`
action used by a physical gamepad or a keyboard 2D composite. Character motion,
dead zones beyond the authored binding, smoothing, and physics remain game
behavior rather than Input package responsibilities.

String fields that persist map or action IDs can use `InputMapIdAttribute` and
`InputActionIdAttribute`. Choose **Input Asset Context** on each field using the
same InputActionAsset supplied to the consumer's runtime Input module. This is
temporary Editor context, not a serialized runtime assignment or automatic owner
inference. After an Editor reload, select context again. Map/action definitions
and bindings remain authored in Unity's Input Actions editor.

Choices are scoped to that asset. An action field uses its paired map property;
an absent or ambiguous map yields no action choices. Existing strings remain
unchanged when context or a referenced entry is missing. The picker validates the
asset snapshot, current map/action membership and all target snapshots before
committing. Changing a paired map, editing the asset or changing a target while
the picker is open rejects the write with feedback. Reopen to select current
values. Accepted changes support Undo. Multiple selected objects require a
compatible paired map and intentionally selected common asset context.

The Unity adapter clones the configured `InputActionAsset` once during service
construction. Runtime enable state, callbacks, and disposal therefore belong
to the input service and cannot mutate the project asset or a `PlayerInput`
instance that uses the same source asset.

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

## Temporary suspension

Use `AcquireSuspension` when input must stop temporarily without losing its
owners, for example during application focus loss, pause coordination, or a
committing screen transition. The first suspension handle disables every map.
Maps acquired or explicitly enabled while suspended record their ownership but
remain disabled. Disposing the last suspension handle restores only maps that
still have an active map handle or explicit enable request.

Suspension handles are reference counted and idempotent. Keep focus, pause,
modal, and transition policies in the Game layer; the Input module does not add
a host or decide automatically which application lifecycle event should suspend
input. `DisableAll` is destructive: it invalidates map and suspension handles,
clears explicit ownership, and is intended for shutdown or a full reset.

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

`ValueChanged` reads from the `InputAction.CallbackContext` that triggered the
event rather than polling the action afterward. This preserves the value
evaluated for that callback when several controls can drive one action. It does
not expose Unity control or device objects through the engine-independent
contract; advanced multi-touch identity is a project-specific adapter concern.

## Rebinding and persistence

Binding authoring should use Unity's Input Actions editor. Runtime rebinding is
a separate project workflow: the Unity adapter may export and import binding
override data, while the Game layer decides when and where that data is stored
through the Save module. Input must not depend directly on Save, and a custom
Editor or Runtime Debug page should only be added when a repeated project or
device workflow justifies it.

## Performance and validation

Map and action lookup uses cached dictionaries. Typed reader delegates are
created once per requested value type, and normal value reads and callbacks do
not allocate managed memory in the module. Handle acquisition, runtime asset
construction, and first typed-action lookup are lifecycle operations and may
allocate.

Compilation does not prove device behavior. Validate focus/pause ownership,
touch bindings, callback ordering, and steady-state allocation in a Development
Build with the consuming project's actual `InputActionAsset`.

## Callback failures

`IInputAction` events (`Started`, `Performed`, `Canceled`) and `ValueChanged`
are raised directly from Input System callbacks so they do not allocate. A
subscriber that throws stops the subscribers after it and the exception reaches
Unity's callback handler, which logs it. Subscribers should catch their own
failures.

## Example

```csharp
IInputMapHandle gameplay = input.AcquireMap("Gameplay");          // main thread
IInputValueAction<System.Numerics.Vector2> move =
    input.GetMap("Gameplay").GetValueAction<System.Numerics.Vector2>("Move");
System.Numerics.Vector2 direction = move.Value;                                    // read each frame without allocation
input.GetMap("Gameplay").GetAction("Jump").Performed += OnJump;

using (input.AcquireSuspension())   // for example while a transition commits
{
    // every map is disabled; owners are restored when the last suspension is disposed
}

input.GetMap("Gameplay").GetAction("Jump").Performed -= OnJump;
gameplay.Dispose();
```

`System.Numerics.Vector2` is the contract type; convert it to `UnityEngine.Vector2`
at the boundary if needed.
