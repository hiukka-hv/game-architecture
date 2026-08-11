# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.platforms.unity.bootstrap@0.1.0-beta.5`.
- `com.unityarchitect.logging@0.1.0-beta.1`.
- `com.unityarchitect.threading@0.1.0-beta.1`.

Lifecycle has no external package requirement and owns no configuration asset.

## Adoption

Add `UnityLifecycleModule(context)` after Logging and Threading in application
module composition. Declared dependencies preserve the required order. During
application construction, the module resolves its shared `IUnityLifecycle`
service and automatically creates the callback driver on the application host.
No project-specific validator or manual driver component is required.

Read the current `HasFocus`, `IsPaused`, or `IsQuitting` state before subscribing
to later changes. Unsubscribe feature-owned handlers during disposal. Subscriber
failures are isolated and logged; unchanged per-frame dispatch is lock-free and
allocation-free after subscriptions settle.

Validation composition does not add a `MonoBehaviour`. Runtime driver and
service disposal are idempotent, disconnect Unity's low-memory callback, and
clear every subscription.

## Editor tooling

Lifecycle is zero-configuration infrastructure and intentionally has no custom
Editor window, asset, or Runtime Debug page. Existing application diagnostics
may read `IUnityLifecycle` when a project already exposes a health surface.

## Validation boundary

Compilation validates API and assembly compatibility. Verify focus, pause,
low-memory, quitting, host destruction, repeated disposal, and callback frame
behavior in Play Mode and on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
