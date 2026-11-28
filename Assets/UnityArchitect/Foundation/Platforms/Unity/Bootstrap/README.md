# Bootstrap

Builds, starts and shuts down the Unity application from the Bootstrap scene.
Current startup behavior of the reference game is described in
[Startup Flow](../../../../../../Documentation/StartupFlow.md); the target is the
[Application Flow](../../../../../../Documentation/ApplicationFlow.md) standard.

## Contract

- `UnityApplicationBootstrap` runs first (`DefaultExecutionOrder(-10000)`) and
  allows one active instance. Installers are the `UnityApplicationInstaller`
  components in its hierarchy, one per type.
- Every `IUnityApplicationConsumer` in the initial composition (the bootstrap
  hierarchy and the scenes loaded at startup) is initialized once with the
  application services. Scenes loaded later are not scanned; give them services
  through the Scene module's scene scopes.
- The initial composition contains exactly one `IUnityApplicationStartConsumer`
  (for example `GameFlowRunner`). Its failure triggers emergency cleanup and
  stays observable through `IUnityApplicationLifetime.WaitForStartupAsync`.
- `IUnityApplicationLifetime.ShutdownAsync` cancels startup, moves to a neutral
  scene when the Bootstrap scene was already released, runs application
  shutdown and disposes once no cleanup is pending. A game-owned quit or restart
  flow awaits it; `OnDestroy` calls it only as a best-effort fallback because
  Unity cannot await that message.
- `IInitialSceneReleaseService` unloads the Bootstrap scene once another scene
  is active; the unload cannot be cancelled after it starts.

Update this README when the startup, consumer or shutdown contract changes.
