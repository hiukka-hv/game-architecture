# Network

The Network module provides two reusable infrastructure primitives:

- local network-interface observation through `INetworkStatus`;
- cancellation-aware retry execution through `IRetryExecutor`.

## New project setup

Reference `UnityArchitect.Systems.Network` from code that only needs retry or
network-status contracts. Reference `UnityArchitect.Platforms.Unity.Network`
only from Unity composition that installs the platform observer.

When composing through the application module graph, register both
`NetworkModule` and `UnityNetworkModule`. `UnityNetworkModule` declares its
dependencies on `NetworkModule` and `UnityLifecycleModule`, so the lifecycle
module must also be part of the application composition.

A scene installer can register the same services directly:

```csharp
services
    .AddNetworkServices()
    .AddUnityNetworkStatus(
        new UnityNetworkStatusOptions(System.TimeSpan.FromSeconds(1)));
```

Use the overload without options for the one-second default. There is no
Network config asset or custom Editor because the adapter has only this single
operational setting; keep a project-specific value in its composition root.
`INetworkStatus.Changed` is raised by the Unity lifecycle on the main thread.

## Availability boundary

`INetworkStatus.HasNetworkInterface` reflects the route reported by the
platform. It does not prove that the Internet, DNS, authentication service, or
game backend is reachable. Backend readiness must be established by the
backend adapter with a bounded request appropriate to that service.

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

The Runtime Debug Health page shows the local interface state and connection
type. It intentionally does not claim backend health and provides no mutation
controls. Backend-specific diagnostics belong to the project adapter that owns
the endpoint and authentication policy.
