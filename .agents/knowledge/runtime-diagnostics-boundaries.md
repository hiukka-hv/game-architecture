---
knowledgeType: project-fact
topics: runtime diagnostics, dev qa workflows, save inspection, remote config overrides, logs
scope: project runtime diagnostics composition and controls
claimState: mixed
confidence: medium
verifiedAt: 2026-09-29
evidence: runtime-first source and Game test compilation; focused and phone gates recorded below
freshness: source-bound
invalidatedBy: changed providers, host controls, service ownership, or contrary device workflow evidence
---

# Runtime diagnostics boundaries

## Latest recovery and startup gate — September 29

Approved recovery extension
`1ea401042de0603ccb4cfeddec932cb1236d3cdbaa2eab8f484974b75cc30cb9`
adds checked recovery to the existing startup fixture, not production code.
It verifies idle Edit Mode, the runner-owned staging scene, a valid test GUID
marker and a present saved scene reference. A missing snapshot/scene or an
unrelated current start-scene change fails closed. Only after restoring and
checking playModeStartScene does it clear the two fixture SessionState keys.
No save directory is deleted.

Request `e1ea41b5e7154fa9807da2cbbc629f87` passed the exact startup test 1/1
(24.726 seconds), with zero compiler errors/warnings, no skipped/inconclusive
cases and cleared request/active markers. Source hash:
`f66938c393144511e3d6855854800db0030440385aa0b8a1daec2789d84995b2`.
The Editor log confirms recovery actually ran. The fixture verifies one isolated
Save installer before scope construction, Menu route/scene readiness, shutdown,
Diagnostics disabled on the surviving host when present, and start-scene/runner
restoration. This closes the startup/storage gate for this fixture. Earlier
pending-recovery/blocker paragraphs below describe historical runs, not the
current outcome. The unchanged runtime retains its 57 host/composition plus
one actual-destruction passes; only startup fixture recovery changed afterward.

The successful run used a 600-second automation budget to cover import/reload;
production timeout and all assertions stayed unchanged. Do not mutate assets
while a source-bound Unity test is running. The earlier cold Splash Thread Wait
cause is still unknown; one passing Editor run does not prove cold-load/device
performance. Mobile interaction, Release-player exclusion and AOT remain open.

## Consolidated lifecycle and recovery — September 29

Scope `b9879dab082e1cad84d6caf66eb6039714acef8607ea5ac87df7c87bf8a6653c`
reconciles the application lifetime, destructive confirmation, service scope,
error-region recovery and the existing startup test's storage/teardown boundary.
This section supersedes earlier claims of application integration inferred
from destroying the host; destruction alone never proved application shutdown.

- `UnityRuntimeDebugHost.ShutdownAsync(CancellationToken)` implements the
  existing application shutdown contract. Game registers it through a small
  private module with declared GameFlow/optional-startup dependencies, making
  it stop before dependent routes/scenes. It disables UI, refuses new actions,
  cancels and drains active work, then releases cached pages/callbacks. Caller
  cancellation does not abandon the owner drain. OnDestroy remains fallback.
- `UnityRuntimeLogBuffer.StopCapture()` unsubscribes and rejects callbacks
  already racing with shutdown under its existing lock. It is idempotent and
  retains the snapshot; capture cannot restart on the same buffer.
- Draft-toggle changes, Close and control errors now invalidate pending
  destructive confirmation. Existing text/choice/slider/page invalidation stays.
- Health labels describe service resolution, not operational readiness. Pool
  uses application scope in Health and Resources. Remote Config Fetch is not
  hidden by an empty/no-match selection. Error summaries are bounded and point
  to Logs; physical rendering/selection remains unverified.
- The startup fixture starts from an empty runner-owned scene with its own
  start-scene snapshot. It subscribes before Bootstrap is loaded and replaces
  each Save installer config during scene activation, before scope construction.
  The production reference is cleared before clone validation (fail closed).
  The fixture asserts the scope has not been constructed and uses a unique
  `StartupTest_<guid>` directory, never the production save directory. Test
  files are retained, not recursively deleted. Teardown captures nested cleanup
  failures, still attempts ExitPlayMode, and restores the runner/start scene.

Validation remains incomplete. Local C# compilation passed with zero
diagnostics; Unity caught a missing direct test-assembly Save reference that
the generated project had accepted. The fixture now inspects the serialized
config boundary without introducing a new assembly dependency. Do not treat
generated-project transitive references as Unity asmdef compatibility proof.
The corrected group request `5e6f89ab751e4bc0898063b313a14cbb`, source hash
`aabc74f6915b664c4e1b74168eed48dcf390098abb852093ee90a5cce9c727ec`, compiled
with zero Unity diagnostics but expired at the bridge's total deadline. Startup
began; its Splash entry exceeded the configured 30-second step timeout and
retried. No exact NUnit XML was returned. The bridge canceled its owned test
run and the Editor log showed restoration of Bootstrap. This is not a startup
pass, proof of test-storage execution, or proof that every restoration assertion
ran. Host/composition checks were isolated from that startup blocker. Request
`1bae18b534fd42879cedfe64c7ea3016` passed 57/57 (48 host, nine composition).
Request `ac9281e49ff842cf99ed1ba65e64e00e` passed the one actual-destruction
case with all three scenarios. Both bind the same corrected source hash above,
with zero compiler errors/warnings, no skipped/inconclusive tests and cleared
bridge markers. The host group returned after its outer wait expired; its fresh
terminal result/XML establishes the pass without rerunning it. Destruction
teardown also passed. Startup/storage integration and full phase completion
remain blocked. Do not increase production timeouts merely to make the test pass.

