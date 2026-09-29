---
knowledgeType: checkpoint
topics: foundation verification, campaign 6a4, diagnostics, startup routing, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-29
evidence: consolidated Diagnostics host/composition/destruction gates plus startup recovery e1ea41b5e7154fa9807da2cbbc629f87; remaining interaction and player gates below
freshness: source-bound
invalidatedBy: changed source, newer Unity evidence, campaign advancement, or an approved scope change
---

# Foundation Module Verification Checkpoint

## When to use

Read this checkpoint when selecting or resuming Foundation module verification
work. Read the
[full campaign plan](foundation-module-verification-campaign-plan.md) only when
changing campaign scope, order, obligations, or completion gates, or when its
detailed evidence history is required.

## Authority and freshness

This record identifies the last validated planning position; it is not
current-source, Editor, provider, or device evidence. Before mutation, inspect
the relevant current source, working-tree diff, configuration, and evidence
identity. Query the machine API snapshots through their owning tool rather than
copying historical counts or fingerprints from the full plan.

The full campaign plan remains canonical for campaign design. The
[coverage ledger](module-public-api-coverage-ledger.md) remains canonical for
verified module and API evidence. The
[readiness matrix](foundation-module-readiness-matrix.md) remains an adoption
and execution-readiness record, not behavioral proof.

## Current position

- **Consolidated Diagnostics slice verified:** approved scope
  `b9879dab082e1cad84d6caf66eb6039714acef8607ea5ac87df7c87bf8a6653c`.
  Application-owned shutdown/drain, log stop, confirmation invalidation,
  explicit Health/Pool scope, Fetch recovery and bounded error status are
  implemented. Existing startup fixture now owns isolated save config/directory
  and attempts Editor restoration even after cleanup failure. Local compilation
  passes. Current-source host/composition request
  `1bae18b534fd42879cedfe64c7ea3016` passed 57/57; actual destruction request
  `ac9281e49ff842cf99ed1ba65e64e00e` passed 1/1 with three scenarios. Compiler
  errors/warnings are zero and markers cleared. Startup request
  `5e6f89ab751e4bc0898063b313a14cbb` expired after EnterSplashGameFlowStep hit
  its 30-second timeout; no NUnit XML confirms startup/storage/restoration.
  Follow-up diagnosis found Splash retry continued through Menu. Isolated run
  `e157fbd4008a4d17b02e12f5427b0782` failed 0/1 at SetUp because the canceled
  run retained the fixture restoration marker; compiler diagnostics are zero.
  Recovery extension 1ea401042de0603ccb4cfeddec932cb1236d3cdbaa2eab8f484974b75cc30cb9
  is now implemented and verified: request e1ea41b5e7154fa9807da2cbbc629f87
  passed startup 1/1, including checked recovery, isolated Save setup, Menu,
  shutdown and teardown. Compiler zero diagnostics; markers cleared. This
  supersedes the startup/recovery blockers above. No production timeout change.
  The bounded implementation phase can be committed. Next remaining gates are
  real mobile interaction, Release-player exclusion, AOT and measured performance;
  do not rerun the closed helper/startup gates unchanged or mark the whole module
  complete. Earlier cold Splash Thread Wait cause remains unverified.
  No production save/config/scene asset edits are in this slice.

- **September 29 code/test slice verified:** controls fault containment scope
  `16b234f20334ed5ad901a1e9dc2b84f3947b3a62ae3125ae42cdee9778c2db06`.
  Host and existing fixture compile; one focused Edit Mode host run
  `a2471fffec834cc092ecc77cca5336e6` passed 46/46 with zero compiler diagnostics
  and cleared markers. No new files, scene/config changes or Play Mode requested.
  Next: production picker failure/GUI restoration and touch workflow checks,
  actual Release-player exclusion, running shared-service and device performance
  evidence. Do not label the whole Diagnostics module complete or add more
  helper tests as a substitute for these remaining host-specific gates.
  Earlier pending/blocker paragraphs below are historical unless explicitly
  reopened by current evidence. Do not rerun closed composition/destruction
  gates unchanged.

- **Phase:** Foundation Phase 1A module verification.
- **Last complete local gate:** Campaign 6A4, stable Runtime Debug workflow
  groups with backward-compatible providers and responsive group navigation.
