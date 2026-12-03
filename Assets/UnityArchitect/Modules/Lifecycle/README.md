# Lifecycle

The Lifecycle module exposes Unity application callbacks through one shared
service without requiring feature services to own `MonoBehaviour` components.
Add `UnityLifecycleModule(host, isValidation)` after `UnityLoggingModule` and
`UnityMainThreadModule` in application composition. Its declared dependencies
preserve that ordering, and its module-owned composition validator resolves the
shared service during application construction. A fresh consumer therefore
gets the driver on the application host without a project-specific validator or
an extra service-resolution call.

Validation composition creates the service but intentionally does not add a
`MonoBehaviour`. Runtime composition reuses an uninitialized driver already on
the host or adds one automatically; an already initialized driver is rejected
as duplicate ownership.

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

## Low-memory responsibility

The [Application Flow](../../../../Documentation/ApplicationFlow.md#7-background-and-resume)
standard requires every owner of a rebuildable cache to release it on
`LowMemory`, because mobile operating systems terminate apps that keep memory
after the warning. Lifecycle only delivers the signal; each owner decides what
it can drop. Today Analytics (flushes), Pooling (idle instances), Resource
(`UnityLowMemoryAssetUnloader`) and UINavigation subscribe; Audio's cached clips
are not released yet (tracked in the Audio audit sheet).

## Subscription and delivery

Adding and removing handlers is thread-safe. After disposal, adding a handler throws
`ObjectDisposedException` and removing one is ignored. All callbacks originate from the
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
default Inspector has no configuration to author, and the existing application
diagnostics page reads the lifecycle state directly. Consumers only need to
register the module, resolve `IUnityLifecycle` where callbacks are required,
unsubscribe lifecycle-bound handlers during disposal, and validate focus,
pause, low-memory, and quitting behavior on target devices.

## Example

```csharp
lifecycle.LowMemory += ReleaseCaches;
lifecycle.FocusChanged += OnFocusChanged;   // only when the value changes
if (lifecycle.IsPaused) { /* state is readable before subscribing */ }

// Unsubscribe at the owning lifecycle boundary.
lifecycle.LowMemory -= ReleaseCaches;
lifecycle.FocusChanged -= OnFocusChanged;
```
