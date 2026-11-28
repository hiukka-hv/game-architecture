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
| 5 | Data and content modules: Resource, Pooling, Save, PlayerProgress, RemoteConfig, Localization | review delivered 2026-11-28, awaiting change approval |
| 6 | Presentation modules: Presentation, MVP, UINavigation, Transition, Audio, Haptics, Quality, Input | pending |
| 7 | Application flow and services: Scene, Network, Privacy, Analytics, Advertising, IAP, Authentication, LocalNotifications, Optimization | pending |
| 8 | Game (`Assets/Game`), excluding gameplay test content (`Features/Gameplay`) | pending |

## Current position

- **First incomplete step:** Batch 5 change approval. Batches 3 and 4 are
  verified but not yet committed. Review read Resource, Pooling, Save and
  Localization runtime, RemoteConfig behavior and timeouts, and PlayerProgress
  for blocking waits, HTTP timeouts and polling; Editor tooling was not read.
  Baseline: 433/433 Edit Mode tests.
- **Batch 5 findings:** P1 Pooling keeps idle instances on `LowMemory` although
  `ClearInactiveAsync` exists (I1 criterion). R1 Resource owns no cache; the
  I1 criterion needs a decision (unload unused assets on `LowMemory`, or
  document that handle owners release). C1 the cloud-save HTTP transport polls
  through the main-thread dispatcher every 10 ms (Game config and default),
  allocating per poll during uploads. L1 Localization has no direct contract
  tests. Positive: Save writes off the main thread with temp-and-replace,
  recovery and checksums; Remote Config fetch timeout 4 s under a 5 s step;
  no blocking waits; Localization data is small (5 locales x 146 keys).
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
