---
knowledgeType: checkpoint
topics: architecture refactor, code review, campaign order, resume
scope: user-directed analysis, refactor and improvement of project code in batches
claimState: mixed
confidence: medium
verifiedAt: 2026-11-28
evidence: user approval in conversation on 2026-11-28; architecture manifest refreshed 2026-11-28T03:07:21Z (68 modules, 0 validation issues); Unity bridge request 159dee61a09e4ec8805360c753b3d85f (119/119, source hash 137606f7…fa53bb); Documentation/ArchitectureMap.md
freshness: source-bound
invalidatedBy: a user change of order or scope, a completed or reopened batch, or a layer, module or dependency-rule change
---

# Architecture Refactor Checkpoint

## When to use

Read when starting, resuming or reporting a batch of the architecture refactor.
Read [ArchitectureMap](../../Documentation/ArchitectureMap.md) first for
orientation. This record holds order, position and decisions; it is not
evidence that code is correct or verified.

## Working agreement

- The user and the agent proceed in batches. Each batch: review the scope →
  exact change list → user approval → implement → verify → update this record.
  Approval of one batch never covers the next.
- Every batch review report has three parts: (1) how the scope runs (flow,
  with a diagram when useful), (2) what it contains (components and their
  responsibilities), (3) problems with evidence and the proposed fix for each.
- A batch may close with findings only; refactoring is not mandatory when the
  review finds nothing worth changing.
- Each batch also corrects outdated or wrong documentation inside its scope,
  listed in the same change list and approved with it.
- The project targets Android and iOS. Gameplay is test content and stays out
  of scope until gameplay development resumes.
- `ARCHITECTURE.md` stays the approved target; this campaign implements it in
  slices and does not change it without a specific user decision.

## Order

Assumed bottom-up so that consumers are changed once. The user may reorder;
record the change here.

| Batch | Scope | State |
| --- | --- | --- |
| 1 | Core (`Foundation/Core`) | done 2026-11-28 (runtime; `Core/Editor` moved to Batch 3) |
| 2 | GameFlow (`Foundation/GameFlow`) | done 2026-11-28 (runtime; Editor authoring moved to Batch 3) |
| 3 | Platforms.Unity foundation (Bootstrap, Automation, EditorUi) plus Core and GameFlow Editor tooling | done 2026-11-28 |
| 4 | Runtime infrastructure modules: Logging, Threading, Time, Scheduling, Lifecycle, Events, Diagnostics | done 2026-11-28 |
| 5 | Data and content modules: Resource, Pooling, Save, PlayerProgress, RemoteConfig, Localization | done 2026-11-29 |
| 6 | Presentation modules: Presentation, MVP, UINavigation, Transition, Audio, Haptics, Quality, Input | done 2026-11-29 (a579af6) |
| 7 | Application flow and services: Scene, Network, Privacy, Analytics, Advertising, IAP, Authentication, LocalNotifications, Optimization | implemented 2026-11-29, awaiting commit approval |
| 8 | Game (`Assets/Game`), excluding gameplay test content (`Features/Gameplay`) | pending |

## Current position

- **Batch 5 review notes:** Review read Resource, Pooling, Save and
  Localization runtime, RemoteConfig behavior and timeouts, and PlayerProgress
  for blocking waits, HTTP timeouts and polling; Editor tooling was not read.
  Baseline: 433/433 Edit Mode tests.
- **Batch 5 usage-flow analysis (2026-11-29):** outside gameplay, Addressables
  memory flows through Scene (route scenes), UINavigation (popup prefabs,
  KeepAlive cache) and Audio (SFX loaded and released per play, including every
  UI click). Groups: `Scenes` (6 scenes) and `Default Local Group` (UI click
  SFX, menu and gameplay popups, gameplay content) both use Pack Together.
  Because Persistent shares the Scenes bundle, that bundle never unloads, so
  assets used only by an exited route stay in memory; nothing calls
  `Resources.UnloadUnusedAssets` except the new low-memory unloader. The route
  navigator has a covered cleanup stage (after releasing the exited route,
  before reveal) suitable for unloading. Proposed: M1 split the Scenes group
  per scene plus a shared dependency group, and unload unused assets in the
  covered cleanup stage; M2 split Default Local Group by lifetime and keep UI
  SFX resident (Audio, Batch 6); keep R1 as the last-resort net; UINavigation
  KeepAlive cache joins the low-memory criteria (Batch 6).