Follow-up diagnosis: the original log records Splash load at 33403.816 ms
(32480.258 ms Thread Wait), retry at 60.493 ms, then Loading, Persistent and
Menu. Therefore a permanently stuck Splash is not established. The wait cause
is unresolved; no device-performance or loader-defect conclusion follows.
One isolated startup run with a 600-second automation budget, unchanged game
timeouts/assertions and source hash, returned exact failure evidence:
`e157fbd4008a4d17b02e12f5427b0782`, 0/1, zero compiler diagnostics. SetUp refused
the retained `UnityArchitect.Tests.Startup.Isolation` marker from the canceled
run. Startup did not execute on this follow-up. Bridge markers cleared; fixture
restoration state is a different boundary and remains pending. The existing
guard must not be bypassed. Recovery requires verifying the saved start-scene
reference and test-owned marker in idle Edit Mode, restoring that reference,
then clearing only the fixture's two SessionState keys. Do not delete test or
player save directories. Recovery implementation/action awaits exact approval.

Limits: non-cooperative providers can delay shutdown; no force-termination or
new timeout wrapper is introduced. Mobile layout/touch, actual Release-player
exclusion, AOT and target-device frame budget remain separate checkpoints.

## Control fault containment — September 29

Approved scope `16b234f20334ed5ad901a1e9dc2b84f3947b3a62ae3125ae42cdee9778c2db06`
changes only the existing host, host fixture and three evidence records.
Implementation is internal; there is no new public API, dependency or serialized
configuration. Local compilation passed with zero errors/warnings. The one
normal Edit Mode host request `a2471fffec834cc092ecc77cca5336e6` passed 46/46,
none failed/skipped/inconclusive, with zero Unity compiler errors/warnings and
the required test assembly verified. Source hash:
`baf1255057e0701dedd08d6e1179e2964a5018133f6086aec8a8e89fe70d0118`.
The seven new cases passed in that group. No composition/destruction fixture
was rerun. Request/active markers cleared; exact-path authoring, meta identity
and diff checks passed.

- Slider mutations respect pending operations and shutdown. Text setters also
  check busy state; drawing a disabled control is not the sole mutation guard.
- Synchronous value/text/visibility/control failures set the actionable error
  status and log once per source until explicit Reload. Automatic refresh does
  not reset log deduplication; the set is bounded by cached controls plus host.
- The host restores GUI matrix, depth, enabled state and colors in `finally`.
  Owned scroll scopes always close. Picker faults dismiss the picker so the
  parent page can display the error. `ExitGUIException` is rethrown as Unity
  control flow, not swallowed or reported as a provider failure.
- Seven added fixture cases cover pending/shutdown slider mutation, repeated
  value/text/visibility failures, recovery and GUI-exit propagation. They do not
  simulate touch, draw a production popup, or prove rendering cleanup on device.
- Fault-injection cases intentionally emit `expected control read failure` and
  assert it with `LogAssert.Expect`. Such entries may remain red in Console;
  a passing fixture and zero compiler errors do not mean an empty Console.

Acceptance still requires the production UI to remain navigable after a picker
provider fails, and dragging a slider during pending work not to mutate its
value. This is a retained interaction checkpoint, not a conclusion inferred
from helper tests. Release-player and target-device performance remain separate.

## Context

The runtime debug hub is an optional, mobile-facing diagnostic surface. Its
values are supplied by live delegates and can fail when a scoped service is
missing, disposed, or temporarily unavailable.

## Verified project facts

- Search, rendering, and snapshot copy can all evaluate live debug values.
- Debug providers are registered in application composition, while the
  `UnityRuntimeDebugHost` owns the on-device UI and refresh loop.
- Current source gates the runtime debug surface through Game-owned
  `GameRuntimeConfig` permissions; `DiagnosticsUiConfig` owns only display
  settings. This changed policy still needs current-source Unity runtime evidence.
- The host exposes four stable workflow groups: Overview, Modules, Data, and
  Logs. Providers opt into a group through `IDebugPageGroupProvider`; an
  existing provider that implements only `IDebugPageProvider` remains valid
  and belongs to Modules.
- Group membership, sort order, and group ranges are resolved once by the
  registry. Switching groups or searching a group does not construct inactive
  pages; page construction remains lazy and cached.

## Reusable rules

- Route every read of a live diagnostic value through the same fault boundary.
  Cache an actionable error string for the refresh interval instead of letting
  one provider break the complete debug UI.
- When runtime diagnostics are disabled, do not create the host, pages,
  provider instances, cancellation source, or refresh loop.