- **First incomplete slice:** reconcile the remaining Diagnostics public API,
  control/async semantics, release gating, and real-application integration.
  **Latest composition gate complete:** request
  9a1cb4a52b8642c0b3f11f539db1c0dd passed 9/9, zero compiler diagnostics,
  markers cleared. Approved Pooling cleanup now uses immediate destruction for
  its owned root in Edit Mode, retaining deferred destruction in Play Mode.
  Regression verifies owned-root removal, application-host survival and repeated
  disposal. Diagnostics enabled/disabled/validation-only wiring passes in the
  real Bootstrap preview composition. Earlier blockers below are historical.
  Next: reconcile remaining control/log API evidence and retain actual Release
  player, running shared-service, mobile usability and performance gates. Do not
  rerun the closed composition/host gates unchanged.
  **Current blocker:** composition gating fixture run
  627f7b419bdf4d7b9498acc1af51f305 passed 4/9. The three new cases' duplicate
  shared-provider test registration is removed (Unity rerun pending). Two
  existing cases expose UnityGameObjectPoolService.DestroyPoolRoot calling
  Destroy during Edit Mode composition disposal. This is a real Editor
  validation-path defect, not synthetic test logging. Seek exact Pooling fix
  approval before mutation; do not commit the current integration slice as done.
  **Current result:** isolated actual host-destruction gate passed in request
  c898aa77474a4d47931e5cbf063eee99: one NUnit case, three Play Mode scenarios,
  zero compiler diagnostics, no teardown failures and bridge markers cleared.
  Both explicit shutdown logic and actual destruction are now locally verified.
  This tests/documentation slice is complete; next inspect remaining Diagnostics
  release-gating and application-integration gaps. Historical active/pending/
  failure entries below are superseded for this isolated fixture only. Do not
  rerun either closed gate unchanged or claim whole-module/device completion.
  **Active slice:** isolated Play Mode host-destruction fixture authored under
  scope 128802c9cc06e2df7412a411a3dec41e2ef771ccc264b050af9f51f9f616d391.
  Run only its one authorized normal Test Runner group after local compilation.
  Dirty/untitled scenes must block setup; no production assets are saved and
  original scene/start-scene state must be restored. Execution remains pending.
  First run 46b67a509c7a410c8242a3aaab7a42f3 failed before Play Mode because
  the guard rejected Test Runner's own unsaved staging scene. Compiler zero
  errors/warnings; markers cleared. Next reconcile fixture isolation with the
  installed runner's scene ownership (see Diagnostics boundaries), not save the
  user's scenes or retry unchanged. The new fixture is not complete/committable.
  Runner-aware setup was implemented; run 4977d9c129b544b9b46f3cab350f63e4
  then exposed a 3D default-root assumption against the project's 2D setting.
  Latest source corrects that guard using EditorSettings.defaultBehaviorMode.
  Compile and a newly authorized focused run must validate this latest source;
  both prior attempts stopped before Play Mode. No production code changed.
  Latest run f13654686d7846ab8a2bd2c1f9f56127 reached Play Mode but failed
  at the first destruction assertion after a single yield (no teardown failure,
  compiler zero diagnostics, markers cleared). Fixture now waits for the actual
  destruction condition with a five-second deadline; Unity execution of that
  correction is pending. Do not close the lifecycle gate or commit it yet.
  **Latest gate:** corrected Edit Mode shutdown-contract fixture passed 39/39
  in request 21ef97cb854647b680ebf1a1c6d03587, zero compiler errors/warnings.
  The approved tests/documentation slice is ready for its completion commit;
  no runtime fix was needed. Historical pending/failure entries below are
  superseded by this gate only for explicitly invoked shutdown logic. Next:
  actual Play Mode destruction delivery and remaining release/integration
  boundaries, separately authorized. Do not rerun the closed Edit Mode gate
  unchanged or call the entire Diagnostics module complete.
  The approved September 28 host-lifecycle tests/documentation slice adds nine
  cases and compiles with zero errors/warnings; Unity execution remains pending.
  Runtime and config assets are unchanged. The fixture now requires normal
  Edit Mode Unity Test Runner (five coroutine cases; ContextFree opt-in removed).
  Next is bounded execution when authorized, not another Data migration or an
  unchanged retry of the old request. Editor flag checks do not close Release
  player gating. See Diagnostics boundaries for the exact scope and limitations.
  The single authorized lifecycle run 8661820a8b2e4c2f8d6644e3ddcc85d0
  returned pending after 180 seconds; its active state had zero discovered tests
  and remained at the compilation/reload boundary. First reconcile that exact
  request's terminal result and source identity; do not submit a duplicate or
  restart the Editor. This slice is not yet ready for its completion commit.
  On the subsequent user-authorized retry, the old request was confirmed terminal
  timeout and clear of markers. New request 6135c247b51c47b38c18bec01aa28066
  returned pending/active after 180 seconds, same source, last observed at
  awaitingReload with zero discovered tests. Reconcile this newer token first.
  Latest user-authorized retry 6c291c8632dd47c285c53abcd189eea8 has now
  completed: 36/39 passed, three host-destruction cancellation assertions failed,
  compiler zero errors/warnings and markers cleared. Prior pending tokens are
  terminal timeouts. Next diagnose Edit Mode lifecycle/setup versus runtime
  callback behavior; do not repeat unchanged or commit this slice as complete.
  September 28 implements the approved unified Data scope
  `fa3e8cdaf292c676e2caec54f1df8681946833ed78011ea54f30f4711ddfd084`:
  capability/context/result contracts, generic Settings/results migration,
  owner-lifetime registration and on-demand stored preview. Final plain Game/tests
  compilation passed with zero diagnostics after the generated list updated.
  Request aa06ea1039734a75874d8bef65c23160 produced zero Unity compiler
  diagnostics and exact current-source NUnit results: Data 30/30, Rewards 19/19,
  Settings 5/5. The outer request failed its discovery check because runtime
  Game was incorrectly listed as a test assembly. Preserve the passing fixture
  evidence without promoting the failed outer gate. Corrected continuation
  06d49464e4e34f4799c9124d710c7a02 timed out awaiting reload with zero tests;
  its 45-second client option also bounded the whole request. No marker remains.
  Source is unchanged; the earlier 54-case XML is still valid fixture evidence.
  The next approved 180-second request 5b1d23c6a45e4e938ee9fbf2bf6f2dc0
  initially returned pending at awaitingReload. On continuation its terminal
  result was timeout, zero tests/diagnostics, and no request/active marker remained.
  The latest domain reload log reported 311348 ms, followed by refresh activity.
  Do not retry unchanged or enlarge timeout again; slow reload diagnosis is separate.
  The user subsequently reported the manual Data checklist working ("ok roi").
  The Data implementation slice is accepted for integration, supported by
  54 passing source-matched assertions plus user-reported workflow acceptance.
  Host/device details were not supplied; device performance, broad persistence
  coverage and full Diagnostics module completion are not claimed. Retain the
  clean outer automation gate/slow reload as separate open engineering issues.
  September 25 now implements the approved runtime-first Data vertical slice:
  generic mission reward DTO drafts, Apply versus Apply & Save, runtime access
  independent of storage preview failures, and active result-popup refresh.
  Save module APIs, schema, FPS, Scene and Close are unchanged by this slice.
  Game/tests compile cleanly; request 87ade3e01d334fac8b16e41aafe492d4 passed
  46/46 focused cases with zero compiler errors/warnings (source identity in
  Diagnostics boundaries). Physical interaction and real-file persistence
  remain pending. Settings/results were transitional field adapters at that gate.
  The subsequent popup activation-flag fix compiles; final-source request
  9d89e1f22be54f528b0c5ac04e49ae97 timed out with zero executed tests.
  Its terminal result was reconciled on September 28; it is no longer active.
  Final-source tests and manual workflow remain open before phase completion.
  Historical request 0a85e4c4a2644bc28562a3400f16376d expired before execution;
  it is not pending and not a passing 37-case gate. Manifest refresh remains
  unresolved. Do not restart Unity or resubmit the unchanged historical request.
  User-reported phone UI and Data selection failures reopened acceptance. The
  approved phone correction is implemented and locally compiled; the next
  manual gate is select/read/edit owned data and use FPS/error navigation on
  the actual phone. Keep unknown data schemas explicitly read-only. See the
  correction section in Diagnostics boundaries; historical gates below do not
  establish interaction success for the changed host.
  The approved Data/Logs and simplified Dev/QA source slice now passes its
  automated gate: after user-owned Editor recovery, Unity request
  `5e62e018f1c54d3a8309ec8e1dd51c0f` passed 27/27 focused cases with zero
  compiler errors/warnings at source hash
  `56943e86163dcf4359affb8d4bcb0ebb1b6e282d846e31ab931132187cfc8ac2`.
  Fresh architecture Doctor passed 9/9 and evaluation 6/6. See
  [Diagnostics boundaries](runtime-diagnostics-boundaries.md) for the narrower
  evidence and outstanding user/device workflows; do not equate this source
  gate with complete runtime Diagnostics verification.
