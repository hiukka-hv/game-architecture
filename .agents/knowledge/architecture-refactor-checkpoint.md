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
| 3 | Platforms.Unity foundation (Bootstrap, Automation, EditorUi) | pending |
| 4 | Runtime infrastructure modules: Logging, Threading, Time, Scheduling, Lifecycle, Events, Diagnostics | pending |
| 5 | Data and content modules: Resource, Pooling, Save, PlayerProgress, RemoteConfig, Localization | pending |
| 6 | Presentation modules: Presentation, MVP, UINavigation, Transition, Audio, Haptics, Quality, Input | pending |
| 7 | Application flow and services: Scene, Network, Privacy, Analytics, Advertising, IAP, Authentication, LocalNotifications, Optimization | pending |
| 8 | Game (`Assets/Game`), excluding gameplay test content (`Features/Gameplay`) | pending |

## Current position

- **First incomplete step:** Batch 3 (Platforms.Unity foundation and Editor
  tooling, including the GameFlow Editor authoring code) review, started only
  when the user asks.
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