- Treat page controls as an immutable snapshot and reject null controls during
  page construction.
- Keep group membership optional and backward compatible. Reject unknown group
  values during registry construction instead of letting navigation fail
  later.
- Keep the host independent of module-specific runtime APIs. A module that
  needs live state or test controls supplies a Game-owned provider or adapter;
  the generic host and Core diagnostic contracts know only pages, controls,
  groups, and their lifecycle.
- Keep the top-level group count fixed and small. Add a page to an existing
  workflow group before proposing another top-level destination.
- Prefer one aggregate status per architectural layer over one row per
  registered service. Include a short list of failures and cap its length for
  phone layouts.
- Diagnostics may observe failure, but they must not become required for normal
  application startup.

## Boundaries

- Resolving a service through a general `IServiceProvider` can instantiate a
  lazy singleton. A health page should only probe services that application
  composition already expects to exist.
- Error text is diagnostic data and may change between refreshes; it is not a
  stable machine-readable health contract.
- Empty groups remain visible but disabled until a provider exists. The current
  Dev/QA slice registers Data and Logs providers; registration does not
  establish successful interaction on a device.
- The group bar adapts from four columns to two and then one while preserving
  the 56-logical-pixel touch target. Geometry tests prove the calculation, not
  visible rendering, safe-area behavior, keyboard behavior, or physical touch.
- UI layout and touch behavior still require Play Mode or device validation.

## Validation evidence

### Composition gating slice (2026-09-28)

**Final gate passed:** request `9a1cb4a52b8642c0b3f11f539db1c0dd` ran 9/9
cases successfully, zero failed/skipped/inconclusive and zero compiler errors/
warnings. Source hash:
`eff1586bebab8e44eb5ee245b5502145aa951889c0203c6c4e14e356ef824583`.
XML: `Library/UnityArchitect/Automation/TestResults/9a1cb4a52b8642c0b3f11f539db1c0dd.xml`.
Request/active markers cleared. Disabled and validation-only composition creates
no host/log buffer/Data registry; enabled composition resolves unique provider
IDs, shares the Data registry, initializes the host and connects its log shortcut.
This is preview-scene composition evidence, not running shared services, a
Release player, device interaction or gameplay.

Approved follow-up scope
`c1e3773b533cce25e70ec4c7ac7420cff8428fb2ca6d18f484eee17eb0f16f7e`
fixes only pool-root destruction plus existing tests/docs. Pool cleanup checks
and Unity object access now execute on the main thread, using DestroyImmediate
outside Play Mode and preserving Destroy during Play Mode. The existing
composition regression verifies immediate removal of the pool-owned root,
survival of the application host and repeated Dispose. No public API/config
changes; off-thread and Play Mode execution of this pool cleanup were not rerun.
The initial failed attempt below is historical and superseded by this gate.

Approved tests/documentation scope:
`df1c2e833e10f6462a81bed95301f4c6af94dee1749414b21aea83f21803d5e4`.
Three cases were added to GameApplicationCompositionRootTests using a preview
Bootstrap scene and cloned config: disabled, enabled, and validation-only.
No production configuration or runtime source was changed.

Request `627f7b419bdf4d7b9498acc1af51f305`, source hash
`d6d9d16daa4d033386a6704eff2631242193324e7f66ad37ae63d708ad9c659d`,
executed nine cases: four passed, five failed, none skipped/inconclusive,
compiler zero errors/warnings and bridge markers cleared. Three new cases
failed because the test unnecessarily registered ISharedServiceProvider before
UnitySceneModule registered its real implementation. That stub is now removed;
the corrected source has not been rerun in Unity.

Two existing cases exposed a separate confirmed Editor validation defect:
BootstrapScene_WhenValidated_UsesOneRootAndStartupOwner and
BootstrapComposition_WhenBuilt_StopsRoutesBeforeSceneAndPool report
`Destroy may not be called from edit mode`. Their stack traces lead through
application/service disposal to UnityGameObjectPoolService.DestroyPoolRoot,
which unconditionally calls Object.Destroy on its owned root. This is not an
expected synthetic failure and must not be silenced with LogAssert.Expect.
Pooling required the separately approved follow-up above; it was not silently
changed under the original tests-only approval. The final gate closes this
specific Editor validation failure without suppressing its error log.

### Isolated Play Mode destruction gate (2026-09-28)

