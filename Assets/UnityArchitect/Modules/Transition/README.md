# Transition

Transition provides the persistent visual owner used to cover scene changes,
startup work, and terminal boot failures. It combines a `CanvasGroup` view with
a serialized, cancellable `ITransitionService`.

## Composition

`UnityTransitionView` must live under the persistent application root and own
its configured `CanvasGroup`. `UnityTransitionModule` validates that hierarchy,
validates `TransitionConfig`, initializes the requested startup alpha, and
registers one transition service for the application lifetime.

For a startup flow that must never expose an unready frame, keep
`TransitionConfig.StartCovered` enabled. The current Startup Settings tool
validates this requirement together with the Bootstrap transition overlay.

## Visual ownership

A scene change follows this contract:

1. cover the current screen;
2. activate, initialize, and enter the next visual owner;
3. unload the previous owner while the cover remains visible;
4. reveal only after the new screen is ready.

The cover blocks interaction whenever it is visibly present and releases
raycasts only after it is effectively transparent. The terminal boot-failure
handler covers immediately before presenting its fallback message.

## Concurrency and cancellation

Animated transitions are serialized so two callers cannot mutate the overlay
simultaneously. A canceled operation restores the alpha it owned before the
animation began. Immediate cover/reveal operations run only on the Unity main
thread and reject execution while another transition owns the gate.

Disposal cancels active and queued work. Synchronization resources are released
only after every pending operation has observed cancellation and completed its
cleanup. Repeated disposal is safe.

The service owns only transition alpha and input blocking. GameFlow owns the
decision to cover, swap content, recover a failure, and reveal; feature code
should not bypass that sequence for scene navigation.

## Configuration and tools

`TransitionConfig` contains only startup coverage and cover/reveal durations.
Edit it through the existing Startup Settings window or the default Inspector.
The module needs no dedicated Editor window or Runtime Debug page. Service
registration is already reported by the Health diagnostics page.

## Performance

The module has no `Update` or idle per-frame work. During an animation it writes
one clamped alpha and yields once per frame without creating a separate tween
object. This design target still requires device validation: profile transition
frames together with scene activation, canvas rebuilds, asset upload, managed
allocations, and worst-frame time in a Development Build.
