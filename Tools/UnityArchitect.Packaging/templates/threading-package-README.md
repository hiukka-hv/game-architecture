# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.logging@0.1.0-beta.1`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Unity Package Manager cannot resolve this Git dependency transitively. Add
UniTask to the consuming project's `Packages/manifest.json`; Unity Architect
Package Setup validates the installed revision after import.

## Adoption

Add `UnityMainThreadModule` after `UnityLoggingModule` in application module
composition. The parameterless constructor uses bounded defaults: 1024 queued
operations, at most 64 operations, and approximately 1 millisecond of work per
Update. Pass immutable `UnityMainThreadDispatcherOptions` only when measured
device budgets justify different limits.

Resolve `IMainThreadDispatcher` from the service provider. `InvokeAsync` runs
immediately on the Unity main thread; worker-thread calls and all `Post` calls
enter the shared PlayerLoop queue. Use `TryPost` when producers must handle
backpressure without exceptions.

Cancellation removes pending invocations when it wins ownership. Dispatcher
disposal is main-thread-only and rejects new work while faulting queued async
invocations. Keep dispatched Unity operations short and never retry a full
queue in a tight loop.

## Editor tooling

Threading is zero-configuration infrastructure and intentionally has no custom
Editor window, asset, or Runtime Debug page.

## Validation boundary

Compilation validates API and assembly compatibility. Validate queue pressure,
worst-frame time, cancellation races, and shutdown on target devices before
changing the default budgets or claiming performance characteristics.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
