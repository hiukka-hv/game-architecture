# Startup Flow

Hand-written description of how the reference game composes, starts, navigates
and shuts down. It was reconciled on 2026-11-20 against current source in
`Assets/UnityArchitect/Foundation`, `Assets/Game/Runtime` and the assets in
`Assets/Game/Configs/Flow`. It describes source and configuration, not runtime
measurements: startup time, scene-change hitches and 60 FPS remain unmeasured.
The approved target it is judged against is the
[Application Flow](ApplicationFlow.md) standard; gaps between the two are work
items in the [Startup Hardening Plan](StartupHardeningPlan.md).

Update this document together with the code or assets it describes. The
generated pages under `Documentation/UnityArchitect/Flows` are dated snapshots;
regenerate them through the documentation exporter instead of editing them.

## Summary

`UnityApplicationBootstrap` builds the application from the Bootstrap scene →
`GameApplicationCompositionRoot` installs the Game feature installers in their
declared dependency order → the single start consumer, `GameFlowRunner`, runs
the 15-phase GameFlow pipeline → the pipeline loads Loading and Persistent,
prepares player/settings/network/privacy state, enters the initial route and
starts optional services in the background.

## 1. Key types

| Type | Location | Responsibility |
| --- | --- | --- |
| `UnityApplicationBootstrap` | `Foundation/Platforms/Unity/Bootstrap/Runtime` | Single lifetime owner (`DefaultExecutionOrder(-10000)`). Builds the application in `Awake`, initializes scene consumers, starts the start consumer and owns async shutdown. |
| `ApplicationBuilder` / `Application` | `Foundation/Core/Runtime/Domain/Application` | Builds modules and services once; owns ordered shutdown handlers. |
| `GameApplicationCompositionRoot` | `Game/Runtime/Bootstrap` | The project's only `UnityApplicationInstaller`. Orders and runs `GameFeatureInstaller` children. |
| `GameFeatureInstaller` | `Game/Runtime/Bootstrap/Installers` | Base class: declares `InstallAfter`, runs `ValidateFeature` then `InstallFeature`. |
| `GameFlowRunner` | `Foundation/GameFlow/Runtime/Flow` | The `IUnityApplicationStartConsumer`; runs `IGameFlow` and samples startup frame cost in the Editor and Development Builds. |
| `GameFlow` | `Foundation/GameFlow/Runtime/Flow` | Executes phases, conditions, scopes, failure policy, retries and timeouts. |
| `GameFlowPipelineConfig` | `Game/Configs/Flow/GameFlowPipelineConfig.asset` | Ordered phases and their step assets. |
| `ApplicationRouteNavigator` | `Game/Runtime/ApplicationRouting` | Initial route startup, route navigation, restart and route cleanup. |
| `ApplicationRoutingConfig` | `Game/Configs/Flow/ApplicationRoutingConfig.asset` | Loading scenes, initial route, route registry, overrides and progress weights. |
| `GameRuntimeConfig` | `Game/Configs/GameRuntimeConfig.asset` | Runtime mode (`Production`/`Sandbox`), diagnostics and log configuration. The mode also selects the guest save environment, so `GameRuntimeConfigBuildValidator` rejects a non-Development build that ships Sandbox. |

The Foundation also ships `UnityGameFlowInstaller` as a standalone GameFlow
installer. The reference game does not use it; `GameFlowFeatureInstaller`
registers GameFlow instead. Do not add both, because each adds `GameFlowModule`.

## 2. Application construction (`UnityApplicationBootstrap.Awake`)

1. Reject a second active bootstrap.
2. Discover and validate the `UnityApplicationInstaller` components.
3. Build the application: register `IInitialSceneReleaseService` for the
   Bootstrap scene, call each installer, then `Modules.Build` and
   `Services.Build`. A builder can attempt to build only once.
4. Call `IUnityApplicationConsumer.Initialize(IServiceProvider)` on every
   consumer in the initial composition: the Bootstrap hierarchy and the scenes
   loaded at that moment. Scenes loaded later are not scanned (since
   2026-11-28, to keep route changes free of a full hierarchy scan); they get
   services through the Scene module's scene scopes.
5. Require exactly one `IUnityApplicationStartConsumer` and start it with an
   owner cancellation token. In the reference game this is `GameFlowRunner`.

