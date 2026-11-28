# UnityArchitect framework

This directory contains reusable architecture code shared by multiple games.

## Rule

Do not add game rules, concrete screens, product-specific installers, or project
configuration here. Changes in this directory should improve every project that
consumes the framework.

## Structure

- `Foundation/Core`: application lifecycle, dependency injection, module
  ordering, and the Unity application bootstrap adapter. Distribution keeps
  the engine-independent Core assembly separate from the Unity Bootstrap
  adapter even though both are developed under this source boundary.
- `Foundation/GameFlow`: reusable pipeline runtime, scene integration, and
  generic flow authoring tools.
- `Modules/<Module>`: one independently selectable feature boundary. Its
  engine-independent runtime stays in `Runtime/Domain`; the sibling
  `Runtime/Unity` assembly contains Unity adapters when the module needs them.

The Core development project keeps source under `Assets/UnityArchitect` while
using the same boundaries that will be exported later. Package boundaries
follow the assembly layers: engine-independent Core and Systems assemblies do
not gain Unity or vendor dependencies from sibling adapters. Each module root
remains a contiguous development boundary with its own runtime assembly and
optional Unity adapter, Editor tools, tests, documentation, and samples.
Package manifests are generated only when publishing for another project; this
project does not consume its own exported packages.

The future `com.unityarchitect` meta-package installs the approved foundation
set. Optional modules remain separate packages, so a project can omit Audio,
Save, Localization, RemoteConfig, or another feature without compiling its
code. A module developed only for one game remains under `Assets/Game` until
it is proven reusable and deliberately promoted.

## Future package distribution

The default `com.unityarchitect` meta-package stays intentionally small. It
installs only the framework required to compose an application, run GameFlow,
and load and present Unity scenes:

- `com.unityarchitect.core`, containing `UnityArchitect.Core`;
- `com.unityarchitect.platforms.unity.bootstrap`, containing the Unity
  Bootstrap adapter and depending on Core;
- `Foundation/GameFlow`;
- `Modules/Scene`, including its engine-independent contracts and Unity scene
  adapter. MVP is an optional presentation integration; the current Unity
  Scene assembly does not reference it.

Every other folder under `Modules` is an optional package candidate: Audio,
Diagnostics, Events, Input, Lifecycle, Localization, Logging, Network, Pooling,
RemoteConfig, Resource, Save, Scheduling, Threading, Time,
and Transition. Installing one of these packages must bring in only the
dependencies declared by its current assembly graph. For example, RemoteConfig
depends on Save, while Pooling depends on the shared Bootstrap, Threading,
Resource, and Scene infrastructure. Optional packages must never be added to
the meta-package merely because the Core development project demonstrates them.

This repository continues to develop those boundaries directly under
`Assets/UnityArchitect`. Do not add or consume generated `package.json` files
inside the Core project's `Assets` or `Packages` folders. Local beta artifacts
are exported to `Build/UnityArchitectPackages` with versions
`0.1.0-beta.1`, `0.1.0-beta.2`, and so on. A clean consumer project imports an
artifact through a local `file:` dependency and reports import, API,
dependency, and lifecycle failures back to this Core project. Fixes are made
and validated here, then exported as the next beta; consumer-specific patches
must not become part of the workflow. Publish `1.0.0` only after the package
boundaries, dependencies, lifecycle behavior, and required device validation
are stable.

The Core package also owns the consumer project's root agent contract. Its
Editor-only installer synchronizes the package `AGENTS.md` after import, creates
the file when absent, and backs up local edits before replacing them (first
`AGENTS.md.pre-unityarchitect`, then timestamped copies). It also creates a
`CLAUDE.md` that loads `AGENTS.md` when one is missing. This keeps any future coding agent in
a consumer aligned with the framework's approval gate, dependency direction,
package ownership, and validation rules. Optional module packages must not
write competing root instructions; project-specific additions belong in nested
`AGENTS.md` files closer to game-owned code.

Agent-instruction synchronization registers for Unity Package Manager's
post-registration event and retries for a bounded number of idle Editor
updates. A consumer can rerun the same idempotent operation through
`Tools > Unity Architect > Synchronize Agent Instructions`; unavailable package
registration and file failures must produce actionable Console errors instead
of silently leaving stale instructions.

`com.unityarchitect.platforms.unity.bootstrap` is exported independently from
the Core package. It declares the Core beta as its UPM dependency and records
the pinned UniTask Git package as an explicit project-level prerequisite. It
contains the Unity bootstrap runtime plus an Editor-only Inspector action that
builds and disposes a validation application to check installers, module
dependencies, registrations, and composition validators before Play Mode.
Bootstrap does not install or replace root agent instructions; that ownership
remains exclusive to `com.unityarchitect.core`.

## Assembly graph

Runtime assemblies keep a one-way dependency graph:

