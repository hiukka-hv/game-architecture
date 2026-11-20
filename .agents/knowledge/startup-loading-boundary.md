---
knowledgeType: standard
topics: bootstrap, startup loading, application routing, scene ownership, connectivity prerequisite, failure recovery
scope: bootstrap through scene initialization and application route handoff
claimState: approved
confidence: high
verifiedAt: 2026-09-23
evidence: current source review plus dated route, startup, scene, P0.1, P0.2, P0.3A, P1 optional-provider, P2 explicit-scope and composition-injection, and connectivity Unity evidence below
freshness: source-bound
invalidatedBy: changed bootstrap, GameFlow, scene, transition, loading, connectivity policy, or application-routing ownership
---

# Startup loading and scene ownership boundary

## Context

This project supports startup with or without a branded Splash. Bootstrap owns
the transition overlay and the services required to load the first Addressable
scene. Persistent owns long-lived game services. Loading owns the visible
progress surface while startup work continues.

## Verified project facts

### B3 Gameplay route lease continuation (2026-11-20, compiled; Unity tests pending)

The approved three-file slice applies the B1 retention invariant to the
Gameplay route lease, which B1 left as a legacy one-attempt lease. The lease
now implements `IShutdownCleanupState`. Mission stop, player motor and input
reader cleanup still run exactly once; their failures are terminal and are
included in the lease's final failure after a later successful retry.

Player and level instance handles are released in reverse order. A handle whose
`Release` fails while `IsReleased` remains false (for example, a failed
main-thread dispatch) is retained as pending. Release stops there and
conservatively retains the level as well; no dependency graph was added. A
later `ReleaseAsync`, through navigator shutdown, retries only retained handles.
Completed attempts are cached and not repeated. A handle reported released
after a throw is terminal and not retried.

Preparation-failure cleanup in `PrepareAsync` is unchanged: a pending handle
there is reported in the aggregate failure but has no retained owner. Closing
that path needs a separate approved design.

Three regression cases were added to `GameplayRouteContributorTests`: a pending
player retains both handles until retry, a pending level retries only the level,
and a terminal mission failure stays reportable after a pending handle is
retried. `UnityArchitect.Game` and `UnityArchitect.Game.Tests` compiled with
zero errors and warnings using Unity 6000.3's bundled Roslyn compiler and the
generated project inputs. No Unity Test Runner execution or Unity import was
authorized in this slice, so the fixture remains behaviorally unverified until
a fresh, exact NUnit result exists for this source.

### B2 Scene ownership continuation (2026-09-23, focused lifecycle verified)

The approved ten-file slice extends B1's dependency-retention invariant through
`SceneService`, `UnitySceneOperation`, `UnitySceneRoot`, and
`UnitySceneServiceScope`. Reverse application scene shutdown now stops at the
first retained operation whose unload fails, including a rejected loader result.
Earlier scenes remain owned until a later shutdown attempt releases that owner.
Successful operations are removed and are not replayed on retry.

A scene scope stops reverse lifetime shutdown at an opted-in pending lifetime;
its earlier lifetimes and resolver remain available for cleanup. Once cleanup
begins, `InitializeAsync` cannot return the retained resolver, including after
failed initialization rollback. Root/operation retention and one-attempt
participant disposal from the existing pending slice are preserved. No new
public recovery API, dependency graph, or layer is introduced.

Regression coverage now includes successive scene unload barriers, rejected
operation retention, throwing and success-but-pending lifetimes, and direct
scope reinitialization during pending rollback. The previous reverse-shutdown
claim below that every
scene is attempted after a failed unload is superseded by this conservative
dependency barrier.

Local sequential builds of `UnityArchitect.Platforms.Unity.Scene.Tests` and
`UnityArchitect.Game.Tests`, including their runtime dependencies, passed with
zero errors and warnings. Exact-path authoring checks passed for all ten
approved files; diff hygiene passed. No new assets, public signatures, or
assembly references were introduced.

The authorized four-fixture Unity Test Runner request
`2212f5dcc187465da062a49c2550d3a1` bound source hash
`5b93a29b36350fa133b07798ca3d4156b98af85acb63359dbf32676b43835cef`.
It passed import/compilation into `RunStarted`, recorded no compiler diagnostics
and no missing requested test assembly, then produced neither a terminal result
nor request-named NUnit XML within the client's 300-second wait. The client
returned `pending`, not a failed test assertion. The discovery tree count of
1034 is not an executed-test count. No per-test pass/fail conclusion is available.

The owned batch Editor was stopped after the bound; no unchanged retry was
submitted. At that point the callback left `TestStarted` empty and persisted
only failed leaf results in `TestFinished`, so the log could not identify the
blocked test. The subsequent approved diagnostic slice added token-bound leaf
start/finish informational logs without changing verdicts, protocol, or runtime.
The Automation.Editor assembly compiled with zero errors/warnings and its
exact-path authoring/diff checks passed. On restart, the existing expiry path
closed the previous token as failed by timeout; no generated state was manually
deleted.

Diagnostic request `b0cf3ac295ab4b7988ed49bd5a260582` bound source hash
`b2718491d669e436c63673d9058390ee373f3826ae372445bb4f64aa9642d0da`.
It recorded 20 SceneDomain leaf completion callbacks as Passed, then started
`UnitySceneOperationTests.UnloadAsync_WhenRootCleanupIsPending_RetainsRootForRetry`
without a matching completion. After 120 seconds the client returned pending;
there was no request-named XML or terminal result, no compiler diagnostics and
no missing requested assembly. The owned Editor was stopped. The diagnostic
token remains active and must expire through the owning bridge before another
request. Partial callback evidence is not a completed-suite pass.

