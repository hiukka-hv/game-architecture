# Bootstrap

Builds, starts and shuts down the Unity application from the Bootstrap scene.
Current startup behavior of the reference game is described in
[Startup Flow](../../../../../../Documentation/StartupFlow.md); the target is the
[Application Flow](../../../../../../Documentation/ApplicationFlow.md) standard.

## Quick start

Put `UnityApplicationBootstrap` on one object in the Bootstrap scene and add installers and consumers beneath it. An
installer registers modules and services; a consumer receives the built application's services once.

```csharp
public sealed class ProjectInstaller : UnityApplicationInstaller
{
    public override void Install(ApplicationBuilder builder, UnityApplicationContext context)
    {
        builder.Modules.Add(new GreetingModule());
    }
}

public sealed class HudBinder : MonoBehaviour, IUnityApplicationConsumer
{
    public void Initialize(IServiceProvider serviceProvider)
    {
        IGreeter greeter = serviceProvider.GetRequiredService<IGreeter>();
        Debug.Log(greeter.Greet("player"));
    }
}
```

The initial composition needs exactly one `IUnityApplicationStartConsumer` (normally `GameFlowRunner`). A game-owned quit or
restart flow resolves `IUnityApplicationLifetime` and awaits shutdown instead of relying on `OnDestroy`:

```csharp
IUnityApplicationLifetime lifetime = services.GetRequiredService<IUnityApplicationLifetime>();
await lifetime.WaitForStartupAsync(cancellationToken);
await lifetime.ShutdownAsync(cancellationToken);
```

## Contract

- `UnityApplicationBootstrap` declares early execution order
  (`DefaultExecutionOrder(-10000)`) and permits one active instance.
  It discovers `UnityApplicationInstaller` components in its hierarchy,
  one per type, builds and validates the application before initializing consumers.
  The internal composition discovery helper shares hierarchy traversal and
  configuration checks between runtime and Editor validation. Runtime discovers
  consumers after installation; Editor validation checks the startup owner before
  installation and does not initialize consumers.
- The internal application composer registers bootstrap services, executes
  installers in discovery order, builds the application, and runs composition
  validators in registration order. Bootstrap commits ownership only after
  validation succeeds. A failed composition disposes the built application,
  preserving both validation and disposal failures when both occur. Installers
  register configuration, services and modules; resources created outside the
  resolver remain the responsibility of their creator. Validation applications
  are disposed without starting the application. Validation resolves isolated
  implementations of `IUnityApplicationLifetime` and `IInitialSceneReleaseService`.
  They reject startup waits, shutdown requests, and scene release operations;
  initial scene state remains readable. This guards lifecycle services, not
  arbitrary direct Unity API calls from custom installers or validators.
- Every `IUnityApplicationConsumer` in the initial composition (the bootstrap
  hierarchy and the scenes loaded at startup) is initialized once with the
  application services. Discovery includes inactive objects and deduplicates
  overlapping hierarchies. Scenes loaded later are not scanned; give them services
  through the Scene module's scene scopes.
- The initial composition contains exactly one `IUnityApplicationStartConsumer`
  (for example `GameFlowRunner`). Bootstrap publishes its shared startup task
  and cancellation source before composition callbacks. Startup failures remain
  observable through `IUnityApplicationLifetime.WaitForStartupAsync`, including
  synchronous composition failures. Cancellation stops subsequent initialization
  and startup execution at their boundaries. Lifecycle calls use the Unity main
  thread. The startup observer classifies cancellation using the captured
  startup token, not mutable ownership state. Startup callbacks (including
  conditions, scopes, steps and failure handlers) may request shutdown but
  must not await their own startup or shutdown completion.
- `IUnityApplicationLifetime.ShutdownAsync` before startup is a no-op. During
  startup it requests cancellation and waits for the shared startup task to
  settle, including retained attempt cleanup. It then invokes registered
  `IUnityApplicationShutdownPreparation` participants in reverse registration
  order on the Unity main thread. Participants close admission and await owned
  operations without releasing dependency ownership; operation rollback may
  finish normally. They must be idempotent and must not await application
  shutdown. After preparation succeeds, Bootstrap activates a neutral scene
  when the initial scene was released, runs application shutdown in the existing
  handler order, and disposes once no cleanup is pending. A failed preparation
  or neutral scene activation retains application and bootstrap ownership and
  skips handler execution until explicit retry. Concurrent callers share
  the shutdown task; cancelling a caller's wait does not cancel owned cleanup.
  Shared task observation preserves its original outcome and cancellation
  token; an already completed task takes precedence over observer cancellation.
  A cancelled observer does not abandon observation of a later task fault.
  Startup settlement may remain pending indefinitely if owned work never stops.
  Pending cleanup retains the application and bootstrap ownership for retry.
  A replacement bootstrap cannot start until the previous owned shutdown has
  settled and the application has been released, even if its Unity host has been
  destroyed. Terminal disposal failures remain observable; completed disposal
  releases ownership. A game-owned quit or restart flow awaits shutdown;
  `OnDestroy` is a best-effort fallback only while the bootstrap still owns
  the lifecycle. It does not re-observe a completed terminal shutdown failure;
  explicit shutdown callers can still observe that failure. If cleanup remains pending after host
  destruction, a caller retaining the lifetime reference must retry it.
  Ownership is not released by force and retries are not automatic.
- `IInitialSceneReleaseService` unloads the Bootstrap scene once another scene
  is active. On the Unity main thread it validates scene preconditions and
  caller cancellation before admission, then publishes a shared completion
  before invoking the unload API. All callers, including reentrant or cancelled
  callers after admission, await that same terminal result. The unload cannot
  be cancelled or detached after admission. A failed precondition leaves the
  release available for a later request; a failure after admission (including
  an unload invocation failure) is retained and is not retried automatically.
  Scene release state remains based on the actual Unity scene.

## Test isolation

Runtime test fixtures release their test-controlled startup and shutdown gates,
await the owned shutdown tasks, and then destroy the test hosts. Replacement
hosts are tracked by the fixture, including rejected candidates. An explicitly
asserted terminal failure is not treated as a new teardown failure; unexpected
cleanup failures remain visible. Composition-only tests verify that no runtime
application was committed. Tests do not force-reset bootstrap ownership.

Update this README when the startup, consumer or shutdown contract changes.