`UnityArchitect.Core` -> `UnityArchitect.Systems.<Module>` ->
`UnityArchitect.Platforms.Unity.<Module>` -> `UnityArchitect.GameFlow` ->
`UnityArchitect.Game`.

`Core` and every `UnityArchitect.Systems.<Module>` assembly compile without
UnityEngine references. Unity-specific implementations live in the nested
module adapter assembly. Editor code is isolated in Editor-only assemblies so
it cannot enter a player build. Cross-module dependencies are explicit; for
example RemoteConfig depends on Save, while its consumers do not gain access
to unrelated modules.

Game startup orchestration belongs to `GameFlow`. New initialization work should
be represented by a `GameFlowStep` so its ordering remains visible and editable
in the pipeline asset.

The `GameFlowPipelineConfig` inspector provides the reusable authoring workflow:
validate the ordered timeline, review effective progress weights and shared step
assets, create or clone standalone step assets, apply a failure-policy preset,
and insert or reorder phases and steps with Undo. Existing step assets can be
dropped directly onto a phase in a batch or appended through its `+` picker;
the detailed insert controls remain available when an exact position is needed.
Presets initialize only the failure mode and retry fields; timeout and
step-specific configuration remain explicit decisions. Project-specific
shortcuts may open this workflow, but the framework Editor must not depend on a
game catalog or concrete feature.

Scene preparation and presentation are separate lifecycle stages. Loading and
preparing a scene initializes its scene scope, services, views, and presenters
without activating presenter behavior. Making it the active scene enters its
views; replacing or unloading it exits those views before shutdown.

Every `GameFlowStep` also owns an explicit failure policy: abort, continue,
retry then abort, or retry then continue. Retry delays use unscaled time.
`IGameFlowFailureHandler` is the extension point for logging, telemetry, or a
project-specific recovery screen.

`IGameFlowDiagnostics` exposes a thread-safe snapshot of the current or most
recent run. It records every step attempt, duration, result, retry action, and
terminal error without making a project-specific telemetry SDK mandatory.

`IGameFlowProgress` aggregates the serialized weight of every step. Completion,
skip, continue, and retry state are handled by the runner; a long-running step
may call `GameFlowContext.ReportProgress(0..1, message)` for intermediate
updates without referencing a loading view.

Scene requests optionally carry `IProgress<float>`. `SceneService` preserves
compatibility with ordinary `ISceneLoader` implementations and uses
`IProgressSceneLoader` when available. The Unity Addressables loader reports
monotonic handle progress every frame while scene content is loading.

`SceneRegistry` preserves registration order for diagnostics, rejects duplicate
ids and asset addresses, and becomes immutable when `SceneModule` is installed.
Scene ids and addresses reject hidden leading/trailing whitespace at the
framework boundary.

Steps may define a per-attempt timeout. A timeout cancels that attempt and then
passes through the same retry/continue/abort policy as any other failure.

A phase may reference a `GameFlowCondition`. Conditions are evaluated before
the phase scope is entered; a false result skips only that phase and execution
continues with the next phase. Condition errors abort the pipeline so required
work cannot be skipped silently.

New game behavior should extend these APIs from `Assets/Game` instead of editing
the framework. This boundary is intentionally suitable for moving to a UPM
package later.

## Diagnostics

`Foundation/Core/Runtime/Diagnostics` contains engine-independent debug page contracts and
controls. A game registers one or more `IDebugPageProvider` implementations;
the Unity platform renders them through `UnityRuntimeDebugHost`. Available
controls include live values, buttons, confirmed destructive actions, toggles,
sliders, and text fields.

The host respects the device safe area, scales from DPI, uses touch-sized rows,
and switches value controls to a stacked layout on narrow displays. It supports
page-local search, manual refresh, clipboard snapshots for QA reports, and an
optional live FPS/memory footer. Read-only values are cached at the interval
configured by `DiagnosticsUiConfig`. The application composition decides whether
to enable runtime diagnostics; Unity build type does not grant access.

`ModuleCollection` snapshots each module dependency list once, resolves the
snapshot, and registers an immutable `IModuleCatalog`. The catalog exposes the
actual resolved order and declared edges without exposing mutable module
instances. A configuration failure identifies the responsible module. Debug
page creation is isolated per provider, so a broken provider becomes an error
page instead of disabling the whole hub.

## Core composition

Resolution runs under one resolver lock, and factories run inside it. A factory
shares a cycle-detection context only while it runs; it must not block on
another thread that resolves services or wait for main-thread work. A service
that keeps its `IServiceProvider` resolves later through a fresh context and
stays safe across threads.

Ownership:

- Type- and factory-created singletons that implement `IDisposable` are owned by
  their resolver and released once, in reverse creation order, after the
  resolver is atomically closed so user cleanup cannot deadlock the DI lock.
  Instances passed directly to `AddSingleton` remain caller-owned.
- Transient services must not be disposable. Registering a disposable
  implementation as transient fails at registration, and a transient factory
  that returns an `IDisposable` fails at resolution. Use a singleton, or resolve
  a factory service and dispose the instances you create.