The corrective slice converted the two pending-root tests from synchronous
`Assert.ThrowsAsync` waits to async Task tests with direct await/catch. Runtime
threading, production behavior and assertions remained unchanged. Focused Unity
Test Runner request `5e9f3930dddb4095b253124faf706611` then passed all four
Scene fixtures, 33/33, at source hash
`fe745c93d305d66b2d30663c0b091c9b49eeb4b57772ebeddde88fad2ad19f1c`.
It reported zero compiler errors/warnings, no skipped or inconclusive tests,
verified the requested test assembly and produced the request-named NUnit XML.
This confirms the synchronous assertion wait caused the observed runner block
for this case and verifies the bounded B2 cleanup lifecycle contracts.

The diagnostic callback logging was the evidence that located the blocked test;
it does not change automation verdicts or protocol. The corrective request also
reused those logs successfully. No generated bridge state was manually removed.
Actual Addressables failure/retry, startup Play Mode, visual continuity, and
Android/iPhone timing remain separate gates.

### B1 ownership continuation (2026-09-23, focused lifecycle verified)

Approved invariant: a pending cleanup owner must retain both its resource and
the dependencies needed to finish. `Application` now stops reverse shutdown
at a handler whose `IShutdownCleanupState` remains pending; a later call resumes
there before touching earlier registrations. Terminal failures still allow
shutdown to proceed and remain reportable after successful retry.

`ApplicationRouteNavigator` implements the existing cleanup-state contract.
Route leases opt into retry-safe retention through `IShutdownCleanupState`;
legacy leases without that interface retain their one-attempt terminal release
semantics. The navigator preserves a pending lease and earlier contributors,
does not unload its scene, and rejects load/prepare/reentry for that releasing
route. It does not repeat preparation rollback cleanup in the surrounding
navigation catch. Continuation is through application shutdown, not a new
runtime recovery API. Completed leases are removed exactly once; pending errors
are attempt-local while terminal failures remain retained.

Core conservatively retains all earlier shutdown registrations, including ones
that may be unrelated: no shutdown dependency graph was added. The current
gameplay lease implementation was not migrated; this change does not establish
that every provider or resource handle can retry. Scene scope retry and actual
Addressables release remain separately pending.

Regression cases extend `ApplicationTests` and `ApplicationRouteNavigatorTests`
for dependency retention, success-but-pending, route reentry rejection,
preparation rollback, mixed terminal/pending failure and shared shutdown with
canceled callers. Unity Test Runner executed the exact two fixtures: Core 10/10
and route navigator 19/19 passed, including the seven added route cases. Request
`e8170cdeb2974513b617238e6c78f463` bound source hash
`a000396e3ca97cf58bdc7fd00187b6c712bc6ec1495dd917a3f9b80d261f0cc5`;
current source identity matches the result and the fresh request-named NUnit XML.
There were zero compiler errors/warnings and no skipped or inconclusive tests.

The outer bridge status is **failed**, not passed: the request incorrectly
included runtime assemblies `UnityArchitect.Core` and `UnityArchitect.Game`
alongside test assemblies. The callback requires every requested assembly to
appear in test discovery. Runtime assemblies were compiled/discovered as loaded
assemblies but are not test suites. The fresh XML independently identifies both
requested fixtures and all 29 passing cases; this is composite behavioral
evidence, not a successful bridge terminal result. Future Test Runner requests
must list test assemblies only, retaining runtime source paths in the hash.
Do not rerun unchanged tests just to replace this configuration-failure status.

Local sequential builds of `UnityArchitect.Core.Tests` and
`UnityArchitect.Game.Tests` (including their affected runtime dependencies)
passed with zero errors and warnings. Exact-path authoring and diff hygiene
checks passed for the seven-file batch. The fixture results verify bounded
Core/route lifecycle semantics with fake scene services, not actual Addressables,
full startup Play Mode, or device behavior. Campaign completion is unchanged.

### Previously verified scope

- The transition starts covered and survives all startup scene changes.
- Loading can initialize and show without Persistent services.
- Persistent publishes Save, Settings, scheduling, network,
  localization, pooling, and audio through a shared scene service scope.
- Persistent owns an application UI scope for cross-route notification
  surfaces. The scope is initialized by the shared scene-service lifetime and
  does not participate in active-route exit.
- Settings load depends on Persistent having published Save and Settings.
- The configured initial application route is loaded inactive and prepared
  before it becomes the active scene. Menu is the current project choice, not
  a Bootstrap invariant.

## Reusable startup rule

Prepare and enter the Loading scene before starting long work that does not
need to block Loading itself.

1. Keep a valid visual owner while the first display scene loads.
2. Prepare Loading.
3. Cover the outgoing owner, activate and show Loading, then reveal it.
4. Run Persistent services, settings, remote configuration, authentication,
   content warmup, and initial-route preparation inside the Loading scope.
5. Wait for both the work and minimum display duration.
6. Cover Loading, commit the ready initial route, unload Loading, and reveal.

This ordering prevents an optional Splash from turning into a long blank cover:
when Splash is disabled, only Loading preparation happens behind the initial
cover.