If construction fails after the application exists, the bootstrap starts
async shutdown before rethrowing, because consumers may already hold services.

## 3. Feature installer order

`GameApplicationCompositionRoot.Install`:

1. Collects every child `GameFeatureInstaller`, including inactive ones.
2. Orders them (below). Hierarchy and Inspector order are never used.
3. Requires `gameRuntimeConfig` and registers the immutable
   `GameRuntimeOptions` snapshot as a singleton.
4. Before installing each installer, passes it runtime values through two
   explicit hooks:
   `DebugFeatureInstaller.ConfigureAvailability(IsDiagnosticsEnabled)` and
   `CoreInfrastructureFeatureInstaller.ConfigureLogConfig(LogConfig)`.
5. Calls `Install`, which runs `ValidateFeature()` then `InstallFeature()`.

Declared dependencies (`A ← B` means A installs after B), verified against the
eleven installers in `Bootstrap.unity`:

```text
CoreInfrastructure  (none)
Input               ← CoreInfrastructure
Localization        ← CoreInfrastructure
Scene               ← CoreInfrastructure
Transition          ← CoreInfrastructure
Splash              ← Scene, Transition
Loading             ← Localization, Scene, Transition
ApplicationRouting  ← Input, Loading, Scene, Transition
Gameplay            ← ApplicationRouting, Input
GameFlow            ← Loading, Splash
Debug               ← GameFlow
```

Ordering repeatedly picks the first ready installer from a list sorted by type
`FullName` (ordinal). The name is only a tie-breaker, not a product rule.

These errors are raised during composition: duplicate installer types, a null
`InstallAfter` collection or entry, a self or duplicate dependency, a dependency
on an installer that is absent from the hierarchy, and a cycle.

Each installer validates its own configuration only when it is installed. A
missing asset on a later installer is therefore reported after earlier
installers have registered services. No application has been built at that
point, so no runtime side effect has occurred.

## 4. GameFlow execution

`GameFlowFeatureInstaller` registers the pipeline config, `GameFlowModule`,
`OptionalServicesStartupModule` and `UnityBootFailureHandler`.
`GameFlowModule` also registers `GameFlowFailureLogger` and a composition
validator that calls `GameFlowPipelineConfig.Validate()`.

Engine rules (`GameFlow.cs`):

- `RunAsync` runs once. Phases run in order, linked to both the caller token and
  the flow's shutdown token.
- A phase **condition** returning `false` skips the phase and marks its steps as
  skipped in progress.
- A phase **scope** wraps the whole phase. `LoadingGameFlowPhaseScope` runs the
  phase through `ILoadingFlow.RunAsync`, keeping the loading screen visible.
- **Sequential** phases run steps one by one. **Parallel** phases run every step
  at once; a terminal failure in one cancels its peers.
- Each step attempt is bounded by `timeoutSeconds` when it is greater than 0. On
  timeout the attempt is cancelled and awaited for a 2-second grace period, so
  cooperative cleanup finishes before any retry. An attempt still running after
  the grace period is abandoned: `GameFlowStepTimeoutException.AttemptAbandoned`
  is true, the step is not retried, and its late result is only logged.
- A step with timeout `0` records why in `untimedReason` (completes immediately,
  local operation, waits for the player, or bounded internally); the pipeline
  inspector warns when neither is set.
- Failure modes: `Abort`, `Continue`, `RetryThenAbort`, `RetryThenContinue`.
  Retry modes allow `maxRetryCount + 1` attempts with `retryDelaySeconds`
  between them.
- Every registered `IGameFlowFailureHandler` is notified of each failure.
  `GameFlowFailureLogger` logs the attempt and the action taken.
  `UnityBootFailureHandler` acts only on terminal failures: it covers the screen
  with the transition and shows an overlay ("Unable to start the game…") with a
  Quit button.

### Pipeline

Values read from `GameFlowPipelineConfig.asset` and each step asset in
`Game/Configs/Flow/Steps`. Retry shows `maxRetryCount` / delay in seconds.
Timeout `0` means no timeout; the reason recorded in the step asset follows in
brackets.