Approved scope:
`128802c9cc06e2df7412a411a3dec41e2ef771ccc264b050af9f51f9f616d391`.
The dedicated `UnityRuntimeDebugHostPlayModeTests` fixture is designed to enter Play Mode once
in a temporary empty scene and exercises cooperative cancellation, late success
and late failure after actual `Object.Destroy`. It does not invoke OnDestroy
directly. Production source/config/assets are unchanged. Scene setup and the
Play Mode start scene ownership is split: Test Runner retains/restores the user's
scene setup, while this fixture retains the start-scene override in SessionState
and restores it in teardown. It accepts only a clean untitled runner staging
scene with default components; unknown content or a pending restoration snapshot
refuses setup. The runner handles its pre-run modified-scene prompt; the fixture
does not automatically save any scene or answer that prompt.
**Final gate passed:** request `c898aa77474a4d47931e5cbf063eee99`, source hash
`cc75598c76b4277aab158680992cc58ab25ae6cb84580ac3c2cde1c077e439c9`.
One NUnit case passed all three scenarios in actual Play Mode: cooperative
cancellation, late success and late failure. Actual Destroy completed, the
captured token was canceled, the lifetime source released, async work settled,
and a new action was refused. Teardown passed its staging-scene and start-scene
restoration assertions and cleared its SessionState snapshot. The normal runner
finished successfully and request/active markers were absent. Compiler errors
and warnings: zero; failed/skipped/inconclusive: zero. XML:
`Library/UnityArchitect/Automation/TestResults/c898aa77474a4d47931e5cbf063eee99.xml`.
This closes the isolated host-destruction gate, not full application integration,
Release-player gating, mobile input or performance. No production fix was needed.

Historical attempts below explain corrected test assumptions, not current blockers.

First authorized request `46b67a509c7a410c8242a3aaab7a42f3` compiled with zero
errors/warnings and discovered the fixture, but its single test failed in SetUp
before entering Play Mode: the scene path was empty. Source hash:
`403bd75fe0250fdd57f991692fc65007b7e797ef2f8a4027642a483ff4fda146`.
No destruction scenario executed; request/active markers cleared. Inspection of
installed Test Framework `TaskList` and `CreateBootstrapSceneTask` confirms that
normal Edit Mode execution stores the previous scene setup then creates an
unsaved DefaultGameObjects scene before fixture setup. Thus the new fixture's
untitled-scene guard rejects the runner's own staging scene; this does not prove
the user has unsaved changes. The fixture required runner-aware isolation and
restoration. Its SetUp cannot independently prove
pre-run user scene cleanliness because the runner already replaced that scene.
That attempt established neither a runtime defect nor Play Mode success.

Continuation changed isolation to match the installed runner's scene ownership.
Request `4977d9c129b544b9b46f3cab350f63e4`, source hash
`bb1ef4eaa8e9de0cb9ba01af9feabba19cfc0be5487b914fa27d488a0d89646a`,
again failed in SetUp, before Play Mode: expected two default roots, observed
one. Compiler errors/warnings were zero. Project EditorSettings specifies 2D
default behavior, so the subsequent source correction expects one camera in 2D
and an additional light in 3D, while retaining clean-scene/component guards.
Neither setup failure established a runtime lifecycle result; the final gate
above validates the corrected fixture on this 2D project, not every 3D project.

Next approved request `f13654686d7846ab8a2bd2c1f9f56127`, source hash
`840d2aaeb49e41778ca6829cca85d88cb25662181ccfb28b99461ae956385bbd`,
compiled without errors/warnings, passed setup and entered Play Mode. Its one
test failed at the first destruction assertion: after one `yield null` the
GameObject still existed. Cancellation/late-completion assertions were not
reached. No teardown failure was reported; request/active markers cleared.
Latest source now waits for actual destruction with a five-second Editor-clock
deadline instead of assuming one runner yield equals a completed runtime frame.
The final passing gate above validates that bounded wait on the owning host.
Do not infer a host cancellation defect from the earlier timing assertion.

### Host lifecycle verification preparation (2026-09-28)

**Latest status: corrected Edit Mode shutdown contract gate passed.** Runtime
code is unchanged. The three cases now explicitly invoke the existing
`OnDestroy` callback and are named `Host_WhenShutdownInvoked_*`; teardown also
invokes cleanup before destroying owned hosts, including assertion-failure paths.
This verifies shutdown logic, not Unity callback delivery on real destruction.
The failed setup assumed a runtime-only MonoBehaviour would receive its runtime
callback when destroyed in Edit Mode. Do not add ExecuteAlways to production
code to satisfy that test assumption. Preserve a separate Play Mode destruction
checkpoint. Reference: Unity 6 ExecuteAlways documentation, which distinguishes
runtime callbacks from Edit Mode execution.

Final request `21ef97cb854647b680ebf1a1c6d03587` passed 39/39, zero failed,
skipped or inconclusive, requested assembly verified, zero compiler errors and
warnings. Source hash:
`af18cb2a364e1fa7d2df2e554875e814a49cd5f986a33b4265674f001fe11fd6`.
XML: `Library/UnityArchitect/Automation/TestResults/21ef97cb854647b680ebf1a1c6d03587.xml`.
Local Game test compilation also passed after restoring missing generated build
assets. Historical failures below are retained, superseded for the corrected
shutdown contract only. Release-player, real destruction, integration and device
claims remain open.

Approved tests/documentation-only fingerprint:
`d9d828b909d5033bfb5b99fffa2b5ac3eecc6d21ecb8c8b929a977b5fb3d998e`.
Runtime code, configuration assets and public APIs are unchanged.

The existing `UnityRuntimeDebugHostTests` fixture adds nine cases: four Editor
enable-flag combinations, duplicate-action suppression and subsequent reuse,
cooperative cancellation on actual host destruction, late success, late failure,
and recovery after an action fails. Disabled-host assertions cover no provider
resolution, no cancellation lifetime and no action invocation. Enabled hosts
must retain lazy page creation. These are test expectations, not executed proof.