Analytics, Advertising, and IAP are optional for the current initial Menu
route. Complete their consent prerequisites during Loading, then launch their
initialization only after the route has committed and revealed. Do not await
those providers as a condition for leaving Loading. Their application-owned
startup task must observe individual failures and cancel before route and scene
services shut down. A screen that needs one of these services must use that
service's readiness state to disable its action until it can proceed; moving
initialization after Menu does not make purchases or ads ready immediately.
This is a project composition choice, not a general rule that all content or
authentication work can be deferred. A future initial route that requires an
entitlement or another provider result must declare that dependency explicitly.

## Scene ownership rule

- Bootstrap contains only services required before the first flow scene:
  application composition, scene loading, GameFlow, Splash/Loading flow hosts,
  transition ownership, and optional diagnostics.
- Persistent contains long-lived services that can initialize after Loading is
  visible. Installer dependencies, not hierarchy order, determine composition.
- Application-level UI that must outlive routes belongs to Persistent and uses
  its own UI scope. Route screens, route popups, HUD, and chat remain owned by
  the active route or feature.
- Transient scenes own their views, presenters, and local scene services.
- After startup, the application route navigator owns the same visual handoff
  invariant. A feature contributes route-scoped content through a lease; it
  does not duplicate scene, transition, loading, or input-suspension flow.
- UI Navigation is nested inside the active route. Persistent Application UI
  is outside route lifetime; retained routes are explicit policy, not an
  implicit special case for Menu or Gameplay.
- Do not create an empty scene solely to mirror an architectural label. Add a
  dedicated shared presentation scene only when real presentation-scoped
  services need an independent lifetime.

## Failure containment rule

- An Addressables load handle remains owned by the scene loader until it is
  transferred into a scene operation. A failed uncommitted handle is released;
  a successful inactive scene is activated and unloaded so it cannot block
  Unity's scene queue.
- Switching the active scene is one transaction: exit the previous scene,
  activate and enter the target, then commit the active-scene identity. Any
  failure after exit begins must attempt to re-enter the previous scene and
  preserve both the primary and rollback failures when recovery also fails.
- A route handoff may unload Navigation Loading or reveal the transition only
  after either the target route commits or the source route is confirmed active
  again. If neither route can own presentation, keep the protective owner or
  cover active, clear the claimed current route, and return an actionable
  aggregate failure.
- Cancellation and shutdown do not turn cleanup into cancelable work. Cleanup
  uses its own non-cancelable token and remains idempotent so ownership is
  released exactly once.
- SceneService checks cancellation again after taking ownership of a loader
  result, before returning a successful inactive load or starting preparation.
  A loader may complete after cancellation or shutdown; take ownership before
  rejecting that result so cleanup can unload it, or retain it for a retry if
  unloading fails. Do not assume every provider cancels cooperatively.
- A rejected loader result still needs a cleanup owner. If its scene identity
  is invalid and immediate unload fails, retain it separately from published
  scenes. Shutdown retries that operation without removing an unrelated scene
  with the same reported ID; disposal rejects outstanding rejected operations.
- Cancellation callbacks can throw. SceneService records that failure and still
  waits for its operation gate and attempts the remaining scene cleanup. Report
  cancellation and unload errors together; do not skip cleanup after Cancel.
- After acquiring the load gate, check cancellation before consulting cached
  scenes or calling the loader. Semaphore acquisition can race cancellation;
  canceling the wait alone does not establish that no work may begin afterward.
- Application shutdown retries only handlers that opt into
  `IShutdownCleanupState` and still report pending cleanup after an attempt.
  Completed and terminal handlers are not invoked again. Preserve terminal
  failures across attempts; pending cleanup blocks Application disposal.
  Bootstrap retains the Application reference while that cleanup remains and
  releases it only after final disposal. This does not make arbitrary Dispose
  implementations retryable or change caller cancellation into owner cancellation.
- Initial-route entry follows the same containment rule: until entry commits,
  a failure keeps the transition covered and retains Startup Loading. Do not
  reveal merely because scene entry threw; its source-scene rollback can also
  have failed. A later successful entry may unload Startup Loading and reveal;
  terminal boot failure presentation remains owned by the boot failure handler.

## Folder rule

Do not move Unity assets for cosmetic consistency alone. Preserve an established
scene root when Build Settings and Addressables references are valid. When a
move improves a real boundary, move the asset with its `.meta` file and verify
GUID uniqueness, catalog addresses, Addressables entries, and build-scene
paths afterward. Keep a module's config beside that module unless a distinct
subfolder contains multiple related config types. While the Unity Editor is
open, make the asset and `.meta` relocation atomic from AssetDatabase's point
of view. Do not copy a new asset with the old GUID while the original path is
still visible; Unity can detect both owners and replace the copied GUID. After
the move, confirm the expected GUIDs from disk and from a fresh manifest.

## Validation evidence

### P0 Addressables failure ownership (2026-09-23)

The current Game startup integration now exercises the real
`UnityAddressableSceneLoader` and configured NavigationLoading scene across
three failure boundaries: cancellation immediately after load begins,
cancellation when load progress reaches completion, and an invalid Addressables
key. Each case observes the expected cancellation/provider failure, leaves no
NavigationLoading scene loaded and preserves the prior active Menu scene.

Every case then performs a real follow-up NavigationLoading load, content
activation and unload. The successful retry and restored scene count establish
that the inactive-scene queue and Addressables ownership were released for
these paths. Focused Unity Test Runner request
`b3723869436f4c3f8c548bdd912f57c5` passed 3/3 Play Mode workflows at source
hash `049404003027d7d5a308a56f97e14f56f66542f24da855a5a3982747fee27fb9`.
It verified the requested Game test assembly, produced request-named NUnit XML,
and reported zero compiler errors/warnings, skipped or inconclusive tests.