- **Batch 5 findings:** P1 Pooling keeps idle instances on `LowMemory` although
  `ClearInactiveAsync` exists (I1 criterion). R1 Resource owns no cache; the
  I1 criterion needs a decision (unload unused assets on `LowMemory`, or
  document that handle owners release). C1 the cloud-save HTTP transport polls
  through the main-thread dispatcher every 10 ms (Game config and default),
  allocating per poll during uploads. L1 Localization has no direct contract
  tests. Positive: Save writes off the main thread with temp-and-replace,
  recovery and checksums; Remote Config fetch timeout 4 s under a 5 s step;
  no blocking waits; Localization data is small (5 locales x 146 keys).
- **Cross-module gaps (2026-11-29):** traced in
  [Runtime Flows](../../Documentation/RuntimeFlows.md#gaps) as X1-X9. Each
  later batch must close the gaps assigned to it there: Batch 6 X2 (UI audio
  bank), X3, X4 (audio suspension API), X8; Batch 7 X4 (ad guard), X6, X7;
  Batch 8 X1 (split Scenes group), X2 (groups by lifetime), X5.
- **Batch 5 result (2026-11-29):** P1 pools clear idle instances on
  `LowMemory`; R1 (a) throttled low-memory unloader kept as last resort; M1(b)
  `IUnityAssetMemory` plus unload in the navigator's covered cleanup stage
  after a released route; C1 cloud-save poll 100 ms; L1 Localization contract
  tests (8). Verified: Unity bridge `55819edc6c7d41758346f0a2afa7d652` 377/377
  (Pooling, Resource, Localization, PlayerProgress, Game cloud config,
  routing, bootstrap, flow), 0 compiler diagnostics; package catalog and
  boundary audit valid; Packaging tests 83/83. Observation: two gameplay
  play-mode tests fail only inside a full 2,731-test run and pass alone
  (out of scope; do not use `Game.Tests` as a filter, it selects everything).
- **Batch 6 implemented (uncommitted):** X2 `IAudioSfxBank` resident clips,
  `PlaySfxAsync` borrows them; Game preloads UI feedback sounds for the
  Persistent scene. X3 UINavigation provider releases inactive `KeepAlive` and
  warmed targets on `LowMemory` (resident UI audio kept on purpose). X4
  `IAudioSuspension` (counted `AudioListener.pause`), held by the full-screen ad
  guard. X8 Menu input `Back` (Escape, gamepad East): dismiss top popup, else
  Android `moveTaskToBack`. T6 fade frame step capped at 1/30 s. H1(b) click
  haptics off in the Game profile; H1(a) native short haptics deferred.
  Verification: compile 0 warnings; Menu and Presentation 20/20; UINavigation,
  Audio, Transition 54/54; Game Bootstrap, Flow, ApplicationRouting and rewarded
  ad 117/117; governance ok; docs current; catalog valid; boundary audit valid;
  Packaging 83/83. Not unit-tested: Audio backend and UINavigation provider
  low-memory paths (need AudioListener and Addressables fixtures). Pre-existing:
  the authoring validator rejects the dotted partial file names in UINavigation
  (`*.Ownership.cs` and siblings).
- **Batch 7 implemented (uncommitted), sources checked first:** AppLovin MAX
  must initialize once (support.applovin.com); Firebase Remote Config: fetch
  per launch, activate where values cause no dramatic change, avoid frequent
  fetches (firebase.google.com/docs/remote-config/loading); AppLovin retry
  guidance is exponential backoff to a cap.
  - X7: `AdvertisingService` retry refreshes a degraded consent (providers
    return early once initialized; MAX runtime never re-runs native init).
    Game `AdvertisingRecoveryCoordinator` retries a Failed service on
    reconnect or online resume, at most every 30 s.
  - X6 (b): Game `RemoteConfigResumeRefresher` refreshes when the app resumes
    12 h or more after the last refresh, deferred to the initial (Menu)
    route, not navigating, online. Wall clock, because Android monotonic time
    stops in deep sleep.
  - N1: connectivity probe backoff 3 s doubling to a 60 s cap; resets on
    success, interface change and resume. Network tests get internals.
  - P1: Privacy step untimed reason `LocalOperation`; README gives the rule
    per provider kind (network providers must be `BoundedInternally`).
  - L1: notification provider is `IDisposable`, unsubscribes static
    Application events, ignores a late subscribe after dispose.
  Verification: compile 0 warnings; Advertising, Network, Notifications,
  Privacy 159/161 (2 pre-existing Privacy drawer test failures, also failing
  alone: `currentViewWidth` called outside OnGUI); Game coordinators 9/9,
  Bootstrap, Flow, Routing, Menu 115/115, Analytics 17/17; governance ok;
  docs current; catalog valid; boundary audit valid; Packaging 83/83.
  Authoring findings left are pre-existing (dotted partials, test file name,
  two `#if` variants in one file).
- **Batch 8 implemented (uncommitted, 2026-11-30):** X5 settings save starts
  on background (`GameSettingsPersistence` observes `IUnityLifecycle.PauseChanged`);
  I3 `LogConfig.releaseMinimumLevel` (game asset Warning) and release players
  drop Log/Warning stack traces via `Application.SetStackTraceLogType` (Player
  Settings left alone: it is the Editor Console setting too); Privacy drawer
  tests deterministic through `RunPendingBuilds` (`EditorApplication.delayCall`
  does not run during an Edit Mode UnityTest); X1/X2 Addressables groups
  `Resident`/`Menu`/`Gameplay`, Scenes packed separately, Analyze reports no
  bundle duplicates; Haptics `Handheld` guarded for non-mobile players (it
  broke Analyze and any desktop player build); SettingsPopup composition test
  input map gained the Batch 6 `Back` action. Kept unused
  `Initialize*GameFlowStep`. New open gaps X10, X11 in Runtime Flows.
- **Batch 8 hang (pre-existing, fixed 2026-11-30):** `GameplayRouteContributorTests`
  deadlocked the Editor (main thread in `Monitor.Wait`, same test on the
  stashed baseline): `Assert.ThrowsAsync` blocks the main thread while the
  release-failure path awaits a main-thread continuation. The fixture now
  awaits expected failures (`ThrowsAwaitedAsync`). Other fixtures still using
  `Assert.ThrowsAsync` passed here; convert them if one hangs.
- **Batch 8 verification (2026-11-30):** Unity bridge, 0 compiler
  diagnostics: settings background save 3/3, settings persistence 20/20,
  Logging 24/24, Privacy 14/14, composition 10/10, Gameplay Edit Mode
  fixtures 10/10 + 23/23 + 15/15, `Game.Tests.Persistent` 86/86; Addressables
  Analyze bundle duplicates: none. Authoring validator passed; boundary audit
  and package catalog valid. Not run: `GameplayEntryPlayModeTests` (play mode),
  `check_source.py` (needs Python 3.12).
- **Batch 8 committed** as `7d8dbf2`.
- **X10/X11 (uncommitted, 2026-11-30):** X10 `ApplicationRoutingConfig.TryGetRegistered`
  matches by reference then stable id; `NavigateAsync` resolves the requested
  route to the registered instance (Menu's bundle copy of `GameplayRoute` would
  otherwise throw "not registered" in builds); test
  `Navigate_WithBundleCopyOfRegisteredRoute_UsesRegisteredRoute`; routing
  46/46. X11 `TMP Settings` default font LiberationSans, global fallbacks
  removed; Analyze Resources duplicates now only LiberationSans (Splash) and
  the TMP mobile shader; localization and text tests 39/39.
- **X10/X11 committed** as `f3d06bc` (the new route-copy test fails without
  the id match, verified by temporarily removing it).
- **Async assert sweep (uncommitted, 2026-11-30):** `Game.Tests.AsyncAssert`
  (`ThrowsAsync` exact type, `CatchAsync` derived) replaces every blocking
  `Assert.ThrowsAsync`/`Assert.CatchAsync` in `UnityArchitect.Game.Tests`
  (11 files); converted fixtures 73/73, 92/92, 55/55.
  `GameplayEntryPlayModeTests` 4/4 after its handle checks were made relative
  to the resident UI audio handle (Batch 6 keeps UI sounds resident; the test
  predates that). Open: `UnityCloudSaveCandidateReaderTests.ReadAsync_When
  CanceledDuringResponse_WaitsThenDiscardsPayload` spun the Editor (high CPU,
  no completion) when run after the Identity, Debugging and Flow fixtures in
  one request; it passes alone on both baseline and converted code. Cause not
  established.
- **Async assert sweep committed** as `af17d48`.
- **Splash font (2026-11-30):** Splash text uses `RobotoSDF` (Resident) instead
  of LiberationSans, so the Splash bundle no longer copies TMP's stock font.
  Splash loaded 11 times in `ApplicationStartupFlowTests` (about 700 ms each).
  Open: in that run `Addressables_WhenAddressIsMissing_FailsAndAllowsNextLoad`
  failed after one Splash load stalled 106 s, and
  `Startup_WhenBootstrapSceneRuns_ReachesMenuAndShutsDownCleanly` did not
  finish within 8 min while the Editor logged continuous "Curl error 35: Cert
  verify failed"; not yet compared against the pre-change baseline.
- **Acceptance criteria carried forward (I1):** Batch 5 Resource and Pooling,
  and Batch 6 Audio, must release rebuildable caches on
  `IUnityLifecycle.LowMemory` (Application Flow §7).
- **Batch 4 result (2026-11-28):** I2 event subscriptions resolve diagnostic
  names lazily (only when an inspector asks); T2 the dispatcher budget test
  counts per PlayerLoop pass (renamed `..._DispatchesAtMostOnePerPlayerLoopPass`);
  I1 recorded in the Lifecycle README and as criteria above; I3 deferred to
  Batch 8. Verified: Unity bridge `8b765c70d2cf491abd8b5c27b4edf734` 87/87,
  Threading and Events rerun plus Analytics 78/78, 0 compiler diagnostics.
- **Batch 4 findings:** I1 only Analytics listens to `LowMemory`; Resource,
  Pooling and Audio do not release caches as Application Flow §7 requires
  (fix belongs to Batches 5 and 6). I2 Events `Subscribe` runs reflection and
  builds diagnostic strings on every subscription in all builds. I3 the Game
  `LogConfig` enables every level for every build (low volume today; Batch 8).
  T2 `Post_WhenOperationBudgetIsOne_DispatchesAtMostOnePerEditorUpdate`
  measures per `EditorApplication.update` instead of per PlayerLoop update and
  fails in full runs. Positive: Lifecycle and Scheduler dispatch do not
  allocate per frame; Scheduler coalesces after resume; Diagnostics is off and
  not rendering in Production.
- **Batch 3 result (2026-11-28, all approved items implemented):**
  - B1 (option a): Bootstrap no longer scans scenes loaded after startup;
    later scenes use Scene module scopes.
  - E1: local edits to a consumer's root `AGENTS.md` are backed up (first
    `.pre-unityarchitect`, then timestamped) with a warning before replacement;
    the last synchronized hash lives in Library.
  - E2: the Core package creates a `CLAUDE.md` loading `AGENTS.md` only when
    missing.
  - T1: the invalid sample fixture is `[Explicit]`.
  - D3: Bootstrap README added; Startup Flow, Unity Architect README and the
    Packaging README and templates updated.
  - Review depth: Bootstrap runtime in full; Automation, Core/Editor and
    GameFlow Editor for hooks, file writes and repaint cost; EditorUi helpers
    and package catalog internals not read line by line.
  - Verified: Unity bridge `0a2a8b874d2e4fef90e368fac144c2ba` (Foundation
    tests 171/171, 1 explicit sample skipped) and
    `02f612a21bda47c79dfc53983bc85a91` (Game bootstrap, flow and routing
    107/107), 0 compiler diagnostics; Packaging tests 83/83.