- **Current recorded evidence:** NUnit contract request
  `4b378ed0c3cf4abeb62fa3716e3e708e` passed 13/13 focused Diagnostics
  grouping, compatibility, invalid-input, navigation-state,
  responsive-layout, lifecycle, and provider-failure cases at source hash
  `17ebdb22e2fceab92b4530f8144ce01cbbde5e43f202abe0421e2aa209e6253a`.
  Unity reported zero compiler errors or warnings. The refreshed architecture
  manifest hash is
  `54bc7d54316dbfc8172fca81674492f133b541c78de55f37f771f57894547765`;
  Architecture Doctor passed 9/9 checks and evaluation passed 6/6 scenarios.
- **Next campaign boundary:** Campaign 6 owns Diagnostics and complete
  application integration while store/provider, notification, physical-input,
  visual, performance, and target-device checkpoints remain deferred.
- **Temporary priority:** continue Diagnostics without reopening gameplay,
  which remains excluded because its implementation will be replaced. Keep
  mobile interaction, visual, allocation, performance, and target-device
  claims pending until their own evidence exists.

Application UI remains the visual host for Analytics consent. Analytics owns
its optional decision requirement and presentation. Advertising CMP, tracking
authorization, age or parental policy, account-data rights, IAP policy, and
notification permission remain independently optional capabilities owned by
their respective modules or Game composition.