This is current Editor/Addressables integration evidence, not Android/iPhone
provider behavior, OS termination behavior or a frame-time measurement. It
does not prove that every third-party provider can honor cancellation.

### P1 optional providers after initial route (2026-09-23)

The current Game pipeline now completes the initial route before launching
Analytics, Advertising, and IAP initialization. The application-owned startup
task waits until the following frame, observes each provider failure
independently, and cancels before application routing and scene shutdown.
IAP pending-purchase recovery remains ordered after its initialization. The
old individual blocking step assets remain available but are no longer in the
configured startup pipeline.

The coordinator is a required Game composition dependency, but Analytics,
Advertising, and IAP registrations are independently optional. The module
captures whichever provider contracts are registered without manufacturing
fallback services. The GameFlow step resolves only the coordinator, and the
coordinator skips absent providers while retaining failure isolation for each
present provider. Its composition validator resolves the coordinator before
startup side effects without converting any provider into a prerequisite.

The `UnityArchitect.Game` and `UnityArchitect.Game.Tests` generated projects
compiled sequentially with zero warnings/errors. The focused Unity Edit Mode
request `9beee930d8234edc96c4869c4d4db5c0` passed 8/8 pipeline,
coordinator, IAP step, and Analytics consent tests at source hash
`f70a6b79800e3d51f55e144f164114549c069e2d726be0880070054f651e0420`.
Unity reported zero compiler errors/warnings and discovered the required test
assembly. These tests establish configuration and cancellation/failure contracts,
not a visible Menu frame, provider SDK result, purchase recovery on device, or
60 FPS. Those remain Play Mode/provider/device checkpoints.

The focused startup fixture was re-run after the B2 Scene ownership changes and
entered Play Mode on the current source. Request
`f8319b6db63946d998d79d12ab00b078` passed 1/1 at source hash
`de575b8578909f1650f5383b4e5b63ea8ff177a6717fef5f32ed67ebafb9c96e`.
It observed Menu as the active route, initialized Menu and Persistent scenes,
released Loading/Splash/Bootstrap, an uncovered completed transition, and
clean application shutdown. The terminal result reported zero compiler
errors/warnings and the requested test assembly. This validates the current
Editor scene and Addressables startup/shutdown path after the optional-service
change; it does not prove that a deliberately stalled real provider cannot
delay a frame, external SDK success, store recovery, mobile behavior, or a
60 FPS budget. Those provider and target-device checkpoints remain open.

A first prerequisite attempt incorrectly required all three provider contracts
from the composition validator. Current-source request
`65c45fafbf204d0b9c407142fd2a7087` therefore passed 4/6 and failed the real
startup composition when `IAnalyticsService` was absent; a second failure was
an NUnit 3.5-incompatible collection-count assertion. That attempt was reverted
and is diagnostic evidence only, not an accepted implementation.

The corrected optional-provider composition was verified by Unity Test Runner
request `5c1d9b8ef5d543b398cff4da6cda8ca2` at source hash
`8f29ed363a36e3d61ebeb0145cabd29e03e000b60542956feacf9b5812788363`.
All 7/7 requested tests passed: six coordinator/module cases cover missing and
fully registered providers, deferred launch, isolated provider failure,
cancellation, IAP recovery ordering, and post-shutdown rejection; the exact
Bootstrap-to-Menu workflow also passed with clean application shutdown. Unity
reported zero compiler errors/warnings, no skipped or inconclusive tests, and
discovered the required Game test assembly. The generated Game test project
and its runtime dependencies also compiled with zero warnings/errors. This is
current Editor lifecycle evidence; external provider success, real purchase
recovery, mobile behavior, and the 60 FPS device budget remain unverified.

### P2 explicit GameFlow service scope (2026-09-23)

`GameFlowContext.GetRequiredService<TService>` now resolves only the application
provider passed to the flow. It no longer prefers `ISharedServiceProvider` and
then silently falls back to the application. A separate
`GetRequiredSharedService<TService>` API requires the shared scene-service
registry and fails when either that registry or the requested shared service is
missing. Contract tests protect both directions: application resolution cannot
be shadowed by a shared registration, and shared resolution cannot fall back to
an application registration.

First-party startup consumers now select scope by registration ownership.
Persistent-owned settings, quality, connectivity, privacy, Analytics,
Advertising, IAP, Remote Config, and Analytics-consent services use the explicit
shared scope. Scene mechanics, transitions, initial-route services, the optional
provider coordinator, `SplashConfig`, `ISplashFlow`, and `ILoadingFlow` remain
application-owned. The latter flow objects are rendered by scene presentation,
but their modules are installed into the application composition; scene naming
alone is not evidence of service-scope ownership.

The first Unity request `94174016d90e4598a8a56e493960aaa0` passed 16/17 at
source hash `80bb5b7f37db9d3680f709904b8b0911a4782d95796b65cde12468b6e795cb4d`.
Its exact startup failure showed that `SplashConfig` had been incorrectly
classified as shared. That result is diagnostic evidence only. After restoring
Splash and Loading application ownership, request
`4aff3f6f10234b5094a332be2e954f2e` passed all 17/17 requested GameFlow
composition, Game step, and exact Bootstrap-to-Menu tests at source hash
`c7c8fe86e1932da0056efe495f66fd6dff4efefeb5df480832217a4a068ab166`.
Both required test assemblies were discovered with zero compiler diagnostics,
skips, or inconclusive tests. The generated GameFlow and Game test projects also
built sequentially with zero warnings/errors.