| # | Phase | Mode | Steps | Failure | Retry | Timeout (s) |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Splash (condition: `SplashEnabledGameFlowCondition`) | Sequential | EnterSplash | RetryThenAbort | 1 / 0.5 | 30 |
| | | | PlaySplashEnter | Abort | – | 15 |
| 2 | Prepare Loading | Sequential | LoadLoadingScene | RetryThenAbort | 2 / 1 | 30 |
| 3 | Enter Loading | Sequential | EnterLoading | Abort | – | 20 |
| | | | ReleaseInitialScene | Abort | – | 0 (local operation) |
| 4 | Initialize Persistent | Sequential | LoadPersistentServices | RetryThenAbort | 2 / 1 | 30 |
| 5 | Load Local Guest Profile | Sequential | LoadLocalGuestProfile | Abort | – | 0 (local operation) |
| 6 | Initialize Player Account | Sequential | InitializePlayerAccount | Abort | – | 0 (completes immediately) |
| 7 | Load Settings | Sequential | LoadSettings | RetryThenContinue | 1 / 0.25 | 5 |
| 8 | Apply Saved Quality | Sequential | ApplyQuality | Abort | – | 2 |
| 9 | Check Connectivity | Sequential | CheckConnectivity | Abort | – | 0 (waits for player) |
| 10 | Refresh Remote Config and Preload Initial Route | **Parallel** | RefreshRemoteConfig | Continue | – | 5 |
| | | | LoadInitialRoute | RetryThenAbort | 2 / 1 | 30 |
| 11 | Initialize Privacy | Sequential | InitializePrivacyConsent | Abort (default) | – | 0 (waits for player) |
| 12 | Resolve Analytics Consent | Sequential | ResolveAnalyticsConsent | Abort | – | 0 (waits for player) |
| 13 | Prepare Initial Route (scope: `LoadingGameFlowPhaseScope`) | Sequential | PrepareInitialRoute | RetryThenAbort | 1 / 0.5 | 20 |
| 14 | Enter Initial Route | Sequential | EnterInitialRoute | Abort | – | 20 |
| 15 | Start Optional Services | Sequential | StartOptionalServices | Abort | – | 0 (completes immediately) |

Initialize Privacy also waits on the consent platform's network request, which
has no timeout of its own yet; that gap is tracked for the Privacy module review.

The loading bar shows the weighted average of step progress. The initial route
load carries the largest weight (0.6). Steps that normally finish at once, such
as Initialize Privacy and Resolve Analytics Consent, use 0.02 so they cannot
make the bar jump. `ApplicationStartupPipelineContractTests` enforces that the
initial route load keeps the largest share.

### What each phase does

1. **Splash** – loads or prepares the Splash scene, then plays its enter
   animation while the transition reveals it. Skipped when
   `SplashConfig.Enabled` is false.
2. **Prepare Loading** – loads and prepares the startup Loading scene without
   showing it.
3. **Enter Loading** – waits for the loading flow to be ready, plays the Splash
   exit under a transition cover when Splash is loaded, shows Loading, then
   releases the Bootstrap scene through `IInitialSceneReleaseService`.
4. **Initialize Persistent** – loads `Persistent.unity`, whose
   `UnitySharedSceneServiceScope` publishes the shared services (Save, Settings,
   Audio, Localization, RemoteConfig, Network, Analytics, Privacy, ApplicationUi
   and others; see the [Persistent rules](../Assets/Game/Runtime/Persistent/README.md)).
   Steps after this phase resolve them with `GetRequiredSharedService<T>()`.
5. **Load Local Guest Profile** – opens the local guest profile for the current
   `GameRuntimeMode` and opens player progress for it.
6. **Initialize Player Account** – calls `GamePlayerAccountService.Start()`,
   which starts account startup and auto-save without awaiting them.
7. **Load Settings** – loads saved settings; failure continues with defaults
   after one retry.
8. **Apply Saved Quality** – activates `QualitySettingsSynchronizer`.
9. **Check Connectivity** – evaluates `ApplicationConnectivityAccessPolicy`
   (currently `OnlinePreferred`). Only `OnlineRequired` awaits a fresh
   connectivity probe; it then waits through `IApplicationConnectivityRequirement`
   until access is allowed, with no step timeout. `OnlinePreferred` and
   `OfflineCapable` never block, so they read the monitor's current state
   instead of waiting up to the probe timeout. The monitor starts its own probe
   when Persistent is created and keeps updating connectivity UI.