## Completed local gates

- Campaign 0A inventory, 0B1 evidence-candidate mapping, 0B2A readiness matrix,
  and 0B2B first-blocker design.
- Campaign 1 Settings and UI foundation, all four slices.
- Campaign 2 gameplay entry and scene handoff, both slices.
- Campaign 3 gameplay runtime loop.
- Campaign 4 Network, RemoteConfig, Analytics, and Game-owned integration.
- Campaign 5A1 Privacy-to-Analytics composition.
- Campaign 5A2 Analytics-owned consent presentation.
- Campaign 5B1 Advertising contract fixture batch.
- Campaign 5B2 rewarded-game Advertising consumer.
- Campaign 5C1 IAP contract and DI-aware composition.
- Campaign 5C2 Game-owned IAP fulfillment and restart recovery through Save.
- Campaign 5C3 real IAP composition, startup, and Shop/Restore presentation.
- Campaign 5D1 LocalNotifications immediate scheduling, restart-safe group
  cancellation, and ownership save-failure cleanup.
- Campaign 5D2 Game-owned notification permission action, daily engagement
  reminder, Settings presentation, and exact registry-backed ownership.
- Campaign 6A1 Diagnostics provider validation, deterministic registry order,
  lazy page creation, cached failure containment, and host lifetime cleanup.
- Campaign 6A2 explicit application/shared service ownership, no cross-scope
  fallback, and scope-specific missing-service failures.
- Campaign 6A3 phone-first Runtime Debug navigation, lazy vertical page picker,
  compact tools layout, picker-first dismissal, and deterministic geometry.
- Campaign 6A4 stable Overview/Modules/Data/Logs grouping,
  backward-compatible provider extension, group-local navigation, disabled
  empty destinations, and responsive group geometry.

These completion statements preserve the local gates recorded in the full
plan. Their provider, physical-input, visual, allocation, performance, and
target-device exclusions remain deferred where recorded; local completion does
not silently promote those boundaries.

## Next safe action

1. Reconcile the remaining Diagnostics public surface and verify control,
   async/cancellation, release-gating, logging, and real-service behavior
   through its owning application integration.
2. Preserve the validated asynchronous import/reload repair and explicit
   contract runner. For Enter/Exit Play Mode, accept only a fresh exact NUnit
   result correlated to the current source when the callback terminal is lost.
3. Continue Campaign 6 full-application integration, reusing the closed
   Diagnostics service-scope and local mobile-shell slices without reopening
   their ownership.
4. Keep store/provider, notification platform, physical-input, visual,
   performance, and target-device behavior explicitly deferred until their
   separately authorized checkpoints.
5. Keep IAP fulfillment exclusively in the processor; Shop callbacks remain
   presentation-only.

The detailed request identities, package A/B test, prebuild probe, correlated
Editor message, and failure classification remain in the full plan and the
[Automation incident history](unity-filesystem-automation-incident-history.md).

## Remaining sequence

1. Complete Campaign 6 Diagnostics and full application integration.
2. Run Phase 1C final reference-application and device gates.
3. Close retained provider, store, notification, physical-input, visual,
   allocation, performance, and target-device checkpoints where required.

## Maintenance

- Advance only to the first incomplete slice.
- Record validated progress; implementation or compilation alone does not
  complete a behavioral gate.
- Preserve deferred provider and device work explicitly.
- Do not duplicate detailed evidence from the full plan or API ledger here.
- Do not archive or clear this checkpoint until every campaign finishes and the
  user confirms the complete plan is done.