Child scopes: `ServiceCollection.BuildScope(parent)` returns an `IServiceScope`;
scene service scopes use it. A scope resolves its own single registrations, then
its own collections, then the parent. Collections are not merged: once a scope
registers an element of a collection type, the parent's elements of that type
are hidden. A scope that builds its own `ModuleCollection` registers its own
`IModuleCatalog`. Disposing a scope disposes only services it created.

Shutdown: `ShutdownAsync` starts one shared attempt and runs
`IApplicationShutdownHandler`s in reverse registration order. When a handler
also implements `IShutdownCleanupState` and still reports pending cleanup, the
attempt stops there and keeps earlier handlers alive, because they may own its
dependencies; a later `ShutdownAsync` continues only the remaining work. Terminal
failures stay in the `AggregateException` of later attempts. A caller
cancellation token cancels only that caller's wait; it cannot leave the shared
teardown partially executed.

Dispose is rejected while shutdown is running or cleanup is pending. `Dispose`
without `ShutdownAsync` releases owned services without running shutdown
handlers; use it only for short-lived validation applications that never
started.

## Core systems

The framework provides reusable engine-independent primitives in
`Modules/<Module>/Runtime`:

- `UnityMainThreadModule` captures Unity's synchronization context, isolates
  fire-and-forget errors through the source-scoped `ILogService`, and
  completes queued tasks when cancellation or application disposal wins.
  `UnityLifecycleModule` forwards Unity callbacks through allocation-free
  copy-on-write subscriber snapshots so one failing subscriber cannot block
  later callbacks. Its driver can be reused after application reinitialization.
- `UnityTransitionModule` serializes animated and immediate ownership of its
  persistent overlay. Cancellation rolls an in-progress fade back to its
  starting alpha instead of exposing content before the caller commits, while
  disposal cancels and drains queued operations before synchronization
  resources are released.
- Scriptable Event Channels provide explicit asset-based notifications and
  fire-and-forget requests without a generic DI-owned event bus. Subscribers
  run by priority and registration order; copy-on-write snapshots keep normal
  raises allocation-free and aggregate handler failures after every active
  subscriber is attempted. Variable assets keep serialized initial values and
  session-safe runtime values, while compact References choose a local
  Constant or a shared Variable. The Event Channel Inspector identifies active
  Play Mode subscribers without continuously scanning project content.
- `TimeModule` registers `IClock` for UTC and monotonic elapsed time.
  `UnityTimeModule` adds `IGameClock` for delta time, time scale, pause, and
  resume without making Systems depend on UnityEngine. Positive scales,
  including very small values, survive pause/resume, and application disposal
  restores the initial global scale only while the clock still owns it.
- `PoolingModule` registers `IObjectPoolFactory`. Pools support preload,
  maximum size, lifecycle callbacks, reference ownership checks, double-return
  and reentrant-return protection, deterministic clear, and disposal. Factory
  duplicates are rejected, failed lifecycle callbacks roll ownership back, and
  cleanup attempts every affected object before aggregating errors.
- `UnitySchedulerModule` runs one-shot or repeating callbacks on the Unity main
  thread with scaled or unscaled time. Scheduled handles are independently
  cancellable, including after becoming due but before invocation. Repeating
  tasks coalesce missed intervals instead of invoking a burst, and callback
  failures are sent to the framework logger.
- `NetworkModule` provides bounded exponential retry with optional exception
  predicates and capped jitter. Caller cancellation stops immediately, while
  operation-local cancellation can be evaluated by the retry policy.
  `UnityNetworkModule` exposes conservative coarse connection reachability and
  change notifications; reachability is not a server health check.
- `SaveModule` provides both the legacy-compatible `ISaveService` and
  `IVersionedSaveService`. Versioned saves use an envelope, treat unwrapped
  data as schema zero, reject newer schemas, and migrate one registered schema
  step at a time through `ISaveMigrationRegistry`. `SaveKeyValidator` enforces
  one cross-platform key policy before any storage adapter is invoked. Failed
  non-throwing loads retain a diagnostic error alongside their status.
- `LocalizationModule` provides locale switching, fallback lookup,
  culture-aware formatting with actionable format errors, immutable catalog
  snapshots, duplicate validation, and an engine-independent string catalog.
- `UnityGameObjectPoolModule` pools Addressable prefab instances, enforces key
  ownership and capacity, and releases every tracked instance during shutdown.

Add modules through `ApplicationBuilder.Modules`; module dependencies determine
configuration order. Keep event subscriptions and rented objects owned by the
feature that creates them, then dispose or return them during feature shutdown.

Modules required before scene loading belong to the root application. Long-lived
game services that are only needed after boot should use the public
`Add...Services` extensions from a `UnitySharedSceneServiceScope`. This keeps the
Bootstrap scene small while preserving access through `ISharedServiceProvider`.
