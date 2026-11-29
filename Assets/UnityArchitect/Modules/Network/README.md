# Network

The Network module provides three reusable infrastructure primitives:

- local network-interface observation through `INetworkStatus`;
- optional backend connectivity probing through `IConnectivityMonitor`;
- cancellation-aware retry execution through `IRetryExecutor`.

## New project setup

Reference `UnityArchitect.Systems.Network` from code that only needs retry or
network-status contracts. Reference `UnityArchitect.Platforms.Unity.Network`
only from Unity composition that installs the platform observer.

Create a `UnityNetworkConfig` through
`Assets > Create > Unity Architect > Network > Config`, assign it in the
project composition root, and keep one stable module registration:

```csharp
builder.Modules.Add(new UnityNetworkModule(networkConfig));
```

Choose `Disabled` for no network services, polling, or requests;
`LocalInterface` for Wi-Fi/carrier/LAN observation; or
`BackendConnectivity` for local observation plus a project health endpoint.
The focused Inspector shows and validates only fields used by the selected
mode. This lets a project switch its adoption policy without deleting or adding
module code.

Code-driven composition remains available for advanced cases. Register
`NetworkModule`, `UnityNetworkModule`, and `UnityConnectivityModule` with a
project-owned endpoint:

```csharp
new UnityConnectivityModule(
    new UnityConnectivityProbeOptions(
        new System.Uri("https://game.example.com/health/connectivity"),
        System.TimeSpan.FromSeconds(5),
        expectedStatusCode: 204),
    new ConnectivityMonitorOptions(
        onlineCheckInterval: System.TimeSpan.FromSeconds(30),
        offlineRetryInterval: System.TimeSpan.FromSeconds(3)))
```

The endpoint should be a small unauthenticated HTTPS health route owned by the
game backend. It should return the expected status without a response body.
There is intentionally no default public URL: a third-party site being online
does not prove that the game's service is usable.

The reference Game currently uses Google's `generate_204` endpoint only as a
development connectivity signal. It proves general Internet reachability, not
game-backend health. Replace that asset value with the production backend
health route when backend-specific availability becomes a product requirement;
do not silently fall back to a public endpoint after a backend failure.

A scene installer can register the same services directly:

```csharp
services
    .AddNetworkServices()
    .AddUnityNetworkStatus(
        new UnityNetworkStatusOptions(System.TimeSpan.FromSeconds(1)));
```

Use the overload without options for the one-second default.
`INetworkStatus.Changed` is raised by the Unity lifecycle on the main thread.

## Availability boundary

`INetworkStatus.HasNetworkInterface` reflects the route reported by the
platform. It does not prove that the Internet, DNS, authentication service, or
game backend is reachable. `IConnectivityMonitor` combines that local signal
with the configured bounded request and publishes `ConnectivitySnapshot`
changes. The monitor rechecks after focus/resume, immediately reacts to local
interface loss, uses separate online/offline intervals, deduplicates concurrent
checks, and never starts more than one request at a time. Consecutive failed
checks back off exponentially from the offline interval (3, 6, 12 s ...) up to
60 s, so a captive portal or an unreachable endpoint does not cost a request
every few seconds; the delay resets when the check succeeds, the interface
changes, or the app resumes. Checks that find no interface send no request and
keep the plain offline interval.

The package does not own Loading, popup, or feature policy. A game that requires
network access can await `CheckNowAsync` from its Loading flow and map later
`Changed` events to project UI. A game that works offline can select `Disabled`;
then no interface observer or monitor is registered, no endpoint is requested,
and no global network notification exists. Individual online features may still
use a separate code-driven probe and present their own policy.

The reference Game demonstrates this boundary with its own connectivity gate.
Its policy selects `OfflineCapable`, `OnlinePreferred`, or `OnlineRequired` and
independently selects local-interface or active-probe validation. Those types
remain Game-owned because the same technical snapshot can lead to different
decisions for startup, a store, matchmaking, or offline gameplay.

The Unity adapter polls once per second by default and refreshes immediately
when the application regains focus or resumes. Projects can pass
`UnityNetworkStatusOptions` to `AddUnityNetworkStatus` when another interval is
required. The service is resolver-owned and unsubscribes from Unity lifecycle
events when its scope is disposed.

## Retry boundary

Retries are opt-in error handling, not a replacement for request validation or
timeouts. More than one attempt requires a transient-error classifier:

```csharp
RetryOptions options = new RetryOptions(
    maximumAttempts: 3,
    initialDelay: TimeSpan.FromMilliseconds(250),
    maximumDelay: TimeSpan.FromSeconds(2),
    jitterFactor: 0.2d,
    shouldRetry: (exception, _) => exception is TimeoutException);
```

Caller cancellation always stops the current delay and prevents another
attempt. The final operation exception is rethrown unchanged. Operations must
still honor the supplied cancellation token; the retry executor does not leave
an abandoned request running in the background to simulate a timeout.

Use `RetryOptions.NoRetry` when a shared execution path requires the retry
executor but the operation must run exactly once.

## Diagnostics

The existing Runtime Debug Health page shows only the local interface state and
connection type. It intentionally does not infer the consuming game's backend
policy. A project may add the current `ConnectivitySnapshot` to its own Health
surface or feature diagnostics without giving the Network package ownership of
UI.
