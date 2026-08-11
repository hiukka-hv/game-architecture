# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- Unity Input System `1.19.0`.

Unity Package Manager resolves Input System from the Unity Registry when this
package is imported. The bundled `package-requirements.json` lets Unity
Architect Package Setup validate the installed version. In a fresh project,
set Active Input Handling to **Input System Package (New)** (or deliberately
choose **Both**) and complete Unity's requested Editor restart.

## Adoption

Create or select the consuming game's `InputActionAsset`, then add `InputModule`
and `UnityInputModule(inputActionAsset)` to application composition. The Unity
module declares its dependency on the Domain module, so initialization does not
depend on hierarchy or Inspector component order.

The package does not ship action names, bindings, control schemes, generated
input classes, or a default asset. Those are game content. The adapter clones
the selected asset once, so runtime enable state, callbacks, and disposal do not
mutate the authored asset or a `PlayerInput` instance sharing it.

Use `AcquireMap` for feature-owned map activation and dispose its handle at the
feature, presenter, state, or scene lifecycle boundary. Multiple handles share
ownership safely. Use `AcquireSuspension` for temporary pause, focus, modal, or
transition policies; disposing the final suspension restores only maps that
still have owners. Unity map mutation and handle disposal belong on the main
thread.

Value actions support `bool`, `float`, `System.Numerics.Vector2`, and
`System.Numerics.Vector3`. For example, keyboard, gamepad, and mobile
`OnScreenStick` bindings may all drive one `Vector2` `Move` action. The package
reports that value; character movement, physics, smoothing, and game-specific
dead-zone policy remain in the consuming project.

## Editor tooling

Use Unity's Input Actions editor for maps, actions, bindings, processors, and
control schemes. This package intentionally adds no duplicate Editor window.
Runtime rebinding UI and persistence are project workflows; persist binding
overrides through project composition without making Input depend on Save.

## Validation boundary

Compilation validates API and assembly compatibility. Validate real keyboard,
gamepad, touch, focus/pause ownership, callback ordering, and steady-state
allocation with the consuming project's actual asset in Play Mode and on target
devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