The fixture now contains five coroutine `[UnityTest]` cases and no longer opts
into the context-free contract runner. Run it through the normal Edit Mode
Unity Test Runner; do not use `nunit-contract` or count the historical 54-case
result as execution of these new cases. The plain Game test project build
passed with zero errors and warnings. Unity execution is pending and was not
requested in this slice; the prior slow reload remains a separate open issue.
The flag matrix proves only Editor behavior when executed, not Release-player
gating, real-service integration, phone interaction or performance.

The subsequently authorized single normal Edit Mode request
`8661820a8b2e4c2f8d6644e3ddcc85d0` bound source hash
`82d46901e71609b11607b7b58e2d3e043a9bee134db4961a094f71f70ccda2d2`.
After 180 seconds the client returned pending with an active request, no test
discovery and no compiler diagnostics recorded. Observed stages included
awaitingReload and then awaitingCompilation. This is not a terminal test result
or proof of compiler readiness. Reconcile this exact request on continuation;
do not submit another run while it remains active, restart Unity, or treat the
earlier Data results as execution of the new lifecycle cases.

On the user's retry request, the old run was reconciled as terminal failed
(timeout, zero compiler errors/warnings), with no active/request marker.
One new authorized run `6135c247b51c47b38c18bec01aa28066` used the same source
hash, fixture and 180-second limit. It again returned pending/active after
compiling then awaitingReload, with zero discovered tests. No lifecycle result
is established. Reconcile this newer token first; no restart or duplicate run
was performed.

The next user-authorized retry reconciled the preceding run as terminal timeout,
then completed through normal Unity Test Runner:
`6c291c8632dd47c285c53abcd189eea8`, same source hash above, 39 executed,
36 passed, 3 failed, none skipped/inconclusive, compiler zero errors/warnings,
requested test assembly verified and request/active markers cleared. XML:
`Library/UnityArchitect/Automation/TestResults/6c291c8632dd47c285c53abcd189eea8.xml`.
Failures are `Host_WhenDestroyed_CancelsCooperativeAction`,
`Host_WhenDestroyed_ContainsLateFailure` and
`Host_WhenDestroyed_ContainsLateSuccess`: each expected the captured token to
be canceled immediately after `DestroyImmediate`, but observed false. Later
assertions in those cases were not reached. The existing explicit OnDestroy
invocation test passes. Edit Mode lifecycle delivery/setup is a candidate cause,
not a confirmed runtime defect; investigate that boundary before changing
production behavior. This is now a failed behavioral gate, not a pending run.

### Unified Data contract (2026-09-28)

Approved scope fingerprint:
`fa3e8cdaf292c676e2caec54f1df8681946833ed78011ea54f30f4711ddfd084`.
Source now uses one typed editor for Settings, mission rewards and results.
The two transitional field adapters have been removed. Settings registers after
its owning persistence load, not from page Refresh, and drains on shutdown.
The optional registry is supplied by composition; normal startup does not
require Diagnostics. Save keys, schemas and public Save APIs are unchanged.

Capabilities control UI availability and are checked again before mutation.
Snapshots carry an opaque context token plus a display label; every replaced
profile/session must receive a fresh token, including A -> B -> A. The current
owners remain app/scene-scoped; no Profile loading integration is claimed.
Owners compare revision/context/data before publication under their existing
operation gate. Settings retains its normal autosave policy.

Apply results distinguish runtime publication, requested persistence and its
confirmed/unconfirmed outcome. Persistence exceptions are conservatively
unconfirmed because they may follow a storage commit. The page does not retry
the whole Apply automatically. Dirty drafts block navigation; uncertain writes
require an explicit runtime reload. Runtime listing skips storage enumeration;
stored preview I/O occurs only when requested. Preview still reads the complete
file, so its display limit is not an allocation budget.

Game and Game.Tests dependency compilation passed with zero warnings/errors.
An initial build used an external temporary MSBuild target to exclude two
deleted adapter paths still present in Unity-generated projects. The generated
source list subsequently updated, and the final plain
`dotnet build UnityArchitect.Game.Tests.csproj --no-restore -m:1 -v:q` also
passed with zero warnings/errors. No generated project was edited.
This is C# compatibility evidence, not live Unity compiler or executed-test evidence.
Exact-path authoring and diff hygiene passed; each of the three new GUIDs is
unique across Assets/Packages. No C# consumers reference the removed adapters.
The existing fixtures were extended for context replacement, capabilities,
registration/shutdown, dirty-owner departure and Settings partial success.

With explicit authorization for one Edit Mode run, request
`aa06ea1039734a75874d8bef65c23160` executed through Unity Test Runner on
September 28. Canonical source hash was recomputed after execution and matches:
`9940f76912e9bfc5f6fe3b9cbf4cf87ff762089919f48d2332a7ea1a18f9e449`.
Compiler diagnostics were zero errors and zero warnings. Exact NUnit XML at
`Library/UnityArchitect/Automation/TestResults/aa06ea1039734a75874d8bef65c23160.xml`
reports 54/54 passed, none failed/skipped/inconclusive:

- `Game.Debugging.Tests.UnityRuntimeDebugHostTests`: 30/30.
- `Game.Tests.Gameplay.MissionRewardedAdClaimServiceTests`: 19/19.
- `Game.Tests.GameSettingsPersistenceNotificationTests`: 5/5.

The outer request remains **failed**, not passed: its assembly list mistakenly
included the runtime assembly `UnityArchitect.Game`, which cannot appear as a
test assembly in Test Runner discovery. This is a request-construction failure,
not a product assertion failure. The exact XML supports the narrower executed
fixture results above; do not describe this as a successful bridge terminal gate.
For a later test request, list `UnityArchitect.Game.Tests` only and bind runtime
changes through source paths; runtime assembly compilation was already checked.
No request/active marker remained after that result.

On the user's next continuation, corrected request
`06d49464e4e34f4799c9124d710c7a02` listed only the test assembly and bound the
same source hash. It terminated with automation timeout, zero executed tests
and zero compiler diagnostics; no XML or request/active marker remained.
The last observed stage was awaitingReload after successful script compilation.
Client source confirms that `--wait-seconds 45` sets both the client wait and
the entire request deadline, including import/reload. Thus this attempt does
not establish a hung runner or a product regression, nor a clean outer pass.
For a separately authorized future run, select an adequate request deadline
and yield the shell call early; do not shorten the request deadline merely to
keep chat updates responsive. No further retry was submitted.

On the next explicit approval, request
`5b1d23c6a45e4e938ee9fbf2bf6f2dc0` used the corrected test assembly and a
180-second deadline, with the same source identity. The client returned pending
after 180 seconds. At the final observation, active state remained awaitingReload,
no terminal result or request-specific NUnit XML existed, and the Editor log
ended at Begin MonoManager ReloadAssembly after a successful 40.73-second build.
This is an unresolved reload boundary, not an executed-test failure or a terminal
timeout result at that observation. On the following continuation, the terminal
result became failed due to automation timeout, with zero executed tests and
zero compiler diagnostics. Only result.json remained; request/active markers
were absent. The latest recorded domain reload took 311348 ms, including
277400 ms in BeginReloadAssembly, and subsequent refresh activity was logged.
This establishes a reload exceeding the deadline, not its underlying cause or
a Data assertion failure. Do not keep increasing timeouts or resubmit unchanged;
investigating slow Editor reload is a separate bounded task. No restart was performed.

The earlier 54-case XML remains source-matched fixture evidence. After the
manual checklist (Apply and observing the game, Apply & Save/reopen, and draft
navigation), the user reported "ok roi" on September 28. Record this as user-
reported acceptance of that Data workflow, not agent-observed device evidence.
The user did not identify the device, operating system, tested values or files;
do not promote it to Android/iPhone performance, IL2CPP or broad persistence proof.
The Data implementation slice can be integrated with these evidence boundaries.
The clean outer automation gate and slow-reload cause remain separate open
engineering issues; no further retry is required just to reproduce the same
source-matched assertions. No agent-driven Play Mode, scene mutation or Editor
restart was performed.

### Runtime-first vertical slice (2026-09-25)

The approved direction supersedes the proposed Save-module binding expansion.
Save APIs and schemas remain unchanged. Data defaults to connected runtime
owners; file previews cannot determine runtime editing availability. Apply
updates runtime without explicitly persisting; Apply & Save requests both.
Normal autosave is not suppressed, and Revert Draft is not an undo operation.

Mission rewards now use a generic typed editor and detached public-field DTO
documents. Objects/lists are editable without per-field adapters. Reflection is
bounded to supplied snapshots, never arbitrary services or Unity objects.
Unsupported/private/polymorphic data is rejected rather than silently rewritten.
The owner validates the complete candidate and checks its baseline inside the
existing gate. Scene-scoped leases still drain on unregister. The result popup
subscribes only while active and versions asynchronous reads to reject stale
results. Existing reward outcome labels are preserved during balance refresh.
The base Presenter sets IsActive after OnActivate returns. The popup therefore
owns an observation flag spanning its activation callback and clears it during
unsubscribe/rollback; using IsActive inside a synchronous first read would
incorrectly discard that result. This source lifecycle boundary does not
establish visible popup acceptance by itself.

At this historical gate, Settings and best results remained transitional adapters with explicit persistence
choice; generic migration of every owner is not claimed. The reward adapter and
its meta were removed after replacing composition with RuntimeDebugDataEditor.
A future owner integrates one reader/apply operation, not one editor per field.

