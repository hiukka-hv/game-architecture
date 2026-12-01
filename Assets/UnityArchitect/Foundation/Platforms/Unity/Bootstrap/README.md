# Bootstrap

Builds, starts and shuts down the Unity application from the Bootstrap scene.
Current startup behavior of the reference game is described in
[Startup Flow](../../../../../../Documentation/StartupFlow.md); the target is the
[Application Flow](../../../../../../Documentation/ApplicationFlow.md) standard.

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
  thread. Startup callbacks may request shutdown but must not await their own
  startup or shutdown completion.
- `IUnityApplicationLifetime.ShutdownAsync` before startup is a no-op. During
  startup it requests cancellation and waits for the shared startup task to
  settle before moving to a neutral scene when the Bootstrap scene was already
  released. It then runs application
  shutdown and disposes once no cleanup is pending. Concurrent callers share
  the shutdown task; cancelling a caller's wait does not cancel owned cleanup.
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
  is active; the unload cannot be cancelled after it starts.

## Test isolation

Runtime test fixtures release their test-controlled startup and shutdown gates,
await the owned shutdown tasks, and then destroy the test hosts. Replacement
hosts are tracked by the fixture, including rejected candidates. An explicitly
asserted terminal failure is not treated as a new teardown failure; unexpected
cleanup failures remain visible. Composition-only tests verify that no runtime
application was committed. Tests do not force-reset bootstrap ownership.

Update this README when the startup, consumer or shutdown contract changes.
