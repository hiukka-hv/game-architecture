# Lifecycle

The Lifecycle module exposes Unity application callbacks through one shared
service without requiring feature services to own `MonoBehaviour` components.
`UnityLifecycleModule` creates its driver on the application host and declares
`UnityMainThreadModule` as a dependency, so construction and callback delivery
remain on the Unity main thread.

## Current state

`IUnityLifecycle.HasFocus`, `IsPaused`, and `IsQuitting` provide the latest
known application state. Focus is initialized from `Application.isFocused`.
Pause starts as `false` until Unity reports a pause transition, and quitting
becomes `true` before the first quitting callback is delivered.

Focus and pause events are emitted only when their value changes. Quitting is
emitted at most once. Consumers that need the current value should read the
property first and subscribe to the matching event for later transitions.
`LowMemory` forwards Unity's application memory warning so caches, pools, and
other feature-owned resources can release optional memory. It is a transient
signal and does not represent persistent application state.

## Subscription and delivery

Adding and removing handlers is thread-safe. All callbacks originate from the
Unity driver and are delivered on the Unity main thread. A failure in one
subscriber is logged and does not prevent later subscribers from running.

Update, LateUpdate, and FixedUpdate use immutable copy-on-write handler arrays.
Their unchanged per-frame dispatch path does not take a lock or allocate
managed memory. Subscription changes allocate a replacement array and should
remain lifecycle-bound rather than occurring every frame.

## Shutdown

Destroying the driver disposes the shared lifecycle, and disposing the service
disconnects the driver. Disposal is idempotent and clears every subscription.
A callback snapshot already being delivered may finish before disposal takes
effect; consumers must still make their own shutdown paths idempotent.
The driver also disconnects from Unity's static low-memory event during every
disposal path, including application host destruction.

This infrastructure has no dedicated Editor tool or Runtime Debug page. The
existing application diagnostics page reads the lifecycle state directly.