Current Game and Game.Tests compilation passed with zero errors/warnings.
Request `87ade3e01d334fac8b16e41aafe492d4` passed 46/46 focused NUnit
contract cases before the final activation-flag correction, with zero compiler
errors/warnings and no skipped cases, at
source hash `2071770bc909ac3538c0d3e7b1fb2c73b9c4f709103bb2b8f476c5ab5da81488`.
After the activation-flag correction, Game/tests compiled again with zero
errors/warnings. Final request `9d89e1f22be54f528b0c5ac04e49ae97`,
source hash `e8c37f325e42901a4b9a4bfe681767a991e8035a986b5272b3d8d606d34fa664`,
was active after the bounded 120-second client wait. Reconciled on September 28:
its terminal result is failed due to automation timeout, with zero tests and
zero compiler errors/warnings. No request/active marker remains. This is not a
product assertion failure or a final-source pass. Do not repeat the unchanged
request without a changed validation condition. Architecture Doctor last reported stale
manifest freshness (one error); no new architecture success is claimed.
The two existing Game fixtures cover structured draft isolation/list operations,
storage-independent provider Apply, complete validation, conflicts, persistence
and lease shutdown. Exact-source authoring passed with zero issues and all
three new asset GUIDs occur once. The obsolete reward adapter has no C# consumers.
Tests exercise in-memory stores, not real files, visible popup refresh, phone
keyboard/touch or IL2CPP behavior. The next manual acceptance is editing runtime
coins in Gameplay, observing the open result popup, then saving and reloading.
No Unity restart or Save-module redesign is authorized by this slice.

### Revised requirement and UI correction (2026-09-25)

The user clarified that every JSON document needs a generic field editor and
application path, not one Diagnostics adapter per key. The owner-specific
editing implementation below is therefore an interim implementation, not
completion of the current Data requirement. Save currently returns detached
values and several consumers copy their fields or load only once. Generic JSON
editing alone cannot refresh those copies. The subsequent runtime-first decision above replaces the proposed common
Save/application binding; this paragraph records the earlier requirement.

Within the existing UI scope, FPS placement now uses measured content dimensions,
reserves no badge space at zero errors, and expands touch height inward without
moving the glyph frame. Scene uses per-scene name/state groups and opt-in
technical rows. Close is unchanged as explicitly requested. The Game test
dependency graph compiles with zero errors/warnings and the diff passes hygiene.
The updated corner helper test has compiled but has not run on this source;
actual corner alignment and Scene readability still require user observation.

### Owner-mediated QA editing (2026-09-25)

The user approved expanding Data beyond Settings, text-only FPS configured
independently of dialog scale, and flexible Scene content. The application-owned
editor catalog is present only when Diagnostics is enabled. Game-owned adapters
describe editable fields; the dialog does not inspect arbitrary object graphs
or mutate private fields through reflection. Gameplay scene lifetime registers
the existing mission repositories and unregisters them on shutdown.

Mission writes compare immutable owner/revision/value snapshots under the same
gate as gameplay writes. Storage commits before cached live values change.
Shutdown cancels requests and drains the editor lease before removing it;
re-entered scenes cannot accept drafts from a previous owner. Settings keeps
its established live-setter/autosave semantics and explicitly reports a failed
flush; retry is allowed only while the intended live values still match.

Key availability is not a promise that every stored schema is editable: mission
keys require their owning Gameplay scene; unknown schemas and production IAP
entitlements remain read-only. Remote Config continues using session overrides.
Existing screen snapshots may need normal re-entry after an edit.

The current Game test dependency graph compiles without errors or warnings.
Request `8b533d77d93c4511bfc8a4464cc1f12e` passed 36/36 focused cases,
with zero Unity compiler errors/warnings, at source hash
`c4fa7469a48f83f18204fe5f76b55a98c522953cb926be4ca657f71be0797756`.
An additional guard now skips Settings registration while its key is not loaded.
That updated source compiles; final request `0a85e4c4a2644bc28562a3400f16376d`
at source hash `24d0b6b0641a96af1f1019c865176e15d96a02076338554f1fa2d344a3e9814f`
subsequently expired before test execution (terminal failed result, zero tests).
No 37-case pass was established. Do not resubmit that unchanged historical
request or restart the Editor.
Exact-path authoring validation passes with zero issues; the
ten new asset GUIDs each occur once. Architecture manifest refresh remains pending.
Focused cases cover reward persistence/reload, invalid input, stale drafts,
storage failure/retry, cancellation, best-result use and registration draining.
Physical keyboard, touch, four-corner visibility, real-file save/restart and
frame-time acceptance remain device checkpoints, not compiler claims.

### Phone interaction correction (2026-09-24)

The user reported that Data selection did not visibly expose editable data,
text and controls were too small, and Logs lacked actionable severity/detail.
The previous 27-case gate did not establish these production UI workflows.
Do not treat its passing result as evidence that these complaints were resolved.

The approved correction adds a searchable full-page choice picker, page-open
loading and asynchronous selection reads, owner-dependent edit visibility,
larger short-edge-scaled controls, typed log severity and separate stack detail.
The FPS launcher links a session error-count badge directly to filtered Logs.
Only the existing GameSettings owner can be edited; unknown schemas and IAP
entitlements remain explicitly read-only. Page objects remain cached while
typing. No gameplay, backend operation or UI framework migration is included.

Current generated Game test project and dependencies compile with zero errors
or warnings. Focused tests exercise page-open/selection reads and owned settings
edits using in-memory persistence; they do not prove physical selection,
keyboard/caret behavior, real-file autosave or device performance. The existing
DebugPage.cs multi-type/filename authoring violation predates this change and
is preserved rather than introducing an unapproved file migration.