The bounded authoring validator still reports the pre-existing organization of
`GameFlowStep.cs`: `GameFlowFailureMode`, `GameFlowContext`, and `GameFlowStep`
share one legacy file, so its filename/primary-type and one-type-per-file checks
cannot pass. P2 did not create that structure, and splitting public Unity source
files was outside this approved scope. No new file, serialized asset, asmdef, or
GUID was introduced. The generated public-API inventory also remains pending a
separate approved refresh; current source, compilation, focused contracts, and
the coverage ledger are the evidence for this slice.

The P2B composition follow-up removes the remaining hidden scope discovery.
`GameFlowContext(IServiceProvider)` is application-only even when that provider
can return an `ISharedServiceProvider`; it never discovers the shared registry.
The new public
`GameFlowContext(IServiceProvider, ISharedServiceProvider)` overload is the
only context entry point that enables shared resolution. `GameFlowModule` owns
the optional lookup at the application composition boundary and passes the
result explicitly to `GameFlow`, so an application-only consumer remains valid
while shared-scene consumers fail clearly if no shared registry was composed.

Current-source Unity Test Runner request
`96d3322cee4a4f5f9e405efcaeab0c6b` passed 6/6 GameFlow composition contracts at
source hash
`62c734a011d1992d97ef3ca3d3a55201889ca48affa9245e83b48fb17260fa8c`.
Request `2d158a07aecc456a9a7c63df92c423e2` passed 10/10 affected Game startup-step
contracts at source hash
`60aa3462ae8fdc72edee425baa54683be0806947d660f7686858cc1ea4bc6cce`.
Request `de59597722364dc0bacf5d5dbaa7ab19` then passed the exact
Bootstrap-to-Menu workflow 1/1 at source hash
`45a049c61eb616baa5cef628c987875735bafe81040a38e79566753252e44985`.
Every accepted request reported zero compiler errors/warnings and no skipped or
inconclusive tests. The generated GameFlow and Game test projects also built
sequentially with zero warnings/errors.

Two earlier requests remain diagnostic evidence only. Request
`80a2904477f545f3aa541f2cb4870212` passed 15/16 and exposed an incorrectly
constructed new composition test; the test was corrected before the accepted
6/6 run. Request `b96e12cd374d4a49baf2e3b95f125715` expired before a terminal
NUnit result after the first Splash load took 32.78 seconds and triggered the
existing step retry; the retry continued through Menu and cleanup. The later
exact 1/1 request is the accepted workflow verdict. This slice does not claim
mobile, provider, visual, or frame-budget evidence.

### P1 connectivity prerequisite before evaluation (2026-09-23)

For `OnlineRequired`, the connectivity step now resolves its blocking
application-UI requirement before `IConnectivityGate.EvaluateAsync` can probe or
publish connectivity state. `OfflineCapable` and `OnlinePreferred` do not require
that blocking UI. This is a policy-specific prerequisite at the point where the
Persistent-owned services are available, not a global preflight of all GameFlow
steps or proof that every later phase has no missing dependency.

The focused Unity Test Runner request `851023153efa4a56a58f6fa0227e19c9`
passed 6/6 `CheckConnectivityGameFlowStepTests` at source hash
`b83653be2bb180cb42e931cc6754015358eb96ef08ace46cb318ae8df6f69206`.
The new regression verifies that a missing required UI fails without evaluating
the gate, while offline-capable and preferred policies still evaluate without
that UI. The request discovered `UnityArchitect.Game.Tests`, reported zero
compiler errors/warnings, and returned a current-source terminal result.

An earlier `nunit-contract` request on the same source failed 5/6 cases,
including existing cases, because its detached synchronization context is
incompatible with this step's `UniTask.AsUniTask` conversion. That result is
backend-boundary evidence, not a passing product test or a reason to change the
step's async contract. The Unity Test Runner result above is the accepted
fixture evidence. Neither run verifies a mobile network transition or the
visible UI on a device.

### P0.3A terminal scene-root shutdown failure (2026-09-23)

`UnitySceneOperation.UnloadAsync` no longer logs and suppresses a scene-root
shutdown exception before Addressables unload. It clears the terminal root
reference, propagates the failure to the caller, and leaves the scene operation
owned for a later unload attempt. `SceneService` removes a scene operation only
after its `UnloadAsync` succeeds, so this failure cannot be reported as a
successful scene unload. The next attempt does not repeat terminal root
shutdown; it may proceed to provider unload. This slice does not define a
retry-safe pending contract for a scene root or its service scope.

The Scene test project compiled with zero errors and warnings. Because Unity's
generated project had not yet imported the new test file, that CLI build did
not count as test compilation. Unity Test Runner request
`226a038b4cf5480ba3b8bd80ad822400` imported the new file and passed its
focused test 1/1 at aggregate source hash
`42df417f20cd6d6970138d97280ad3ff8fe52b017428bb38ec8b581150d0cb1f`.
The required test assembly was verified, compiler errors and warnings were zero,
and request/active markers were cleaned. Individual source SHA-256 values were
`7cd8dab836d142e90e6a5ed9412d012b339e7111364ea9117efd714a6e13705b`
for `UnitySceneOperation.cs` and
`7b9714ddd2ada232512b3c67b316a481f9c7fd886c615597283182e457973a9e`
for `UnitySceneOperationTests.cs`.

