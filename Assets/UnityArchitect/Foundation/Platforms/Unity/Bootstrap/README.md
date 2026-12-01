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
- Every `IUnityApplicationConsumer` in the initial composition (the bootstrap
  hierarchy and the scenes loaded at startup) is initialized once with the
  application services. Scenes loaded later are not scanned; give them services
  through the Scene module's scene scopes.
- The initial composition contains exactly one `IUnityApplicationStartConsumer`
  (for example `GameFlowRunner`). Its failure triggers emergency cleanup and
  stays observable through `IUnityApplicationLifetime.WaitForStartupAsync`.
- `IUnityApplicationLifetime.ShutdownAsync` cancels startup, moves to a neutral
  scene when the Bootstrap scene was already released, runs application
  shutdown and disposes once no cleanup is pending. Concurrent callers share
  the shutdown task; cancelling a caller's wait does not cancel owned cleanup.
  Pending cleanup retains the application for retry. A game-owned quit or restart
  flow awaits shutdown; `OnDestroy` is a best-effort fallback.
- `IInitialSceneReleaseService` unloads the Bootstrap scene once another scene
  is active; the unload cannot be cancelled after it starts.

Update this README when the startup, consumer or shutdown contract changes.