10. **Refresh Remote Config and Preload Initial Route** – runs in parallel.
    Remote Config falls back on failure (`Continue`). Loading the initial route
    scene is required: if it still fails after its retries, the phase fails and
    startup aborts, whatever the Remote Config result.
11. **Initialize Privacy** – initializes `IPrivacyConsentService`; a pending
    decision is reported, not treated as a failure.
12. **Resolve Analytics Consent** – returns immediately when the requirement is
    disabled; otherwise awaits the consent decision.
13. **Prepare Initial Route** – prepares the route scene and its contributors
    while the loading scope keeps Loading visible.
14. **Enter Initial Route** – covers, activates the route scene, commits it as
    the current route, unloads the startup Loading scene and reveals.
15. **Start Optional Services** – calls `OptionalServicesStartup.Start()` and
    returns at once. See §6.

The step assets `InitializeAnalyticsGameFlowStep`,
`InitializeAdvertisingGameFlowStep` and `InitializeIAPGameFlowStep` exist but
are not in the pipeline; phase 15 replaces them in the reference game.

## 5. Routes and navigation

`ApplicationRoutingConfig.asset`:

- Startup loading scene: `Loading`. Navigation loading scene: `NavigationLoading`.
- Routes: `menu` (`MenuRoute`, initial route, message key
  `ui.loading.return_menu`) and `gameplay` (`GameplayRoute`, message key
  `ui.loading.enter_gameplay`). Both have retention `0`.
- One override: `gameplay → menu` uses no loading scene, so that navigation is
  covered by the shared transition only.
- Progress weights: scene load 65, route preparation 20, route commit 15.

Navigation (`ApplicationRouteNavigator.NavigateCoreAsync`) is serialized by an
operation gate, so two navigations never overlap:

1. When a loading scene applies, enter it as the visual owner: load, prepare,
   wait until ready, cover, activate, show Loading and reveal.
2. Load the target route scene.
3. Without a loading scene, cover with the transition.
4. Prepare the scene and each applicable `IApplicationRouteContributor` in
   `Order`. Each contributor returns an `IApplicationRouteLease`.
5. **Commit:** make the target scene active and set `CurrentRoute`.
6. Release the source route according to its retention, unload the temporary
   loading scene and reveal.

Failure before commit releases the target state when it did not exist before
the call and restores the source route as the visual owner. If restoration also
fails, an `AggregateException` carries both failures. Failure after commit
still releases the source route, unloads the loading scene and reveals. When
the application is shutting down, recovery is skipped and the exception
propagates.

A lease that cannot finish cleanup reports it through `IShutdownCleanupState`.
The navigator then keeps that lease, earlier leases and their scene, and retries
only that work during shutdown.

With Info logging enabled, each navigation logs a timing summary of its stages.

## 6. Optional services

`OptionalServicesStartup` (`Game/Runtime/Flow`) starts Analytics, Advertising
and IAP after the initial route is entered:

- `Start()` is idempotent and does not await the work. Phase 15 therefore
  completes immediately, and an optional service failure **never fails the
  step** despite its `Abort` policy.
- The work waits one frame, resolves services from the published Persistent
  scope, and initializes them in parallel. IAP also runs `RetryPendingAsync`
  to recover pending purchases.
- Each failure is logged as a warning and does not affect the others. A service
  that is not registered is skipped.
- The work runs on the startup object's own lifetime token, not the GameFlow
  token. As an `IApplicationShutdownHandler`, it cancels and awaits that work
  during application shutdown.

## 7. Service scopes

- **Application scope** is built in Bootstrap and contains services GameFlow
  needs before Persistent exists: scene, transition, loading, splash, routing,
  input, localization, logging and GameFlow itself. Steps resolve them with
  `GetRequiredService<T>()`.
- **Persistent shared scope** is published by `Persistent.unity` and survives
  route changes. Persistent installers are ordered by their declared
  dependencies, and services with async lifetimes implement
  `ISceneServiceLifetime`.
- **Route scenes** may declare a local scope that resolves parent services but
  never owns their lifetimes. A scene without a scope resolves directly from the
  shared and application services.

Keep a service in Bootstrap only when a step needs it before phase 4. A step
that uses a shared service must run after phase 4.

## 8. Shutdown