The test uses a completed synthetic Addressables handle and a failing scene
root. It verifies the original error reaches the caller and the handle remains
valid. It does not test a real Addressables unload, a successful subsequent
retry, or pending service-scope cleanup. Those remain separate P0 boundaries.

### P0.2 pre-start consumer-failure rollback (2026-09-23)

When a loaded-scene consumer throws during `UnityApplicationBootstrap.Awake`,
the application may already own initialized services even though startup has
not begun. Bootstrap now starts its normal asynchronous shutdown on that path,
keeps the application reference until shutdown completes, and rethrows the
original consumer failure without blocking Unity's main thread. A handler that
reports pending cleanup remains owned for an explicit retry; `OnDestroy` and
other callers share the same in-flight shutdown attempt.

The focused lifecycle fixture covers a completed pre-start shutdown, a blocking
handler that must not delay the original `Awake` failure, and a pending handler
that succeeds on retry. The affected Bootstrap test project compiled with zero
errors and warnings after local NuGet restore. `dotnet test` on this
Unity-generated project performed a build but discovered no runnable tests; it
was not counted as test evidence.

Unity Test Runner request `94f33a0fb01b485caaa2008a54a7f117` then passed the
complete Bootstrap lifecycle fixture 11/11 at aggregate source hash
`192f175d802e1f75ae7fc70b467b5d5c47a2db8e143d6a00e5615d03219aea8f`.
The required test assembly was verified, compiler errors and warnings were zero,
and request/active markers were cleaned. Individual source SHA-256 values were
`7dcb398dbf3977f51d9448145e51fe4da4667429ae37ba31d1308b936fe5f4d6`
for `UnityApplicationBootstrap.cs` and
`b5f58bb21144977003e0ab8975ac318a776e46972215d8e5b77b760cd9084858`
for `UnityApplicationBootstrapLifecycleTests.cs`. This verifies controlled
Unity-host consumer-failure cleanup; it does not induce a real production
consumer failure or prove Android/iOS shutdown behavior.

### P0.1B local ownership validation (2026-09-23)

Added the opt-in `UnityArchitect.Core.Application.IShutdownCleanupState` contract
and its `HasPendingCleanup` property without changing existing application or
handler signatures. Application publishes one shared attempt before invoking
handlers, retains only unfinished handlers and remembers terminal failures.
SceneService exposes its valid/rejected operation ownership. Bootstrap retains
the application for a subsequent explicit cleanup attempt instead of disposing
it while pending. No automatic retry loop or provider timeout was introduced.

Current-source Core was compiled with SDK Roslyn using the generated project's
source/reference/define inputs plus the new contract explicitly included. Its
generated project had not imported that new source file and was not edited.
Systems.Scene, Platforms.Unity.Bootstrap, Core.Tests, Platforms.Unity.Scene.Tests
and Platforms.Unity.Bootstrap.Tests then compiled sequentially against that Core
output with zero errors/warnings. Bootstrap.Editor was built as a missing test
dependency. Initial missing restore metadata and dependency-output errors were
resolved through normal restore/build, not source workarounds or Unity refresh.

Direct fixture invocation on .NET passed ApplicationTests 10/10 and
SceneDomainTests 20/20, using NUnit assertions and the Scene fixture's TearDown.
The new cases cover pending-only retry, retained terminal errors, a handler that
returns while still pending, concurrent retry callers, cancellation of one wait,
blocked disposal and Application-to-Scene ownership through unload failure/retry.
At this local stage, the added Bootstrap pending-ownership case had compiled
but had not yet run in Unity. These direct .NET executions are not Unity Test
Runner or NUnit runner discovery evidence; subsequent Unity results appear below.

A subsequent Unity Test Runner request `f30e3b88a7b64e21b9d0946c17f4cc7c`
bound the seven changed C# paths at aggregate source hash
`fbbe9b08870f4d8e610c431a6e59ba92c21d26a5f1a216ac6d00c33086e90432`
and requested the Core, Scene, and Bootstrap lifecycle fixtures together. The
Editor reached `testing` and discovery recorded 1002 tests with no missing
requested assemblies or compiler diagnostics. The client returned `pending`
after 300 seconds; the request remained active, and Editor.log had stopped
after `RunStarted` without a terminal test result. Discovery is not execution:
this request establishes neither passing tests nor completion of the new
Bootstrap host case. Do not issue an overlapping or unchanged retry while the
active request remains. At 04:43 UTC, after the request's 300-second expiry,
the Editor had still not processed its own timeout/cancellation callback. This
narrows the observation to a stalled Editor callback path but does not locate
the cause by itself. The owner-approved Editor restart eventually produced a
terminal timeout for that request and removed its active marker.

The fresh Unity `nunit-contract` request
`f8ff587478ed4dd39e4547b87151e14e` passed Core ApplicationTests and
SceneDomainTests 30/30 at the same aggregate source hash, with all required
assemblies present and zero compiler errors/warnings. A direct Bootstrap
contract request then reported 1/9: eight cases saw the already-open production
Bootstrap scene's GameFlowRunner and its missing fixture registration. This
runner did not provide the fixture's expected scene isolation, so those results
do not establish a product shutdown failure.