Focused request `2bcb4088b2ad43fb80c26e7d7704b85e` ran 18 cases: 17 passed;
the new Data case failed before its workflow because the test's settings asset
lacked its required language code. The fixture now supplies `en`; the updated
test dependency graph compiles cleanly. Follow-up request
`c049837d2de6457cb79c4db9880970a4`, source hash
`ca9d06e070f62dd404967bb511d301fdf10565ab5b2955bb08424344eebaa928`,
was subsequently rejected with zero tests; it is not current success evidence.
The September 25 36-case result above includes the corrected Data workflow.
No Editor restart is authorized. Architecture refresh and actual device
interaction remain separate gates; do not revive the expired request.

Acceptance still requires opening Data on a phone, selecting a key, seeing its
snapshot, editing an allowed field and observing persistence; also verify the
FPS/error badge, severity filters and long stack readability. Use the actual
host result to close these workflows, not compiler or geometry evidence.

### Dev/QA source and automated gate (2026-09-24)

The user approved useful Data/Logs workflows and removal of redundant module
controls. Source now supplies save-key inspection, owner-mediated settings
field edits, session Remote Config overrides, and bounded startup log capture.
Settings and Localization providers remain on disk but are no longer composed.
Time uses button presets; Scene and Audio are read-only. Unknown save schemas
and purchase entitlements remain read-only rather than bypassing their owners.

CLI compilation of Game tests (including their runtime dependency graph) and
Remote Config tests succeeded with zero errors/warnings. A temporary external
MSBuild include target was needed because generated project files omitted
three new source files: IRemoteConfigOverrides, ISaveInspection, and
RemoteConfigDebugPageProvider. This is source compatibility evidence only,
not successful Unity import or executed tests. No generated project was edited.

Unity requests through `f2f73925a8944f2399271c2a054549bb` failed with two
missing-interface compiler diagnostics and zero executed tests. Its response
files omitted the new interface files despite targeted source/assembly import.
The reason that import omitted them remains unresolved. The user handled
Editor recovery and then reported it ready. All three new files subsequently
appeared in their owning generated projects without editing those projects.
Do not generalize an unverified cause or repeat the earlier unchanged imports.

Fresh Unity request `5e62e018f1c54d3a8309ec8e1dd51c0f` bound source hash
`56943e86163dcf4359affb8d4bcb0ebb1b6e282d846e31ab931132187cfc8ac2`,
compiled with zero errors/warnings, and passed 27/27 focused NUnit contract
cases with no skipped or inconclusive cases. The two fixtures are
`Game.Debugging.Tests.UnityRuntimeDebugHostTests` and
`UnityArchitect.Systems.RemoteConfig.Tests.RemoteConfigServiceTests`.
New cases cover bounded/redacted logs, immutable action rows, valid/corrupt
envelope previews, override persistence across fetch without cache pollution,
clear-to-base behavior, and invalid/canceled override rejection.

Refreshed architecture manifest SHA-256
`7287a8397fb6156f4bb8e804288c5d9f8544cae4196bf0f3e175ecb146a35938`
passed Doctor 9/9 and evaluation 6/6. Automation request/active files and
architecture request/import markers were absent after completion.

The implementation/automated phase can be committed; the full Diagnostics
module is not declared complete. Next gate: user-visible Data/Logs interaction,
settings Apply/autosave/reload, Remote Config runtime-consumer behavior, startup
capture, and phone keyboard/touch/performance evidence. Storage enumeration and
owner-mediated Save edits have compilation/source review but no dedicated
end-to-end runtime fixture in this slice.

Diff hygiene and all nine new meta/GUID checks passed. The bounded authoring
validator still reports the existing `DebugPage.cs` primary-type mismatch and
legacy multi-type files (`DebugPage.cs`, `IGameSettingsPersistence.cs`, and
`RemoteConfigServiceTests.cs`); no new-file naming or formatting issue remains.
Those existing structures were retained rather than expanding this slice into
a file-layout migration. Preserve unrelated user/Editor changes, including
Addressable settings, during eventual staging.

## Hypotheses

- The revised layout should be easier to use on a phone. It still needs visible
  touch, text selection, keyboard, narrow safe-area, and scrolling checks.
- Refresh-bounded snapshots should reduce rendering work. No Android/iPhone
  frame-time or allocation measurement has been taken for this slice.

## Historical grouping gate

At source hash
`17ebdb22e2fceab92b4530f8144ce01cbbde5e43f202abe0421e2aa209e6253a`,
Unity compiled the current Core contract, Diagnostics host, Game providers,
and Game tests with zero errors and warnings. Focused NUnit contract request
`4b378ed0c3cf4abeb62fa3716e3e708e` passed 13/13 registry, grouping,
navigation, layout, lifecycle, and failure-containment cases. Refreshed
architecture manifest hash
`54bc7d54316dbfc8172fca81674492f133b541c78de55f37f771f57894547765`
passed Architecture Doctor 9/9 and evaluation 6/6. Visible Play Mode and
Android/iPhone device validation remain deferred.