- **Batch 2 result (2026-11-28, all approved items implemented):**
  - G1 (option a): a timed-out attempt gets a 2-second grace period, then is
    abandoned without retry (`GameFlowStepTimeoutException.AttemptAbandoned`).
  - G2: `GameFlowStep.untimedReason` plus an inspector warning; the seven
    untimed Game steps record their reason.
  - G3: token lifetime documented on `GameFlowStep.ExecuteAsync` and README.
  - G4: `[CreateAssetMenu]` removed from the abstract `GameFlowPhaseScope`.
  - G5: no change (observation only). G6 (option a): restart message recorded
    as the decision in Application Flow.
  - D2: GameFlow README gained failure, timeout and cancellation contracts;
    Startup Flow and Application Flow updated.
  - Verified: Unity bridge `cf1655f9b37341d1b7c158d6c98aa8d6` GameFlow.Tests
    and Game.Flow.Tests 89/89, 0 compiler diagnostics; governance ok.
- **Noted for later batches:** unused `Initialize{Analytics,Advertising,IAP}GameFlowStep`
  in Game (Batch 8); Privacy initialization has no internal network timeout
  (Batch 7). `Core/Editor` (package management, agent instructions) is
  reviewed in Batch 3 with the other Editor tooling.
- **Batch 1 result (2026-11-28, all approved items implemented):**
  - F1: public `IServiceScope` and `ServiceCollection.BuildScope(parent)`;
    Scene uses them and its `InternalsVisibleTo` was removed.
  - F2 (option a): transient `IDisposable` is rejected at registration
    (type) and at resolution (factory result).
  - F3: `ServiceDescriptor.FactoryIdentity` makes the collection duplicate
    check compare the caller's delegate.
  - F4: the architecture analyzer skips types from assemblies that reference
    `nunit.framework`; manifest went from 88 modules / 8 issues to 68 / 0.
  - F5: documented contract (shutdown before Dispose) on `IApplication`;
    no behavior change.
  - D1: Core section of `Assets/UnityArchitect/README.md` rewritten; type-level
    comments added to Core entry types.
  - Verified: Unity bridge 119/119 (Core 65, Scene 47, Game architecture
    validator 7), 0 compiler errors or warnings; governance check ok.
  - Still open: the generated public API inventory is not regenerated (needs
    `dotnet`, not available in the agent VM); the Core ledger entry records the
    four new or widened APIs. Documentation re-exported 2026-11-28 after a
    manifest refresh (55 documents, `--check` and `--check-inputs` pass);
    after the inventory is regenerated on the Mac, export again so the Core
    page lists `IServiceScope` and `BuildScope`.