The focused Unity Test Runner request for the new Bootstrap case again stopped
after `RunStarted`. Its test used `Assert.ThrowsAsync` to synchronously wait for
an operation that can resume on Unity's main thread. Replacing that assertion
with the direct `await` and narrow `AggregateException` catch already used by
other lifecycle tests removed the observed stall. At aggregate source hash
`98c3b16f57c9b4129630fda5267919b3f8879c942fc8b760f0183ca982212f25`,
Unity Test Runner request `7295b95b0af04841891c67f2cfdd70a8` passed the
new case 1/1; request `9f527ba343f943e6a29121c3b195e7f7` then passed the
entire Bootstrap lifecycle fixture 9/9. Both returned terminal NUnit XML,
verified the requested test assembly, reported zero compiler errors/warnings,
and cleared request/active markers. This verifies the controlled Unity-host
retry contract, not forced real Addressables failure or device interruption.

Validation reopened an existing queued-load cancellation claim: the unchanged
late-result test intermittently observed two loader calls instead of one. A
bounded repetition reproduced the failure on the second caller-cancel iteration.
The user approved checking cancellation immediately after the load gate; the
original regression assertions were retained. After the fix, both variants ran
100 times each (200 cases) without failure. This is bounded local evidence, not
an exhaustive concurrency or Unity-runtime proof. The first retry-wait test also
exposed NUnit's exact exception-type wrapping; it now awaits directly and checks
the original caller token rather than requiring an exact subclass match.

Source identities (SHA-256):

- Core `Application.cs`:
  `853822a5850f5099b833564c825d191d904ba13453d2a033f7b386a5f614e285`.
- Core `IShutdownCleanupState.cs`:
  `f77ad4c7ff3b8273f5fb78ba7e122b68426c945cd08261f34184359ea4ec1795`.
- Scene `SceneService.cs`:
  `8584e16e9a076d5516886e81b41290deb0032afca65132d24925f7eefce5b916`.
- Bootstrap `UnityApplicationBootstrap.cs`:
  `0cc1549fb540b8ab7a7cda3c00ebdea1306d60901a2e1a5d5bc9e218eda32d3e`.
- Core `ApplicationTests.cs`:
  `915cb250df29d8ad651b86240ed57457b8f733658e8c974f1e4ab23c269c5c3a`.
- Scene `SceneDomainTests.cs`:
  `ea335b1c105f1853734f2ae526ccd8983ea2afbcb0c13b34515404b085dc535b`.
- Bootstrap `UnityApplicationBootstrapLifecycleTests.cs`:
  `39c03fd6f2cbc586ed3cc27f62508df84b20648bd1e9cef756817f9235ebfb0c`.

Remaining gates: generated public API inventory reconciliation, actual
Addressables cleanup failures and device interruption. Route
lease outcomes, SceneRoot terminal failures, and host destruction with
persistent cleanup failure are not closed by this slice. Pre-start
consumer-initialization rollback is covered by the controlled Unity-host
fixture above, not a production fault run; earlier composition/build failures
remain a separate boundary.
Earlier evidence below remains historical and must not override these limits.

### P0.1A local contract validation (2026-09-23)

SceneService now retains rejected operations whose immediate cleanup failed,
without advertising them as loaded scenes. Shutdown attempts those retained
operations and valid scenes even when cancellation callbacks throw. Successful
releases are removed; only still-owned operations are retried.

`UnityArchitect.Systems.Scene.csproj` and
`UnityArchitect.Platforms.Unity.Scene.Tests.csproj` compiled sequentially with
zero errors and warnings. All 19 cases of `SceneDomainTests` passed by direct
reflection invocation of the compiled fixture in a separate PowerShell/.NET
process, using NUnit assertions and per-case TearDown. This was not NUnit runner
discovery, the Unity automation backend or a Unity Test Runner execution; no NUnit
XML or Unity request identity was generated. No Unity refresh was requested.

The three added cases cover successful cleanup of a rejected identity, failed
cleanup retained across shutdown retries, and a throwing cancellation callback
combined with an unload failure. They verify collision with an existing valid
scene ID, preservation of both failures, disposal rejection while ownership
remains, and no repeated unload of successfully released operations.

Exact source identities (SHA-256):

- `Assets/UnityArchitect/Modules/Scene/Runtime/Domain/SceneService.cs`:
  `316e2958b840273b8277350078010f89c18f13cd4d47577799b6c70a9a6e7412`.
- `Assets/UnityArchitect/Modules/Scene/Tests/Editor/SceneDomainTests.cs`:
  `db9078c947b660f737dfc8b06e800cd03b3a70789689c374cabf3cf4983e9270`.

This establishes local service behavior with controlled operations, not the
current imported Unity state, real Addressables unload failure, device timing or
the complete application shutdown path. Application/Bootstrap terminal disposal,
route-lease outcomes and provider-handle lifetime remain separate P0 work. Do not
generalize this service retry behavior to terminal participant disposal. The
historical Unity results below retain their original source identities and do
not verify this newer source.

### Earlier Unity and integration evidence

The expanded startup fixture passed 4/4 in Unity Test Runner request
`91bdefd2d6cf4805976a6c2880206270`, source hash
`be5dc3028ad01eecbb7caad94223dc72fe97ec699046326b8efc9940c8c2acfe`.
In addition to normal startup/shutdown, it calls the configured real scene
loader with an invalid temporary address, cancels at the first progress report
after load creation, and cancels at completion before returning the operation.
Each failure leaves no Navigation Loading scene and restores the baseline scene
count; a subsequent load, root initialization, and unload succeeds, with Menu
remaining active. Only the invalid-address case expects its exact diagnostic;
unexpected errors are not suppressed. Game.Tests and Unity compilation reported
zero errors/warnings, and the request/active markers were cleaned.