1. `UnityApplicationBootstrap.OnDestroy` starts `ShutdownAsync`.
2. Startup is cancelled and awaited. A startup failure stays observable through
   `WaitForStartupAsync`; it does not stop cleanup.
3. When the Bootstrap scene was already released, a neutral
   `__UnityArchitectShutdown` scene is created and activated so scene owners can
   unload safely.
4. `Application.ShutdownAsync` runs the `IApplicationShutdownHandler`s in
   **reverse registration order**. When a handler still reports pending cleanup,
   shutdown stops there and keeps the earlier handlers alive, since they may own
   its dependencies. A later `ShutdownAsync` retries only the remaining work.
   Terminal failures are collected into an `AggregateException`.
5. `Application.Dispose` refuses to run while shutdown is in progress or cleanup
   is still pending.

## 9. Extending startup

### Add a GameFlow step

1. Derive from `GameFlowStep` in `Game/Runtime/Flow/Steps`. Validate serialized
   references in `Validate()`.
2. Create its asset and add it to the right phase in `GameFlowPipelineConfig`.
3. Choose the policy: `Abort`/`RetryThenAbort` for work the next scene requires,
   `Continue`/`RetryThenContinue` only for work whose absence is safe. Set a
   timeout for any step that waits on IO, a provider or the network, or record
   why it needs none in `untimedReason`. Honor the cancellation token, and do
   not keep it for background work: it stops working when the run ends.
4. Place it after the phase that provides the services or scenes it needs.
   Work that must not delay entry belongs in a background starter such as
   `OptionalServicesStartup`, not in a blocking phase.

### Add a feature installer

1. Derive from `GameFeatureInstaller` and keep `InstallFeature` thin.
2. Declare every dependency in `InstallAfter`.
3. Read runtime values from `GameRuntimeOptions`. Add an explicit hook like
   `ConfigureAvailability` only when a value must be supplied before installing.
4. Add the component under the composition root in `Bootstrap.unity`.

### Add a shared service

Create an installer under `Game/Runtime/Persistent/<Module>` and add it to
`Persistent.unity`. Do not add it to Bootstrap.

### Reorder phases

Phase order is asset data; edit `GameFlowPipelineConfig` in the Inspector.
Preserve data dependencies: any step using a shared service must follow
phase 4, and Enter Initial Route requires the route loaded in phase 10 and
prepared in phase 13. Check what each moved step resolves before reordering.

## 10. Open points

Planned fixes for these points are tracked in the
[Startup hardening plan](StartupHardeningPlan.md).

- **Phase 10 couples optional and required work.** A Remote Config failure is
  tolerated, but an initial-route load failure aborts startup.
- **`OnlineRequired` blocks without a timeout.** This is intended. Keep the
  connectivity UI able to recover the user.
- **Per-installer validation.** Configuration errors are reported in install
  order, not all at once before installing.
- **No device evidence.** Startup duration, scene-change hitches and frame time
  have not been measured on target devices.
- **Snapshot counts differ.** Generated documents and dated reviews report
  different assembly and module counts. Quote a count only with its date.

## 11. Sources reconciled

- `Foundation/Platforms/Unity/Bootstrap/Runtime/UnityApplicationBootstrap.cs`
- `Foundation/Core/Runtime/Domain/Application/Application.cs`, `ApplicationBuilder.cs`
- `Foundation/GameFlow/Runtime/Flow/GameFlow.cs`, `GameFlowModule.cs`,
  `GameFlowRunner.cs`, `GameFlowPipelineConfig.cs`, `GameFlowStep.cs`
- `Game/Runtime/Bootstrap/GameApplicationCompositionRoot.cs`,
  `UnityBootFailureHandler.cs`, `Installers/*.cs`
- `Game/Runtime/Flow/OptionalServicesStartup.cs`, `Steps/*.cs`,
  `Conditions/*.cs`, `Scopes/*.cs`
- `Game/Runtime/ApplicationRouting/ApplicationRouteNavigator.cs`
- `Game/Configs/Flow/GameFlowPipelineConfig.asset`,
  `ApplicationRoutingConfig.asset`, `Steps/*.asset`, `Routes/*.asset`
- `Game/Configs/Services/Network/ApplicationConnectivityAccessPolicy.asset`
- `Game/Runtime/Persistent/README.md`, `Modules/Scene/README.md`