- **Completed:** orientation map written (`Documentation/ArchitectureMap.md`);
  standard application flow approved (`Documentation/ApplicationFlow.md`).

## Decisions

- 2026-11-28: [Documentation Standard](../../Documentation/README.md) is the
  single owner of document placement; root `CLAUDE.md` only loads `AGENTS.md`.
  The repository copy of the generic `code-agent-skill` was deleted at the
  user's request; the skill stays in the user's account. ProjectReview,
  PlayerProgressPlan, FoundationDistributionPlan and SkillsDocumentationPlan
  moved to `Documentation/History/` with all links updated.
- 2026-11-28: confirmed in Batch 1 (F4): the seven manifest validation issues come
  from test fixture modules picked up by `TypeCache.GetTypesDerivedFrom<IModule>()`
  in `ArchitectureProjectAnalyzer`.

- 2026-11-28: the hand-written map lives in `Documentation/`, not in the
  generated `Documentation/UnityArchitect/` tree, because the documentation
  exporter's `--check` rejects unexpected files there.
- 2026-11-28: the [Application Flow](../../Documentation/ApplicationFlow.md)
  standard is the acceptance reference for Batch 2 (GameFlow) and the startup
  path; gap items N1–N5 live in the Startup Hardening Plan.
- 2026-11-28: the Foundation verification campaign
  ([checkpoint](foundation-module-verification-checkpoint.md)) is deferred, not
  merged into this campaign. Its open gates stay open.

## Hypotheses

Candidates noticed during orientation; each needs review in its batch before it
becomes a finding.

- Game ApplicationShell exposes about 983 public APIs, more than any reusable
  module; some types may not need to be public (Batch 8). Validation: query the
  API inventory and actual cross-assembly consumers.
- Advertising has the largest reusable API surface (about 736 APIs) (Batch 7).
  Validation: compare consumers with the public surface.

## Deferred

- Exporter generation of the architecture map from the manifest (approved
  separately later, not part of this checkpoint's scope).