This evidence uses Editor Addressables and direct loader calls after startup.
It does not prove route-level visual recovery, input interaction, forced unload
failure, remote bundle/network failure, mobile builds, or memory/reference-count
profiling. No runtime or production scene/catalog change was needed.

Test harness boundary: return the scenario IEnumerator directly from each
UnityTest so EnterPlayMode and the scene-load yields belong to the runner's
top-level enumerator. Yielding that scenario as a nested coroutine failed before
provider validation (first before Play Mode, then before Bootstrap was available)
in requests `ae954f2bbfe8451bb1f17d09733106f3` and
`5472c7ee115d41d4b0d809ebe9dfebc6`. The direct-enumerator form passed the same
scenarios above. These superseded failures are harness evidence, not product
loader failures; revisit this procedure when the Test Framework changes.

The existing startup integration test entered Play Mode, reached Menu, and shut
down successfully in request `895fd4c238c84a9597ef25d01b3de9db` (1/1 passed),
source hash `5c8bd59d27d41e5995a1172b4d6a5369439603b31c6fd204a67fba459868bfa0`.
The terminal result and fresh exact NUnit case agree. It verifies the active
Menu route, initialized Menu/Persistent, released Bootstrap/Loading/Splash,
finished reveal, no concurrent duplicate Splash, and Menu/Persistent unloading
with the application cleared after shutdown. Compiler errors and warnings were
zero, and request/active markers were removed. This is the normal startup and
shutdown path using the project's Editor scene/Addressables configuration, not
injected real-provider failure/cancellation, visual continuity, packaged mobile
Addressables, or device performance evidence.

The SceneDomain fixture and three focused route regressions passed 19/19 in
Unity Test Runner request `30d5b53119bd4778b25991ffc9e44ffa`, at source hash
`473d97036f565b1bdb70227d22c26eeaf2edc5882f882a4ca45803e73de34721`.
New cases verify caller cancellation and shutdown while a loader is pending,
non-cancelable exact-once cleanup of its late result, and preservation of entry,
rollback, and unload failures with retained ownership until unload retry.
Overlapping loads of the same scene share one operation; queued requests cancel
without starting another loader. Shutdown attempts every scene in reverse load
order, aggregates multiple unload failures, rejects disposal while scenes remain
owned, and retries only failed scenes. Repeating successful shutdown does not
unload them again. These additional cases passed without changing runtime code.
Five cross-scene cases hold target preparation pending while a load, content
activation, preparation, active-scene assignment, or unload request waits.
They verify that no queued operation mutates the other scene prematurely and
that the target can subsequently enter, with no exit of an already-unloaded
source. This establishes representative asynchronous serialization, not an
exhaustive multithreaded stress proof.
Scene domain and Scene tests compiled cleanly; the Unity run reported zero
compiler errors and warnings. These are service-level tests with controlled
operations, not proof of provider cancellation, a hung provider's termination,
or real scene teardown under shutdown.

The initial-route failure-and-retry regression and the existing initial-entry
and unrecoverable-navigation regressions passed 3/3 in Unity Test Runner request
`627dcbb78d754bb3851cbdde24155ec2`, at source hash
`dab5f951356a8ca99c5d81fd3c8d11d8afdb758d7e18240da9a13cf6f4fa077d`.
Game and Game.Tests compiled with zero errors and warnings. These tests verify
navigator decisions using recording scene and transition services; they do not
prove real scene rollback, visible frame continuity, or device performance.

The current source adds failure containment for failed uncommitted Addressables
handles, source-scene exit rollback, and unrecoverable route restoration. Unity
Test Runner request `ca8d9c9dc2a34338a1874c31679eddd8` passed the source-exit
rollback and protective-route-owner cases; its only failure was the superseded
failed-handle assertion. After replacing that assertion with an exact release
ownership seam, request `d21074ed6ac64de7a4b087b951a8eee7` passed the current
failed-handle case at source hash
`c1450a6c26333effc10501e40fbe2b8ff37a673b76164888532fb88984fbd51b`.
Both requests compiled their required assemblies with zero errors or warnings.
These are focused Edit Mode lifecycle results, not visual, Play Mode, or device
performance evidence.

The pipeline resolves every referenced step and scope and records five ordered
Loading Work steps with explicit progress weights. The current imported source
enters Loading before Persistent initialization, then initializes the
Persistent-owned Application UI scope while Loading remains the valid visual
owner. GameFlow now loads, prepares, and enters the configured initial route;
later route handoffs use the same Loading/transition ownership invariant
through the application route navigator. Unity imported source hash
`d124a36a3609ad2075ea37223bd26e84ebe1df06e7c7c4c0f1c5045b900aa836`
with zero compiler errors and warnings and passed 24/24 focused route and
consumer Edit Mode tests (request `cfc37333b0fc4da5ae8ebe775e0d3d3e`).
Fresh exact NUnit results also passed the startup lifecycle 1/1 and the
pointer-driven Menu -> Gameplay -> Menu route round trip 1/1. The imported
Persistent scene owns one Application UI composition and the shared EventSystem. SceneCatalog
addresses exactly match the Addressables scene group, Bootstrap is the only
build scene, and all project source/editor assemblies compile with zero errors.
Current startup Play Mode evidence is recorded above; device timing remains
deferred.

Moving the Scene authoring scripts through an intermediate copy produced a
verified duplicate-GUID import and Unity reassigned all four copied GUIDs.
Removing the old paths, restoring the original GUIDs, reimporting the child and
parent assembly definitions, and regenerating the manifest preserved the
references and established the intended Editor assembly owner.
