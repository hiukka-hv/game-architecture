# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.lifecycle@0.1.0-beta.1`.
- `com.unityarchitect.threading@0.1.0-beta.1`.
- UnityWebRequest built-in module `1.0.0`.

Threading owns its pinned UniTask consumer requirement. Package Setup reports
that requirement from the installed Threading package when needed; Network has
no additional external package requirement.

## Adoption

Create a `UnityNetworkConfig` through
`Assets > Create > Unity Architect > Network > Config`, assign it in the
project composition root, and keep one stable registration:

```csharp
builder.Modules.Add(new UnityNetworkModule(networkConfig));
```

Select `Disabled` for no service registration, interface polling, or endpoint
requests; `LocalInterface` for Wi-Fi/carrier/LAN observation; or
`BackendConnectivity` for local observation plus the configured endpoint. The
focused Inspector shows and validates only fields used by the selected mode.
`INetworkStatus` alone does not prove Internet or backend reachability.

For advanced code-driven composition, register `NetworkModule`,
`UnityNetworkModule`, and `UnityConnectivityModule`. Pass a project-owned
absolute HTTPS health endpoint, bounded timeout, and expected response code
through `UnityConnectivityProbeOptions`. A small unauthenticated
`204 No Content` endpoint is recommended. No external URL is hard-coded by this
package.

`IConnectivityMonitor.CheckNowAsync` shares an in-flight probe, and `Changed`
publishes deduplicated snapshots after local route changes, focus/resume, and
the configured online/offline intervals. Caller cancellation stops waiting but
does not cancel a shared global check; application disposal cancels package
ownership.

The package deliberately owns no Loading step, popup, or global notification.
The consuming game maps connectivity state to its own policy. Offline-capable
games can select `Disabled`, producing no polling, endpoint traffic, or global
network UI without changing module code.

## Validation boundary

Editor Play Mode can validate registration, state transitions, request timeout,
concurrent-check deduplication, cancellation, and cleanup. Validate real DNS,
TLS, captive portals, carrier/Wi-Fi changes, app background/resume, backend
availability, and user-facing policy in Development Builds on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
