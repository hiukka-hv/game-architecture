# Project Review

## Reading boundary — reconciled 2026-10-14

This is a dated review and repair record, not a current whole-project pass.
The October 5 summary and original findings below retain their original scope.
Read each finding's later repair evidence before treating its original symptom
as an active defect. In particular, R5A added source CI wiring; R5 remains open
for hosted execution and required-check evidence, not for an absent workflow.
R6 tracks incomplete API evidence reconciliation, not proof that every pending
module is broken.

Current work keeps this repository as Foundation source and retains the reference
game and regression tests. Production games use exported packages; cleanup does
not close player-build, provider, interaction or device gates. Use the
[Foundation checkpoint](../../.agents/knowledge/foundation-module-verification-checkpoint.md),
[API ledger](../../.agents/knowledge/module-public-api-coverage-ledger.md),
[PlayerProgress reading guide](PlayerProgressPlan.md) and
[distribution plan](FoundationDistributionPlan.md) for their separate evidence.
This reconciliation adds no Unity/runtime proof and does not update the original
review baseline or reopen repaired defects without contrary current evidence.

## Recorded review summary

Updated: 2026-10-05. Baseline: 2026-10-04. Scope: project-owned Foundation, modules, providers, Game,
Editor/configuration boundaries, package inputs and engineering enforcement.
Status: structural baseline and bounded source/design review across all 31
modules and cross-module owners completed. Repair wave 1 closes the bounded
R9-R11 domain lifecycle defects with current-source tests. The approved R1 follow-up
closes source/profile coverage and conditional-assembly enforcement for this project.
R7 now closes the bounded local/cloud capacity mismatch with configurable budgets and
whole-checkpoint regression evidence. R3 closes the bounded Game cloud diagnostics gap.
R4 closes the bounded platform metadata/authoring duplication with a custom-cloud
consumer and native Manager control evidence. R8 now closes the bounded Unity cloud
exchange-registration gap with isolated composition and native Inspector evidence.
R12 timing/retry findings are locally verified through slices A-D. R2 now follows the
user-approved optional-verification policy; its bounded local Unity verification passed.
R5-R6 remain open.
Full player-build, provider and device verification is not complete.

This review and its repair waves do not change the Foundation campaign or promote
any API ledger status. The initial review was read-only; the separately approved
repair waves below change domain lifecycle and PlayerProgress capacity code, configuration
surfaces, localized messages, cloud workflow diagnostics, platform catalogs and tests.
Package inputs, production player data, scenes and prefabs remain outside these repairs.
Third-party implementation internals are outside the owned-code review; their
integration and dependency boundaries remain in scope.

## Initial review baseline and evidence boundary

- HEAD: `eb0f6c32760997e99bb23a9640c895ed8d4b846d` with pre-existing working changes in AGENTS, package inputs
  and project settings. The working tree, not HEAD alone, was inspected.
- Source identity:
  `33acd7063a4f281ad6c7c58f04c9f3a14bcf0e38c6857cd87c14a747567d5d54`
  over owned C#/assembly/meta files, governing
  rules, package inputs, Unity version, architecture profile and API ledger.
- 1,218 owned C# files: Foundation 104, Modules 756, Providers 3, Game 355.
- 133 owned assembly definitions; 31 module directories.
- Fresh filesystem graph scan found no assembly cycle or forbidden reference
  matching the examined Core/domain/reusable-to-Game rules. A source scan found
  no Unity/Game using directives in Runtime/Domain. These checks are structural,
  not a semantic feature-ownership proof or a compiler run.
- No missing metadata in owned Asset roots; no duplicate GUIDs in Assets.
- Architecture Doctor reports stale exported evidence. Direct source comparison
  finds nine owned assemblies absent from the architecture profile (R1).
- API ledger summary: 32 entries, including 16 Inventory Pending, 13 Evidence
  Mapping, 2 Runtime Verified and 1 Integration Complete / Device Pending.
  These are recorded statuses, not fresh verification performed by this review.
- No new Unity import, C# compilation, Unity test run, provider call, player build or
  device measurement was performed. Prior passing tests retain only their
  original source/host scope. Test-file counts below do not prove API coverage.

## Findings and readiness gaps

### R1 — Architecture enforcement omits nine current assemblies

Current status (2026-10-05): **repaired and verified for the current project**.
The profile maps all 133 owned source assemblies. Architecture Doctor now inventories
source declarations under `Assets` and `Packages`, including conditional assemblies,
resolves name/GUID references and checks declared plus compiled dependency edges.
The existing fresh schema-4 export contains 130 compiled assemblies; Doctor reports
these counts separately and names the three declared-but-uncompiled AdMob assemblies.
All 9 Doctor checks pass, and an injected Core-to-Game edge is rejected.

The first wave initially exposed a compiled-only coverage error because
`CollectAssemblies` in `ArchitectureProjectAnalyzer.cs` reads
`CompilationPipeline.GetAssemblies()`. The separately approved follow-up corrects
Doctor's inventory contract without changing the exporter, installing/enabling a
provider, or claiming that inactive assemblies compiled. Unknown profile entries,
removed source declarations, malformed/duplicate declarations, invalid GUID references,
missing internal references, forbidden edges and stale/missing manifests still fail.
The original review evidence and acceptance criteria follow; completion evidence is
recorded in the R1 follow-up section below.

Classification: confirmed tooling coverage gap. Priority: P2.
Evidence: `.agents/unity-architecture.json`, current owned `.asmdef` files and
`query_architecture.py doctor --compact`.

Profile entries missing at the initial review baseline:

- UnityArchitect.Systems.PlayerProgress
- UnityArchitect.Systems.PlayerProgress.Tests
- UnityArchitect.Platforms.Unity.PlayerProgress
- UnityArchitect.Systems.Authentication
- UnityArchitect.Platforms.Unity.Authentication
- UnityArchitect.Authentication.Tests
- UnityArchitect.Platforms.Unity.Advertising.AdMob
- UnityArchitect.Platforms.Unity.Advertising.AdMob.Tests
- UnityArchitect.Platforms.Unity.Advertising.AdMob.Editor

The stale manifest exposes only part of this drift. A green result based on old
exported assemblies cannot establish coverage of newer providers or modules.
Remediation: reconcile the profile with current source, validate dependency
ordering, then perform an explicitly authorized manifest export and recheck.
Acceptance: current source identity, no missing/stale layer entries and an
intentional forbidden-edge fixture rejected by enforcement.

### R2 — Optional server verification policy (corrected 2026-10-05)

The user explicitly requires server verification to remain optional on every host.
Without verification enabled, IAP must still load products, purchase and restore normally.
When enabled with a factory, verification must precede fulfillment; rejected, deferred,
failed or canceled verification must not grant an entitlement. Enabled verification
without a factory remains an actionable configuration error, not an implicit bypass.

The previous mandatory-verifier interpretation and R2A unavailable-player guard are
withdrawn. An absent optional verifier is not itself a project defect or build blocker.
Backend implementation and real store verification remain separate opt-in integration
work. The attempted R2A Unity run stalled in an existing cancellation test and also
found an obsolete one-product Catalog assertion. Recovery below now verifies the
current optional-verification source with 82/82 focused Edit Mode tests; real
store/device workflows remain outside this local evidence.

### R3 — Cloud failures lose their diagnostic cause

Current status (2026-10-05): **repaired and verified for the bounded Game workflow**.
See the R3 repair section below for current behavior, tests and provider evidence limits.
The original finding below describes the pre-repair source.

Classification: confirmed observability gap. Priority: P2.
Evidence: `Assets/Game/Runtime/Persistent/PlayerProgress/GamePlayerCloudProgressService.cs:398`.

ExecuteAsync catches every exception and emits a generic UI state without
retaining or reporting the exception. Local I/O, authentication, provider and
invalid-state failures become indistinguishable to diagnostics. This review does
not establish that this caused a particular player-data mismatch.
Remediation: preserve a bounded structured error with operation/category and
sanitized context; keep player messaging separate; distinguish cancellation when
applicable. Do not log tokens or complete player payloads.
Acceptance: injected local-write, auth and cloud failures have distinguishable
support diagnostics while still preserving the existing safe recovery states.

### R4 — Platform selection has multiple manually synchronized definitions

Status: repaired within the R4 scope below (2026-10-05). The following is the original
pre-repair diagnosis; its line numbers describe that source, not the current implementation.

Classification: confirmed extensibility gap. Priority: P2.
Evidence:

- `Assets/Game/Editor/Identity/PlayerProgressCloudConfigEditor.cs:12` owns six
  checkbox IDs and a matching fixed capability array.
- `Assets/Game/Runtime/Persistent/Identity/GameLoginProviderSelection.cs:73`
  separately maps runtime platforms, including WebGL.
- `Assets/Game/Runtime/Persistent/Identity/UnityPlayerAccountsLoginConfig.cs:14`
  separately declares this provider's supported hosts.

Provider support may legitimately be a subset of known platforms. The issue is
that shared platform identity/display metadata and Editor discovery require
manual edits in multiple places. Advanced ID entry alone does not implement a
new runtime platform or provider capability.
Remediation: share authoritative platform descriptors while retaining per-provider
capability decisions and cloud-owned enablement. Avoid forcing every provider to
support every platform.
Acceptance: add a supported platform descriptor/test adapter without editing the
Manager's checkbox list; unsupported combinations still fail validation.

### R5 — Repository-owned CI wiring is not visible

Classification: enforcement evidence gap. Priority: P2.
Filesystem search found no checked-in GitHub Actions, GitLab, Azure pipeline or
Jenkins workflow. Existing validators, tests and build callbacks are useful local
mechanisms but do not demonstrate mandatory checks on changes. External CI may
exist; its configuration and results were not inspected.
Remediation: identify the intended CI host and connect fast architecture, metadata,
compilation and focused tests, plus slower platform/release gates. Do not introduce
credentials or assume a hosting provider during this review.
Acceptance: a deliberate invalid change fails the required pipeline, and a clean
checkout can reproduce the documented build inputs.

### R6 — Whole-project API readiness remains unreconciled

Classification: known evidence gap, not a blanket claim that modules are broken.
Priority: P2, prioritized by the consumer risk of each module.
Evidence: bounded API ledger summary and its existing source-bound records.
Remediation: map each supported workflow to its current public/protected contract,
configuration, owning implementation, consumer and required failure/lifecycle
proof. Reuse current evidence; add only missing meaningful cases.
Acceptance: a module completion claim has no unmapped required contract or hidden
external gate. Provider/device pending states remain explicit.

### R7 — Local and cloud capacity contracts disagree

Status: repaired within the R7 scope below (2026-10-05). The following is the original
pre-repair diagnosis; its line numbers describe that source, not the current implementation.

Classification: confirmed data-portability and backend-extension gap. Priority: P2;
resolve before promising cloud backup for the full configured local capacity.

Evidence:

- `Assets/Game/Runtime/Persistent/PlayerProgress/PlayerProgressInstaller.cs:26`
  gives the local catalog a 1 MiB payload budget.
- `Assets/Game/Runtime/Persistent/Identity/UnityPlayerProgressCloudConfig.cs:72`
  also supplies a 1 MiB decoded budget to the Unity cloud session.
- `Assets/UnityArchitect/Modules/PlayerProgress/Runtime/Unity/UnityCloudSaveEnvelopeCodec.cs:46`
  additionally rejects aggregate decoded payload above 128 KiB. Lines 89–94
  bound the JSON and escaped transport representation at 128 KiB too.
- `Assets/UnityArchitect/Modules/PlayerProgress/Runtime/Domain/PlayerProgressPendingUpload.cs:13`
  imposes a separate 128 KiB envelope ceiling in the backend-neutral domain;
  CopyEnvelope enforces it at line 83.

A valid local snapshot with 129 KiB of section payload is below the local limit
but fails cloud encoding. Base64, metadata and JSON escaping can reject smaller
raw payloads too. This establishes a save-to-cloud failure path, not corruption
or deletion of the existing local checkpoint. R3 makes diagnosis harder by losing
the reason. No real provider call is required to reach this project-owned guard.

The domain ceiling also prevents a custom backend from independently selecting a
larger supported envelope. The actual vendor service limit was not assessed here;
these findings concern the limits imposed by this repository.

Remediation: define decoded checkpoint and encoded transport budgets under explicit
owners; expose backend capabilities and validate their composition. Keep bounded
parsing and memory safety. Return a specific capacity failure before upload while
preserving local progress. Do not blindly remove limits or merely raise one number.

Acceptance: test the local-to-encode-to-pending-upload path with a 129 KiB payload,
near-boundary JSON/base64/Unicode overhead, maximum section counts and a substitute
backend with a different envelope budget. Valid local data must either be supported
by the selected cloud or receive an explicit, actionable capacity result. Existing
codec boundary tests are useful but do not prove this composed capacity contract.

### R8 — Unity cloud login exchanges are closed to composition

Status: bounded composition repair verified on 2026-10-05; see the R8 repair below.
The following describes the original finding.
Classification: confirmed extensibility gap. Priority: P2.
Evidence: `Assets/Game/Runtime/Persistent/Identity/UnityPlayerProgressCloudConfig.cs:15`.

The sealed Unity cloud configuration owns a private static exchange dictionary
containing only `unity.player.accounts`. SupportsLogin and CreateRuntime both use
that dictionary. Adding a PlayerLoginProviderConfig for another supported login
cannot register its exchange into this cloud through configuration or an extension
contract; the existing Unity cloud class must be edited.

The lower Unity authentication runtime already accepts an adapter factory, and the
cloud base type and Editor can discover another cloud implementation. Those seams
do not solve adding a login to the existing Unity cloud. A stable provider ID is
valid; the closed registration of changing provider policy is the issue.

Remediation: let the selected cloud own explicit validated exchange registrations
or factories. Keep the reusable login's credential acquisition separate from the
cloud-specific credential exchange. Do not add speculative SDK providers now.
Acceptance: compose a fixture login and exchange into Unity cloud without changing
that cloud's implementation or Editor. Reuse that login with a second fixture cloud;
reject duplicate IDs, unsupported hosts and mismatched credential kinds before SDK
mutation. Preserve existing serialized configuration through a compatible default.

### R9 — Advertising router construction can retain subscriptions after failure

Wave 1 status (2026-10-05): **repaired and verified at the domain contract boundary**.
All routes, placement ownership and initial snapshots are prepared before event
subscription. Every attempted add is recorded before invoking provider code and
rolled back in reverse order on failure, without disposing borrowed gateways.
Synchronous subscription callbacks see complete route state. Original construction
failures survive; rollback failures are included in `AggregateException`. The new
`AdvertisingGatewayRouterTests` fixture passes 30/30 Unity Edit Mode cases, including
construction and disposal cases shared with R11. The analysis below describes the
original failing source, not the repaired implementation.

Classification: confirmed source-level lifecycle defect. Priority: P2.
Evidence:
`Assets/UnityArchitect/Modules/Advertising/Runtime/Domain/AdvertisingGatewayRouter.cs:100`.

The constructor validates one route and subscribes its five gateway events at
lines 143–147 before validating the next route. A valid first route followed by a
null route, duplicate gateway or duplicate placement throws after those first
subscriptions are attached. No rollback runs, and the caller never receives the
router instance to dispose. A longer-lived gateway can retain the failed router.

Remediation: preflight the complete route collection before acquiring subscriptions;
roll back any acquisition that can still fail. Do not dispose borrowed gateways
merely because input validation failed. The two-phase validation/subscription order
in CompositePrivacyConsentProvider is a useful existing pattern.
Acceptance: inject each invalid second-route case and an event-accessor failure;
all subscription counts return to their original values and no partially built
router responds to callbacks. At the initial review baseline, the located router
test covered successful extension lookup only; wave 1 now adds the failure evidence above.

### R10 — Analytics construction has the same partial-subscription failure

Wave 1 status (2026-10-05): **repaired and verified at the domain contract boundary**.
Initial user properties are validated before callbacks are acquired, and the initial
snapshot exists before subscription. Failed construction unwinds attempted adds and
releases its lifetime/semaphore resources while retaining the composition-owned
provider. Source cleanup continues after unsubscribe errors during ordinary disposal
as well. `AnalyticsServiceConstructionTests` passes 22/22 Unity cases; the existing
contract/service/lifecycle fixtures also pass. The analysis below is baseline evidence.

Classification: confirmed source-level lifecycle defect. Priority: P2.
Evidence:

- `Assets/UnityArchitect/Modules/Analytics/Runtime/Domain/AnalyticsService.cs:93`
  attaches the flush trigger before loading initial user properties at line 96.
- `Assets/UnityArchitect/Modules/Analytics/Runtime/Domain/AnalyticsService.UserProperties.cs:93`
  reads the supplied source and validates each property through the provider.

If the source getter or property validation throws, construction exits without
unsubscribing the trigger or releasing the newly created lifetime resources. The
retained callback can later access a service whose initial snapshot was never set.
A custom provider or source is an intended extension point, so its failure is a
supported integration concern rather than an impossible branch.

Remediation: validate/snapshot initial input before attaching callbacks and provide
rollback for acquired resources/subscriptions. Keep constructor ownership explicit.
Acceptance: use a counting flush trigger with a throwing source and with a
provider-rejected property; creation fails without retained callbacks or live owned
resources. Existing tests for invalid runtime properties and ordinary Dispose do
not establish constructor rollback by themselves; wave 1 adds the dedicated evidence above.

### R11 — One advertising provider's disposal failure skips later providers

Wave 1 status (2026-10-05): **repaired and verified at the domain contract boundary**.
Disposal stops the router once, attempts every recorded unsubscribe and every gateway
Dispose, then reports all failures together. Repeated disposal does not repeat releases.
Fault-injection covers unsubscribe and first-provider Dispose failures separately and
together. `IAdvertisingGateway` has no pending-native-cleanup contract: an accessor or
provider that refuses to release ownership still reports a terminal cleanup error; the
router cannot guarantee that provider's internal cleanup. Actual SDK teardown remains
unverified. The analysis below describes the original source.

Classification: confirmed source-level cleanup defect. Priority: P2.
Evidence:
`Assets/UnityArchitect/Modules/Advertising/Runtime/Domain/AdvertisingGatewayRouter.cs:324`.

Dispose marks the router disposed, then iterates routes, detaching events and
calling gateway.Dispose at line 349 without isolating failures. If the first
gateway throws, later gateways remain subscribed and undisposed. A second call
returns immediately because the router is already marked disposed. This violates
best-effort cleanup when multiple replaceable providers are composed.

Remediation: attempt cleanup for every acquired route and aggregate failures;
retain retryable ownership if a provider explicitly reports pending cleanup.
Acceptance: a throwing first gateway does not prevent later event detachment and
disposal; repeated disposal does not double-release successful owners. Distinguish
terminal cleanup errors from unfinished native ownership. No SDK failure or actual
native leak was observed during this read-only review.

### R12 — Operational timing and retry policy (locally verified)

Status: R12A account timing/observation, R12B local save debounce, R12C mission
commit retries and R12D Unity cloud HTTP timing are locally verified below.
Provider/device performance and live-service behavior remain unverified.
The original evidence below is retained as the review baseline.

Classification: confirmed hard-code/design-rule gap; not proof that the current
numeric defaults are wrong. Priority: P2, after data/lifecycle defects.

Evidence:

- `Assets/Game/Runtime/Persistent/Identity/GamePlayerAccountService.cs:213` and
  line 266 repeat a two-minute restore/sign-in timeout.
- `Assets/Game/Runtime/Settings/Presentation/AccountSettingsPresenter.cs:101`
  polls state every 1,000 ms; the comment explicitly notes absent state events for
  SDK expiry and late cleanup.
- `Assets/Game/Runtime/Persistent/Settings/GameSettingsPersistence.cs:18`
  fixes local settings save debounce at 500 ms.
- `Assets/Game/Features/Gameplay/Runtime/Mission/MissionResultRepository.cs:29`
  and `Mission/Rewards/MissionRewardRepository.cs:45` each fix stale-draft retries
  at eight attempts.

These values control product behavior or recovery policy but are neither supplied
by composition nor covered by a shared policy owner. Naming them as constants
would not make them configurable. The account UI also has to infer state changes
through polling, leaving each future consumer to repeat that observation logic.

Remediation: introduce small validated options/policies at the owning boundaries,
preserving existing defaults. Prefer an owned state-change notification contract
for session expiry/cleanup; if polling remains necessary, give it a documented
owner and configurable cadence. Keep local debounce separate from cloud auto-save.
Do not create a global settings bag or reuse network retry for non-network commits.
Acceptance: change each policy through composition, test invalid values and bounded
retry termination, and verify sign-in cancellation/expiry updates the UI without
letting an old account callback refresh a new account's state.

## Required review dimensions

Use these dimensions together with AGENTS, ARCHITECTURE and the existing public
API verification standard; they do not replace their ownership rules.

1. Architecture and ownership: dependency direction, cycles, state/resource owner,
   composition, duplicate authorities and feature-internal access.
2. API and extension: supported workflows, non-speculative completeness, optional
   capabilities, Configure/Add/Replace/Decorate semantics and substitute consumers.
3. Data integrity: whole checkpoints, schema migration, account isolation, crash
   recovery, conflict handling, backup/restore and failures before/after commit.
4. Lifecycle and concurrency: repeated initialize/shutdown, cancellation, timeouts,
   late callbacks, account/scene changes, retry safety and resource release.
5. Trust and release: client/server authority, paid entitlement proof, credentials,
   sanitized diagnostics, simulation exclusion and provider-mode validation.
6. Reproducible build and dependencies: Unity/package inputs, local package
   availability, lockfile use, platform plugins, IL2CPP/AOT and stripping evidence.
   UniTask currently has a commit in the lockfile but no explicit manifest ref;
   this is a review item on dependency refresh, not proof that the current locked
   checkout is unreproducible. Referenced local Firebase archives are present.
7. Editor and runtime presentation: serialized editing, Undo, no passive mutation,
   Play Mode locks, narrow layouts, native caret/input and device-safe interaction.
8. Performance and capacity: target-device budgets, allocation, large saves/lists,
   slow network/storage, peak memory and lifecycle leaks. Compilation is not proof.
9. Tests and enforcement: exact source/host evidence, actual consumer workflows,
   meaningful fault tests, CI protection and temporary-fixture cleanup.
10. Adoption and maintainability: minimum setup, provider ownership, package
    boundaries, required docs and small compatible changes with rollback strategy.

## Review coverage and evidence depth

The review covered all 31 module ownership boundaries, plus Foundation, Game,
Editor and Tools. It inspected contracts, configuration/registration paths and
selected implementation/failure paths, then followed cross-module consumers for
data, identity, routing, provider lifetime and presentation. Broad source scans
were used for candidate discovery, not as a substitute for reading those paths.

This is a bounded architecture/source review, not a line-by-line proof of all
1,218 files or an execution of every public API. No module is silently omitted from
the matrix, and no row means "bug-free" or "all APIs verified." R6 remains the
completion boundary for full behavioral evidence. Test-file counts describe only
files in that module directory; Game tests can cover modules with a zero here.

| Module | C# / test files | Reviewed boundary and result | Remaining execution gate |
| --- | ---: | --- | --- |
| Advertising | 128 / 12 | Routes, format metadata, provider factories; R9, R11 | Fault cleanup; native SDKs |
| Analytics | 40 / 6 | Options, typed events/properties, consent lifecycle; R10 | Constructor faults; provider |
| Audio | 20 / 1 | Backend, play options, source pool and async SFX ownership | Playback/cancel/device mix |
| Authentication | 20 / 5 | Login/exchange/session/close ownership; R4, R8, R12 | Browser/SDK cancel and resume |
| Diagnostics | 7 / 0 | Explicit host permission, page registration, bounded logs | Device UI; release composition |
| Events | 35 / 4 | Typed signal subscription, ordering, reentrancy, reset | Current-source lifecycle tests |
| Haptics | 10 / 0 | Provider capability and configured rate limit | Supported device feedback |
| IAP | 45 / 8 | Catalog, verifier/processor, fulfillment and simulation; R2 | Paid proof/replay/store restore |
| Input | 25 / 3 | Source/maps, acquire/suspend handles and rollback | Device maps and focus lifecycle |
| Lifecycle | 4 / 0 | Owned dispatch, callback isolation and unsubscribe | Host enable/disable/destroy |
| LocalNotifications | 26 / 1 | Provider, owned IDs, persist-before-native | Permission, restart, OS delivery |
| Localization | 19 / 0 | Table validation, locale/fallback/format and events | Fonts, glyphs, live locale change |
| Logging | 12 / 4 | Immutable config snapshot, source scope, build warning | Release policy and redaction |
| MVP | 12 / 4 | Initialize/activate rollback and reverse cleanup | Actual screen lifecycle |
| Network | 20 / 2 | Monitor/options and explicit transient retry policy | Offline/slow transport/device |
| PlayerProgress | 41 / 4 | Registry, schema/checkpoint, cloud ownership; R3, R7 | Full data round-trip fault matrix |
| Pooling | 8 / 0 | Generic callbacks/ownership; Unity handles and shutdown | Pending creation/release faults |
| Presentation | 49 / 21 | UI scope rollback, interaction lease, configured list | Input/layout/frame measurements |
| PresentationLocalizationUGUI | 10 / 2 | Scope/text/font binding and locale refresh | Scope reparenting/font fallback |
| PresentationMVP | 2 / 1 | Explicit presenter participant ownership | Combined scope enter/exit faults |
| Privacy | 29 / 4 | Purpose catalog, provider coverage, preflight composition | Real consent UI and SDK effects |
| Quality | 11 / 0 | Configured presets, platform availability and rollback | Device quality/frame costs |
| RemoteConfig | 26 / 3 | Source factory, typed cache/apply, fetch options | Offline/cache/malformed provider |
| Resource | 22 / 3 | Loader contract, cancellation and handle transfer | Addressables release on host |
| Save | 22 / 1 | Storage/serializer seams, versioning and file recovery | I/O interruption/corruption |
| Scene | 35 / 6 | Registry, staged operations, pending cleanup and scopes | Actual load/activate/unload faults |
| Scheduling | 4 / 0 | Injected clock/options, callback budget, cancellation | Frame timing/pause/failure policy |
| Threading | 4 / 0 | Dispatcher budget, backpressure, owned queue lifecycle | Main-thread shutdown under load |
| Time | 5 / 0 | UTC/monotonic separation, pause ownership and restore | External time-scale interaction |
| Transition | 11 / 2 | Configured duration, serialized cover/reveal, rollback | Visual continuity and input block |
| UINavigation | 54 / 6 | Target leases, queues, screen rollback, shutdown drain | Real views/scene replacement |

Source anchors for this matrix are under `Assets/UnityArchitect/Modules/<Module>/`
unless a different root is shown. The anchors identify the reviewed boundary, not
an assertion that every line or branch in each file was verified.

- Data/identity: SaveService, VersionedSaveService, UnityFileSaveStorage,
  UnityJsonSaveSerializer, PlayerProgressRegistry, PlayerProgressDataDefinition,
  PlayerProgressSnapshotPreparer, PlayerProgressPendingUpload,
  IPlayerAuthenticationService, IPlayerLoginProvider and Unity cloud codec/session.
- Integrations: AdvertisingGatewayRouter, AdvertisingFormatDescriptor,
  UnityAdvertisingProviderFactoryAsset, MAX retry/disposal and AdMob load/disposal;
  AnalyticsService and its user-property partial, AnalyticsOptions,
  UnityAnalyticsProviderFactoryAsset; PrivacyConfiguration and
  CompositePrivacyConsentProvider; LocalNotificationService and its operations;
  RetryExecutor/RetryOptions, RemoteConfigService, RemoteConfigSourceAsset and
  FirebaseRemoteConfigSourceAsset. Provider setup is not proof of external success.
- Lifecycle/resource: ObjectPool, UnityGameObjectPoolService, ResourceService,
  UnityResourceService, SceneService, ScriptableSignal, UnityLifecycle,
  UnityMainThreadDispatcher/Options, UnityScheduler/Options and UnityGameClock.
- Presentation: Presenter, UnityUIScope, AsyncInteractionGate,
  UGuiVirtualizedListView, UnityLocalizedText, UnityMvpUiScopeParticipant,
  UINavigationService/operations/screens, UnityTransitionService, InputService,
  AudioService/UnityAudioHost/UnitySfxPlayer, HapticsService/UnityHapticsProvider,
  LocalizationService and QualityConfig/UnityQualityProvider.
- Operations: UnityLogger, LogConfigBuildValidator, UnityRuntimeDebugHost and its
  explicit permission input. Device performance and release behavior remain gates.

### Foundation, Game and engineering owners

- `Assets/UnityArchitect/Foundation/Core`: ApplicationBuilder, ServiceCollection,
  ModuleCollection, ModuleDependencyResolver and Application shutdown. Duplicate
  registration and dependency cycles are rejected; pending shutdown ownership is
  preserved before earlier dependencies are released. Registration APIs do not by
  themselves prove a substitute consumer works.
- `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap` and
  `Foundation/GameFlow`: bootstrap installer composition, GameFlow/Runner, ordered
  phases, cancellation and diagnostics. Configuration-driven steps are an existing
  extension seam; fresh host evidence is needed for visual handoff and shutdown.
- `Assets/Game/Runtime/Bootstrap`, `ApplicationRouting` and `Flow`: feature ordering,
  GameRuntimeOptions, route configuration/contributors, optional startup and Init
  restart ownership. Game may explicitly select its concrete features. That wiring
  is not evidence that reusable modules need to know about the game.
- `Assets/Game/Runtime/Persistent`: player registry/catalog, account/cloud runtime,
  local/cloud coordinator, auto-save, settings synchronizer and IAP entitlement
  composition. Whole data definitions feed the shared checkpoint. Settings and
  mission data are not a hand-selected collection of cloud transport keys.
- `Assets/Game/Features/Gameplay`: GameplayConfig and MissionConfig own route,
  content, input, reward and timing choices; GameplayRouteContributor owns resource
  leases. Mission result/reward repositories pin profile operations; rewarded-ad
  completion retains commit ownership after the popup leaves. Retry policy is R12.
- `Assets/Game/Runtime/Settings` and `Shop`: account/settings and shop presenters
  consume localization and services; UI commands include save/restore/sign-out or
  purchase/restore. Account observation/timing still needs R12. Source review does
  not close actual browser cancellation, return-to-Init or stale UI workflows.
- `Assets/Game/Editor`: Player Progress uses cached discovery, delayed invalidation,
  serialized editing/Undo and Play/import/compile locks. Architecture analysis has
  cached assembly/module collection; calling it from OnGUI was not classified as
  repeated discovery without inspecting that cache. Identity host metadata is R4.
- `Tools/UnityArchitect.Packaging`: catalog graph validation ran successfully on
  2026-10-05: 37 definitions, zero errors/cycles, two declared pending packages
  (app-owned privacy and diagnostics). This proves catalog consistency only,
  not package export, fresh-consumer import or IL2CPP/AOT compatibility.
- `.agents` engineering tools: authoring, architecture and API evidence workflows
  provide local mechanisms. Stale architecture coverage and missing visible CI
  enforcement remain R1/R5/R6. No campaign or ledger status was promoted.

### Existing test evidence inspected

Located relevant tests include GamePlayerDataCloudRestoreTests,
GamePlayerProgressProfileSwitchTests, GamePlayerProgressLoadFlowTests,
GamePlayerCloudProgressTests, GamePlayerCloudAutoSaveTests,
UnityCloudSaveEnvelopeCodecTests, PlayerProgressCloudConfigTests,
PlayerProgressManagerEditorTests and the module lifecycle suites. Their source
contains useful cases for whole data restore, account ownership, local flush,
route failure, capacity rejection and Editor authoring.

No test results were refreshed in this review. In particular, finding an existing
codec limit test does not prove local/cloud capacity agreement; finding successful
provider replacement does not prove construction/disposal rollback; a Settings
helper test does not prove the complete clear-local/restore/Init workflow.

## Hard-code and extension decisions

Use these distinctions during every change review:

| Category | Decision | Examples in this repository |
| --- | --- | --- |
| Product or operational policy | Supply through owning config/options | R12 timeouts, debounce, retries |
| Backend capability or wire limit | One explicit owner; compose and validate | R7 capacity, R8 exchanges |
| Persisted/protocol identity | Stable; migrate if changed | Schema versions, save extension, provider IDs |
| Algorithmic invariant | Named constant with a reason and boundary test | Hash constants, numerical tolerances |
| Configurable default | Keep default with validated override | Analytics batch size, scheduler budget |
| Game feature composition | Game owns explicit feature selection | Mission registration, selected installers |
| Provider implementation | Keep inside adapter; validate capability | SDK formats and supported hosts |
| Presentation copy | Localize player text; English technical UI | Account and shop localization keys |

Moving a policy literal to const is insufficient. Moving every number into an
asset is also insufficient: it creates invalid combinations and can make a wire
contract unsafe to change. The review must name what can vary, who owns it, how
compatibility is preserved and how invalid composition is rejected.

An API is complete for a declared supported workflow when it covers applicable
success, invalid input, cancellation, failure, recovery and lifecycle behavior.
It does not require every imagined future function. Extension proof means a real
consumer can supply another implementation using a documented seam without editing
reusable module source. An interface alone, a factory that still selects a closed
provider list, or a test that always uses the original implementation is not proof.

## Causes of recurrence and required enforcement

These are causes supported by the observed examples, not an attribution of all
past user-reported failures to one bug:

1. **Policy has multiple owners.** Local/transport capacity and host descriptors
   drift independently (R4/R7); variable defaults remain embedded (R12). Give each
   policy one authority and validate cross-boundary composition.
2. **Extension stops before the final composition boundary.** Login abstraction and
   adapter injection exist, but selected-cloud exchange registration is closed
   (R8). Review the complete path from configuration through the real consumer.
3. **Happy-path ownership receives more coverage than partial acquisition.** R9–R11
   survive ordinary initialization/disposal checks. Add faults after the first
   acquisition and before the last cleanup; verify every owner, not just the error.
4. **Tests and governance can describe the wrong scope.** Stale inventory, module
   test counts and old passing results do not cover newly added contracts (R1/R6).
   Associate evidence with current source, host and the exact supported workflow.
5. **Rules are not yet demonstrated as mandatory gates.** Local validators and a
   written policy need required checks and negative fixtures (R5). A warning must
   not be reported as a release blocker unless the build actually rejects it.

Project-wide mandatory enforcement below is not installed by this review or repair wave:

| Gate | Required evidence | Rejection example |
| --- | --- | --- |
| Architecture/inventory | Current assemblies mapped to layers | Unmapped assembly; forbidden edge |
| Configuration | Bounds, defaults and capability validation | Accepted local size cannot use selected cloud |
| Public API | Changed workflow mapped to contract and consumer | New method has no failure/lifecycle contract |
| Extension | Alternative implementation through composition | New provider requires patching core code |
| Ownership | Fault-injection at acquisition, commit and cleanup | Constructor leaves an event attached |
| Player data | Whole checkpoint equality and safe conflicts | Settings-only restore hides missing game data |
| Authoring | Meta/GUID/naming and serialized editing | Missing meta; editing during import |
| Build/release | Affected compile/tests plus explicit production policy | Required purchase verification absent |
| Performance | Device/frame budget and measured worst cases | "Optimized" claimed from compilation |
| Review closure | Source/host/outcome and regression evidence | Old green test closes a new failure |

Pattern scans may help flag literals, closed type switches or empty catches, but
cannot decide these rules reliably. Mechanical gates handle objective invariants;
semantic review and substitute/fault consumers handle the rest. Every intentional
exception needs a named owner, rationale, supported scope and invalidation trigger.

## Player-data regression matrix for the repair slices

These are required acceptance cases, not newly executed or newly authored tests.
Compare the complete decoded checkpoint, schema and profile identity; settings,
mission results and rewards must all participate. Exclude device credentials and
non-player caches through explicit ownership, not by silently dropping fields.

| Workflow | Acceptance observation |
| --- | --- |
| Change settings and game data, manual cloud save | Same durable snapshot is encoded and acknowledged |
| Clear local data, same-account restore | Entire accepted checkpoint returns after Init reload |
| New device with default local data | Cloud is checked; player approval precedes replacement |
| Defer restore, then manual/auto-save | Unresolved cloud data is not silently overwritten |
| Confirm restore, restart without new cloud revision | No duplicate prompt for the already accepted decision |
| Cloud changes after a deferred/accepted decision | Recheck uses the new reference and asks when required |
| Switch A to B during an async operation | A's callback/draft cannot commit into B's profile |
| Cancel login or let it expire | Busy UI resolves; late SDK cleanup retains ownership safely |
| Resume a retained session after restart | Correct account and progress state; explicit sign-out clears auth |
| Local flush fails before upload | No newer cloud write is reported as successful |
| Cloud write succeeds but response is lost | Reconcile the frozen pending upload; no blind duplicate overwrite |
| Concurrent cloud update or stale write lock | Conflict remains actionable; preserve local and cloud candidates |
| Corrupt/newer schema or failed migration | Reject before observable replacement; retain recovery data |
| Accepted local payload exceeds transport capacity | Specific capacity result; preserve local checkpoint (R7) |
| Restore commit succeeds but Init restart fails | Recovery/retry is available without a second destructive import |
| Quit/scene exit/account change during saving | Drain or retain owned pending work; no success from partial cleanup |

## Checks performed for the initial read-only review

- Compared every recorded baseline path/hash before and after the source review:
  no drift from the stated source identity. Existing user changes remain intact.
- Package catalog validator: passed, zero errors and dependency cycles, with the
  two declared pending packages preserved.
- Bounded authoring validation for this report: passed with zero errors/warnings.
- Diff whitespace checks and explicit evidence-path existence checks passed.
- Product code was not modified. No fresh C# compiler, Unity tests, actual player
  workflow, provider request or device measurement was run. The proposed fault
  cases above are acceptance requirements, not passing results.

## Repair order and completion criteria

1. **Evidence/enforcement:** reconcile R1 and establish the required-check route in
   R5; map affected APIs in R6. A green old manifest must not close another repair.
2. **Data and provider lifecycle:** R7 plus R9–R11, then R3 diagnostics. Use bounded
   fixes with capacity, partial-construction and cleanup-failure regression cases.
3. **Composition and policy:** R8, R4 and R12. Preserve serialized defaults and
   demonstrate a second login/cloud/platform consumer; keep supported combinations
   explicit. Do not implement unrequested production providers as part of this work.
4. **Release boundary:** R2 verification is optional by explicit user decision;
   it is not postponed merely because it appears fourth in this repair sequence.
5. **Verification closure:** run current-source affected C# compilation and focused
   tests, then the real player-data/login/Init workflows and required device/store
   cases. Reuse valid evidence; run broader checks only when changed inputs justify it.

Each repair needs an exact scope and compatibility plan. It closes only when the
reported trigger is covered, ownership/data invariants hold, affected consumers
still work and mandatory checks reject a deliberately broken fixture. This report
and repair waves preserve cloud configuration, save data and package inputs. Wave 1
updates only the approved domain lifecycle slice, profile, tests and evidence entries.
The accepted project-wide rules remain in AGENTS. Remaining enforcement and repairs
are tracked below; passing regression tests do not guarantee that future defects are impossible.


## Repair wave 1 evidence and resume state — 2026-10-05

Approved scope: R1 profile reconciliation and R9-R11 construction/cleanup safety.
Exact-change fingerprint:
`614a5b88cb2fb8690b96f6d64ba1403afc97c7be88106fa450001108f65855c9`.
No public signature, serialized field, player data, provider SDK or production asset
changed. Normal cleanup remains idempotent; cleanup failures are now aggregated only
after every release attempt. No new operational policy constants were introduced.
The cleanup action lists allocate during construction/disposal, not a per-frame loop.

Evidence for this source generation:

- Added 52 fault/positive cases: 30 Advertising and 22 Analytics. Before applying
  the fix, the local C# harness reproduced 50 failures across these cases, including
  retained callbacks and synchronous-callback null snapshots. After the fix, all
  91 selected new/existing tests passed locally. This local harness is supporting
  evidence, separate from the Unity result below.
- Unity's bundled Roslyn compiled both complete runtime assemblies and both complete
  owning test assemblies; Core was also compiled as their domain dependency. The
  generated-project route was unavailable, so temporary response files outside Assets
  used Unity reference assemblies and existing adapter dependencies. No generated
  project or project package input was edited.
- Unity Edit Mode runner request `6538c0c5213c4265a1c192ac81db94f4` verified both test
  assemblies and passed **91/91**, with zero failures, skips or inconclusive tests;
  compiler errors and warnings were both zero. Test duration was 4.335 seconds.
  Exact NUnit artifact:
  `Library/UnityArchitect/Automation/TestResults/6538c0c5213c4265a1c192ac81db94f4.xml`.
  Current six-file C#/meta request hash:
  `a41421478ca3cbf3f413d3030ed54283871da0ec3e0937228a556bda4b8b5d16`.
  The request/active markers were cleared and the hash was recomputed after completion.
- Selected fixtures: `AdvertisingGatewayRouterTests` (30),
  `AdvertisingProviderExtensionResolverTests` (1),
  `AnalyticsServiceConstructionTests` (22), `AnalyticsServiceLifecycleTests` (9),
  `AnalyticsServiceTests` (17), and `AnalyticsContractTests` (12).
- Source inventory: all 133 owned asmdefs map exactly to the profile with no backward
  dependency edges. Fresh owning-exporter manifest: schema 4, 130 compiled assemblies.
  Doctor: **8/9 checks pass, one coverage error** for the three conditional AdMob
  assemblies. Refresh/import markers are cleared. The negative Core-to-Game edge
  fixture is rejected by the existing dependency-order check. R1 remained open at
  this first-wave checkpoint; the approved follow-up below closes that gate.
- Final hygiene: no missing owned metadata, duplicate Asset GUIDs, whitespace errors
  or unrelated baseline drift. Exact-path authoring reports one error and one warning
  already present in the unchanged baseline: `AdvertisingGatewayRouter.cs` also owns
  `AdvertisingGatewayRoute`, so primary-type/filename and multiple-type checks fail.
  A direct baseline/current comparison confirms identical findings; all new files and
  other changed paths are clean. The approved lifecycle slice preserves that legacy
  layout; splitting it needs a separate file/meta migration. This is not a globally
  clean authoring result.

API reconciliation: the Advertising router constructor and Dispose retain their public
signatures and gain explicit failure/rollback evidence. Successful provider extension
resolution is rechecked. Analytics keeps its internal service implementation and public
service contracts; initialization, tracking, properties, cancellation, retry and disposal
are rechecked through the selected fixtures. The ledger retains Advertising **Inventory
Pending** and Analytics **Evidence Mapping**; neither complete public API coverage nor
real SDK/device behavior is promoted.

## R1 follow-up evidence — 2026-10-05

Approved exact-change fingerprint:
`f59fc090877bd2f89337a1d603911ffa81bddcfac72900acea5ebc6ec43c9600`.
Changed only `architecture_doctor.py`, its existing `test_unity_architecture.py`
fixture file and this report. Product runtime/test source, profile, package inputs,
Unity export and SDK/platform settings remain the first wave's source generation.

Implementation and failure boundary:

- Read project source declarations from `Assets` and embedded `Packages`; determine
  ownership using the existing `UnityArchitect.` naming boundary. External declarations
  are used to resolve GUID references, not added to the owned profile inventory.
- Keep the compiled manifest as distinct evidence. Report `declaredCount`,
  `compiledCount`, `declaredNotCompiled` and `compiledWithoutDeclaration`. When the
  manifest is missing, compiled counts are unknown rather than zero. No provider-specific
  exception, fake compiled entry or operational policy value was added.
- Require every owned declaration to have a profile layer, and every compiled owned
  assembly to retain its source declaration. Check both declared and compiled edges.
  Resolve GUID references through source metadata; malformed/duplicate declarations
  or metadata and unresolved GUIDs prevent readiness instead of silently skipping inputs.
- Preserve the nine diagnostic IDs, unsupported/missing/stale manifest failures and
  compact/regular CLI failure semantics. Source inventory establishes structure, not
  runtime execution, platform availability or installed-registry-package verification.

Verified results:

- Added 11 regression test methods with normal/compact, Assets/embedded-Package,
  owned/external GUID and malformed-input subcases. The 19 focused Doctor methods pass.
  The final complete architecture skill suite passes **133/133** in 3.485 seconds.
- Regression coverage includes uncompiled optional assemblies, unmapped/phantom profile
  entries, removed declarations retained in an old export, reverse and missing
  dependencies, name/GUID equivalence, unknown GUIDs, duplicate names/GUIDs, malformed
  declarations/metadata, and retained stale/missing manifest rejection.
- Current project Doctor: **9/9**, zero errors/warnings; **133 declared / 130 compiled**,
  three named uncompiled AdMob assemblies, zero compiled assemblies without declarations.
  An in-memory mutation adding `UnityArchitect.Core -> UnityArchitect.Game` is rejected
  by the actual dependency-order check. No project source is mutated by that probe.
- Governance validation: 43 files, zero errors/warnings. Its three informational messages
  retain existing navigation-only legacy knowledge and query-only machine evidence.
- Python syntax, exact-path authoring and diff checks pass. Earlier runtime/test source
  identity is preserved; no Unity import/test repeat was needed for this Python-only fix.
  The preceding 91/91 Unity result remains scoped to its recorded C#/meta hash.

This is deterministic tool and regression evidence. It does not establish independent
agent decision quality or complete module/provider/device verification. The earlier
first-wave R1-open checkpoint (including its dated ledger reference) is superseded by
this section; the module API ledger statuses themselves are unchanged. The legacy
Advertising two-types-per-file authoring finding remains outside this repair.

Resume packet:

- Completed: R1 inventory/enforcement and R9-R11 domain lifecycle fixes, with their
  separate current-source validation boundaries recorded above.
- Next repair: R7 local/cloud capacity compatibility. Begin with an exact scope covering
  provider limits, serialization overhead, validation and whole-checkpoint boundary tests;
  preserve existing data/schema compatibility. At this R1 handoff, R7 mutation was not
  yet authorized; the subsequent R7 approval and result are recorded below.
- Remaining findings: R2-R8 and R12. Project-wide mandatory CI enforcement, complete
  member-level API mapping and real player-data/login/Init/provider/device workflows
  remain open as described in their owning sections.


## R7 repair — configurable local and provider capacities (2026-10-05)

Approved exact-change SHA-256:
`4fed58abafe219fe45b8ddf2694f057a5de0a2de26ab9f4187d51d75893df74b`.
This closes the repository-owned capacity mismatch; it does not close R3 diagnostics,
R8 provider composition, real service quota, account setup, or device evidence.

### Implemented ownership and behavior

- `PlayerProgressInstaller.storage` exposes `PlayerProgressStorageConfig`: 1 MiB decoded
  local payload and 3 MiB frozen pending-envelope defaults. Game captures immutable
  values in its catalog and passes them through every new/restored profile owner.
- `UnityPlayerProgressCloudConfig.capacity` exposes `UnityPlayerProgressCapacityConfig`.
  `CaptureCapacity()` creates immutable `UnityCloudSaveCapacityOptions` shared by the
  codec, candidate reader/writer and actual HTTP transport. Defaults are 1 MiB decoded,
  3 MiB envelope including its escaped JSON value, 4 MiB HTTP request, 4 MiB HTTP response,
  and 8 MiB aggregate candidate values. These are configurable application budgets.
- `IPlayerProgressCloudCapacitySource` is optional on a captured write operation.
  `PlayerProgressCloudCapacity` validates complete payload/envelope bytes; custom
  providers can choose larger capacities. Existing provider interfaces and constructor
  overloads remain usable. The public 128 KiB constant remains a legacy overload default,
  not an unavoidable backend-neutral cap.
- The Unity write operation uses the writer's actual request encoding before preparing
  the pending journal, including base64, UTF-8, JSON escaping, key and conditional lock.
  The writer validates again before acquiring the one-shot send capability.
- A pre-staging size failure preserves the durable local checkpoint and old cloud base,
  stages no pending upload, and presents `ui.cloud.upload_limit`. Automatic retry is
  blocked for that captured runtime revision. A newer revision, including one committed
  while baseline reading was in flight, can retry only through a fresh baseline check.
  Recheck remains available for an explicit retry of the same data.
- Read-capacity failure presents `ui.cloud.read_limit` and remains write-blocking even
  when local data changes. A possible send still retains Unknown/pending recovery;
  capacity exceptions cannot clear uncertain ownership.
- Journal schemas 1/2, envelope v1, IDs, hashes and section content remain unchanged.
  A lowered local budget reports a typed capacity exception and leaves the owner
  unopened and stored bytes untouched; it does not label valid older data as missing
  or initialize defaults over it. The exception derives from ArgumentException to
  retain existing argument-error catch compatibility for invalid upload sizes.
- Existing assets without the new fields use initialized defaults. Code and Inspector
  labels remain English; player messages are entries in the existing localization asset.
  No provider SDK, scene/prefab, assembly, login or production data changes were made.

Unity's official Player Data documentation, checked on 2026-10-05, documents 5 MiB
aggregate data per player per Access Class and 2000 keys per Access Class:
https://docs.unity.com/en-us/cloud-save/concepts/player-data . This does not promise
5 MiB of free quota for a checkpoint or validate real-service behavior in these tests.

### Verification and limits

A temporary source-hash-checked probe of the pre-repair codec reproduced LimitExceeded
for both 132096-byte (129 KiB) and 1048576-byte (1 MiB) valid local payloads. New tests
accept and round-trip those payloads under the explicit defaults. Maximum v1 section
and reference metadata, Unicode and escaped write locks also fit the defaults.

Sequential local compilation passed Systems.PlayerProgress, Platforms.Unity.PlayerProgress,
Game, Game.Editor and both owning test assemblies. The final current-source Unity Edit
Mode group passed **369/369**, zero skipped/inconclusive tests and zero compiler errors
or warnings. Request: `c3b0b7fa9df34aaf928531410ee5ee93`; source hash: `49f073a7d0ae85d4378cc2f5f030d30d4537cdaf9d76ed94a19c841f3b07e511`.
NUnit XML: `Library/UnityArchitect/Automation/TestResults/c3b0b7fa9df34aaf928531410ee5ee93.xml`.
Duration: 90.774882 seconds. Requested test assemblies were discovered and transient
request/active markers were cleared. The manifest client returned pending at its 60-second
wait boundary; the owning Editor exported afterward. The fresh Doctor then passed all
nine checks and both manifest request/import markers were absent. No Editor restart
or Play Mode action was performed. The owning manifest export and fresh Doctor pass;
exact-path authoring reports zero errors/warnings, new meta GUIDs are unique, and diff
and unrelated-change checks pass. Earlier R1/R9-R11 source remains intact.

The group covers exact/plus-one encoded request limits, HTTP request/response limits
using real UnityWebRequest and a temporary loopback server, cancellation before request
creation, aggregate candidate limits with no partial result, large pending save/reopen
including the production Unity serializer and isolated physical files, lower-budget
preservation, a larger custom-provider capacity, legacy provider operations, auto-save
suppression/retry, unknown-send recovery, account switching, presenter controls and Init
reload contracts. The large Game integration saves all registered game/settings sections,
clears its test storage, asks for cloud-load consent and compares all restored section
IDs, schemas and bytes through the existing reload owner. Route callbacks are simulated;
these tests do not establish production screen interaction or a real scene transition.

The first run passed 365/368: two legacy assertions needed reconciliation with the new
capacity result, and pre-canceled HTTP dispatched unnecessary cleanup with no native
resource. These were corrected. That request also incorrectly supplied runtime assemblies
to test discovery; the corrected requests require only the two test assemblies while
all six affected assemblies are compiled separately. A final concurrency review tightened the captured revision used for auto-save suppression;
a regression covers that history. Capacity retry state also releases its session reference
when leaving the blocked state. Earlier
passing runs are superseded by the final source identity above.

Real UGS quota/network responses, native login, OS-kill recovery and target-device
performance remain separate evidence boundaries. No real UGS sandbox fixture ran.
No module is promoted to API-complete by this repair.

Resume packet at the R7 handoff (superseded by R3 below):

- Completed: bounded R1, R7 and R9-R11 repairs with their separate evidence above.
- Next: R3 actionable error classification, retaining capacity-specific outcomes and
  uncertain upload recovery; establish its own exact scope before changing other paths.
- Remaining: R2-R6, R8 and R12, full member-level API mapping, mandatory CI enforcement,
  and production/provider/device workflows in their owning records.


## R3 repair — bounded cloud workflow diagnostics (2026-10-05)

Current status: **implemented and verified by the bounded Unity Edit Mode group**.
Exact approval: `8e8efb32a45148246dd50289316fa28527836c3b3fa4638b6f1c770459efe8e4`.
All 15 listed local resources were changed: two runtime consumers, four internal
runtime diagnostic types and their metadata, the shared cloud test fixture, one new
fixture and its metadata, this review and the API ledger. No public provider contract,
assembly edge, serialized schema, config asset, player message, scene or prefab changed.

### Behavior and ownership

GamePlayerCloudProgressService owns a bounded immutable LastDiagnostic for its accepted
operation. Explicit operation/stage/failure enums describe the application workflow;
existing read/write/commit/preparation/load statuses and a fixed exception classification
supply the available cause. Provider-defined exception names, messages, stack traces and
inner exceptions are not retained or formatted. No credentials, URLs, account/profile
IDs, save keys or checkpoint content enter this record. PlayerAccountInstaller injects
the existing ILogService; no global lookup, provider-name branch or new logging config
was added. Existing internal constructor callers can omit the sink and still inspect
the bounded record.

The first failure remains the primary record when closing the captured cloud operation
also fails; the cleanup failure is logged separately with its own stage. A disabled or
throwing logging sink cannot alter save ownership, exception recovery or busy-state
release. Canceled operations are classified separately and logged at Information;
other failures use Warning, subject to the configured Logging level. Session shutdown
is an invalid-state boundary, not evidence of failed authentication.

The record is cleared when a new operation is accepted or the account is reset. Ignored
busy/stopping/unsafe-save calls leave the active record alone. A fresh check of an
unsettled journal reports Unknown. Recovery after accepted local replacement and Unknown
after a potentially sent upload remain write-blocking, including cancellation. Existing
player-facing states, consent decisions, retry controls and capacity safeguards are
preserved. A provider's opaque Incomplete/Unknown result remains opaque; this repair
cannot infer HTTP status or a root cause hidden below that result contract.

### Verification and limits

Game, Game.Editor and Game.Tests compiled sequentially from current source with zero
diagnostics. The final Unity Test Runner group passed **150/150**, including
**42** cases in GamePlayerCloudDiagnosticsTests, no skipped/inconclusive cases and
zero compiler errors/warnings. Request: `336277fec153487d86c8260c4213dd49`.
Source hash: `d2d761364857a26f1f932f388b1e93921ee97f8a9d723e3480c90fb8b1546140`.
NUnit: `Library/UnityArchitect/Automation/TestResults/336277fec153487d86c8260c4213dd49.xml`. Duration: 372.9846069 seconds.
All requested fixture groups and the Game test assembly were discovered; the final
source identity matches and transient request/active markers were cleared.

New integration cases inject local file-write failure, unsuccessful Closed commit,
authentication/captured-session expiry, unavailable readers/writers, every existing
failed cloud-read status, rejected/conflicting/unknown writes, exceptions and cancellation,
capacity rejection, missing import sections, decision-read/write failures, route failure
after replacement, staging/acknowledgement failure, cleanup failure, disabled/broken log
sinks, retry/reset, busy rejection and shutdown. They assert retained state, pending
ownership, local bytes or runtime data where relevant, and sanitized diagnostics.
A production PlayerAccountInstaller composition test resolves the cloud coordinator
and proves it uses the registered replacement logging sink.

Existing cloud progress, autosave, account, presenter, whole-data restore, profile-switch,
load-flow and R7 capacity fixtures passed in the same group. The first request reached
its 180-second bridge timeout and was canceled, so it is not aggregate passing evidence.
One new missing-section test initially used an empty snapshot rejected by construction;
its input was corrected to a valid snapshot missing a required section. A source review
also separated shutdown from expired-identity diagnosis and added its regression. The
final run used a 600-second bound and supersedes that incomplete request.

The owning manifest export and fresh Architecture Doctor passed. Exact-path authoring,
metadata/GUID, diff and unrelated-change checks passed. No real UGS request, native login,
production screen/scene interaction, OS-kill recovery or device performance was tested.
Routes/provider faults are controlled integration doubles; physical local files are
isolated test storage. No module is promoted to API-complete.

Resume packet:

- Completed: bounded R1, R3, R7 and R9-R11 repairs with separate evidence.
- Next: R4 shared platform identity/capability definitions; establish its own exact
  repair list before mutation.
- Remaining: R2, R4-R6, R8 and R12, full member-level API mapping, mandatory CI
  enforcement and production/provider/device workflows in their owning records.


## R4 repair — shared login platform catalog (2026-10-05)

Current status: **implemented and verified within the approved runtime/configuration/Editor scope**.
Exact approval: `614146fcdf45bb2c406a55aef07b39c251ad9c862a890fbe97bcc842a4aa168a`.
The 18 local resources comprise six runtime consumers, the existing cloud Inspector,
the shared configuration fixture, two new runtime types and two new fixtures with their
metadata, this review and the API ledger. No production asset, serialized field name,
persisted ID, assembly edge, package, scene or prefab changed.

### Behavior and extension contract

PlayerLoginPlatformDescriptor and PlayerLoginPlatformCatalog are immutable Game.Persistent
metadata. The shared default owns the existing editor/android/ios/windows/macos/linux/webgl
IDs, display names and execution mappings. Editor execution is explicit and independent
of the selected player build target. Construction rejects malformed descriptors, null
entries, duplicate IDs, ambiguous player mappings and missing/ambiguous Editor mapping.
Unknown runtime platforms fail without falling back to a different host. Input collections
are copied; returned metadata cannot be mutated through the catalog.

PlayerProgressCloudConfig.PlatformCatalog is an additive Configure extension: a custom
cloud supplies one stable immutable catalog. Its runtime installer, configuration validation
and Inspector consume that property. Defaults require no new asset. To extend a cloud,
construct its catalog from Default.Platforms plus explicit descriptors and override the
property. The provider still owns SupportsHost; each cloud entry still owns enabled IDs.
Registration alone does not implement an SDK or enable a login. Unity Player Accounts
retains its six-host support subset and uses the canonical ID constants; WebGL is visible
metadata but remains unsupported by that adapter.

Modern entries and legacy enabledHosts are validated against the owning cloud catalog.
CaptureLogins rejects an unregistered requested host before any provider factory call.
Existing no-argument provider/entry validation remains compatible, generic provider
selection stays independent, and existing ordering/legacy selection behavior is preserved.
Different clouds sharing one provider keep separate enablement and catalog choices.

The existing Inspector derives all rows and its support cache from the catalog; the Manager
embeds that Inspector without source changes. Capabilities are cached per selected provider
instance and refreshed after provider/entry changes, serialized provider modifications,
Undo/Redo and debounced project changes. Repaint does not query provider capabilities.
A provider reference changed in the current UI event refreshes support from the pending
SerializedProperty before drawing choices. Missing/throwing capability sources produce an
Editor error. Unsupported selected rows remain removable, and unknown serialized IDs
remain intact for diagnosis/repair in Advanced platform IDs. No silent cleanup occurs.

### Verification and boundaries

Game, Game.Editor and Game.Tests compiled sequentially with zero diagnostics. The final
Unity Test Runner evidence passed **138/138** distinct cases across two current-source
requests, including **41** cases in the two new fixtures. There were no skipped/inconclusive
tests or compiler warnings/errors. The main request passed 111/111;
the supplemental selection fixture passed 27/27.
Request: `672f55689e90411cba63b8cdfb4fb6e5`.
Source hash: `5292fbd8afb9b50f53e005156170dfafb0e2491343c286f29e1f5be763126cd3`.
NUnit: `Library/UnityArchitect/Automation/TestResults/672f55689e90411cba63b8cdfb4fb6e5.xml`.
Main duration: 6.3589614 seconds. Supplemental request:
`024be87a663549c793f9ab407508af62`; NUnit:
`Library/UnityArchitect/Automation/TestResults/024be87a663549c793f9ab407508af62.xml`.
The initial filter used Game.Tests for the selection fixture, whose actual namespace is
Game.Identity.Tests. Discovery reconciliation caught the omission and the supplemental
request ran exactly those 27 missing cases. All eight fixture groups are represented across
the two results, with the same current source hash and cleared request/active markers.

Consumer evidence includes a custom cloud adding a synthetic Test Console mapping and a
provider supporting it, plus a real PlayerAccountInstaller composition using a custom
Editor identity. The synthetic mapping is not a Switch player build or native SDK proof.
The actual PlayerProgressManagerWindow was opened with isolated in-memory configs at
340 and 720 logical-pixel widths. Recorded native draw instructions supplied the checkbox
coordinates; real mouse events changed the serialized selection, Undo/Redo restored it,
and a selected row remained removable after provider support was withdrawn. Repaint left
configuration bytes and capability query counts unchanged. Test-owned windows/objects and
Undo records were cleaned, and prior focus/debug inspection were restored when present.

The remaining new cases cover immutable capture, all default mappings, invalid/unknown
metadata, unsupported WebGL, independent cloud selections, legacy custom IDs, missing
catalog/provider, provider exceptions, selected entry/reference changes, provider array
edits and Undo/Redo, and disposal with a queued callback. Existing selection, cloud config,
account validator, Manager and account-service regressions passed across those results.
Intermediate runs exposed test timing assumptions: two yielded frames did not reliably
finish delayCall or native repaint. The final tests use bounded condition waits, without
forcing refresh or bypassing native controls; those earlier results are not passing evidence.

The owning architecture export, fresh Doctor, exact-path authoring, GUID/meta, diff,
governance and unrelated-change preservation checks passed. No native authentication,
real backend request, production scene/Play Mode, device or performance claim is made.
This is a bounded R4 repair, not whole-module API completion or completion of R8.

Resume packet:

- Completed: bounded R1, R3, R4, R7 and R9-R11 repairs with separate evidence.
- Next composition repair: R8 cloud credential-exchange extension; diagnose and establish
  its exact scope before mutation. R5 still requires an identified CI host and enforcement proof.
- Remaining: R2, R5-R6, R8 and R12, full member-level API mapping, mandatory CI enforcement
  and production/provider/device workflows in their owning records.


## Unity Player Accounts login config Inspector (2026-10-05)

User-approved scope: Editor configuration only. Exact fingerprint:
`ef024e62bda8fd9173686fd6bb631e2a053049ae314d811cd6be881be1bee875`.
Capacity/large-save work is deferred. Runtime authentication, save/load, cloud configuration,
production SDK settings and the generic provider Inspector remain unchanged.

UnityPlayerAccountsLoginConfigEditor is the specific Inspector for the existing provider.
It shows provider identity, local configuration status, the SDK settings source and a
selectable read-only Client ID. Refresh reloads that source; Open Unity Player Accounts
Settings uses the installed SDK destination `Project/Services/Unity Player Accounts`.
Configured locally means only that a Client ID is present, not verified registration or login.
No duplicate serialized Client ID or environment is introduced. Supported platform rows
come from the existing default catalog and provider capability API; enablement stays in each
cloud login entry. Custom cloud catalogs remain authored in the owning cloud Inspector.

Metadata is captured on enable, manual Refresh and debounced project/serialized-asset/Undo
changes. Repaint uses the captured values. Disposal removes subscriptions and pending work.
Source, capability and navigation failures produce actionable messages. Opening the Inspector
does not create a provider, call authentication, or mutate provider/cloud/SDK settings.
The SDK settings window itself remains a user-operated authoring surface.

Verification: Game.Editor and Game.Tests compiled with zero diagnostics before import.
Final Unity request `f75768b8e28e456e8acb3d5e98240652` passed **45/45** cases:
15 new Inspector cases, 11 cloud configuration Editor, 9 account configuration validator,
and 10 cloud platform Editor regressions. Zero skipped/inconclusive cases and compiler
warnings/errors. Source hash:
`814da9a6f43ba0d81f66808170c9b2dd958bd858f30e29495fd9dac2bbd62c41`.
NUnit: `Library/UnityArchitect/Automation/TestResults/f75768b8e28e456e8acb3d5e98240652.xml`.
The current hash and cleared request/active markers were reconciled after the run.

Actual native PropertyEditor windows at widths 340 and 720 verified button bounds, Refresh
mouse input, read-only Client ID keyboard input, unchanged provider serialization and cached
repaint. Settings navigation used an injected callback, so tests did not open or create
production SDK settings. New cases also cover missing/malformed/unavailable settings,
capability failures/recovery, specific-versus-generic Editor selection, debounced changes,
Undo/Redo and disposal. Test-owned windows/objects/Undo records were cleaned up, with prior
selection/focus restored.

The first run failed two new native UI tests because they queried draw instructions directly
after keyboard input; the corrected tests wait for an actual repaint before locating the
Settings button. One unchanged cloud platform serialized-edit/Undo test also failed in that
run and passed on rerun. Its cause is unresolved; the final pass does not establish that
this older test/workflow is free of intermittent failures. No older source was changed.

This evidence is local Editor configuration only, not real login, remote registration,
production gameplay, device behavior or performance certification. The remaining review
campaign and capacity work retain their previous status.


## R8 repair — configurable Unity cloud credential exchanges (2026-10-05)

Approved fingerprint: `c808d738a9097a7f28a1b19fa31f1170bee4ec9e5a84f702002e422e2eb787c1`.
Game.Persistent retains composition ownership. UnityCloudLoginExchangeConfig.Capture
supplies an immutable UnityCloudLoginExchangeRegistration containing provider ID, accepted
credential kind, supported host IDs and a captured SDK exchange delegate. Capture must be
side-effect-free: no login factory, SDK initialization or exchange. Delegates must capture
configuration inputs rather than depend on later mutable asset edits.

UnityPlayerProgressCloudConfig now authors additive exchange config references through its
existing Inspector. CaptureExchanges supplies the read-only registration map used by
SupportsLogin and runtime composition. Unity Player Accounts remains a compatible built-in;
empty new lists require no asset migration. Duplicate IDs, including collisions with the
built-in, are errors rather than implicit replacements. Missing/throwing/null registrations,
invalid IDs, empty/duplicate host lists and hosts outside the cloud catalog are rejected.

CreateRuntime validates the selected execution host against each selected exchange before
login factories or SDK initialization. Login acquisition retains its own host capabilities;
the cloud's token exchange and acquisition are separate capabilities. ExchangeAsync checks
the SDK, credential presence, provider ID, credential kind and released-secret state before
invoking the callback, and rejects a null operation. The existing login adapter retains
cancellation, credential disposal, pending-operation drain and shutdown ownership.
No provider SDK implementation or speculative replacement API was added.

Setup for an additional supported provider:

1. Implement the neutral PlayerLoginProviderConfig and credential acquisition.
2. Implement a UnityCloudLoginExchangeConfig with the same stable provider ID and accepted
   credential kind. Capture its SDK-specific exchange and supported platform IDs.
3. Create the concrete project-owned exchange config asset and add it under Exchanges on the
   selected Unity cloud; add the login and choose its enabled platforms under Login providers.
4. Keep provider/platform SDK setup external to this composition step. No cloud class or
   Editor source change is required to register the implementation. Another cloud can reuse
   the same neutral login with its own exchange behavior.

Verification: Game, Game.Editor and Game.Tests compiled sequentially with zero diagnostics.
Unity Test Runner request `65ac8aa6a9674602a30ba1c8a8670da9` passed **70/70** cases:
19 new exchange cases, 15 cloud config/runtime, 11 cloud Editor, 10 platform Editor,
9 account validator and 6 existing login-adapter cases. No skipped/inconclusive cases or
compiler errors/warnings. Source hash:
`d62033ff750f1f875cea817e4d58e998e1d3ad40d1af735c82675b6c54c4ddfb`.
NUnit: `Library/UnityArchitect/Automation/TestResults/65ac8aa6a9674602a30ba1c8a8670da9.xml`.

The new consumer test invokes the exact factory captured by the production Unity cloud
runtime with an isolated SDK substitute, executes the real login adapter and registered
exchange, and reuses the same login config with a second fixture cloud. It bypasses real
Unity Services initialization; this proves local composition, not remote authentication.
The test retains registration capabilities after source config edits. Failure and cancellation
cases exercise the selected exchange through the production adapter, including pending drain.

Native PropertyEditor windows at widths 340/720 render the new list using the unchanged
cloud Editor. Actual mouse/keyboard input clears an exchange reference; validation rejects
the missing registration, Undo restores it and Redo clears it again. Only test-owned objects
and windows are removed; prior selection/focus/debug view are restored. Initial native tests
failed because the synthetic mouse events had clickCount zero. Setting clickCount to one
made the actual ObjectField take keyboard focus and enabled Delete; no production Editor
change was needed. Unity's reference ObjectField single-click handling informed this test
correction: https://github.com/Unity-Technologies/UnityCsReference/blob/master/Editor/Mono/GUI/ObjectField.cs.
Only the final result is passing evidence; the earlier visibleRect experiment was discarded.

Boundaries: no actual Facebook/Google/Apple login, remote exchange, device, Play Mode or
performance claim. Capacity, stored player data, production configs and save/load remain
unchanged. The earlier intermittent cloud platform test failure remains unexplained; it
passed in this group but is not claimed fixed. No whole-module API status is promoted.

Resume packet: bounded R8 composition repair complete; next inspect R12 operational timing
and retry configuration before proposing its exact scope. R2, R5-R6 and R12, whole-module API
mapping, mandatory CI and production/provider/device workflows remain open. Capacity work
continues to be explicitly deferred by the user.


## R12A repair — account deadlines and visible-panel observation (2026-10-05)

Approved fingerprint: `c4432809997ee2d2b862870d8d92e43f137d7159513eca98d77f4ec4c91596fc`.
PlayerAccountInstaller now owns a serialized PlayerAccountTimingConfig. RestoreTimeout
covers session restore and its cloud check; CommandTimeout retains the existing combined
checkpoint, sign-in/sign-out and cloud-check scope. Both defaults remain 120 seconds.
The installer captures configuration during composition; the account service captures
immutable TimeSpan values at construction. Existing constructor calls and absent/null
configuration retain the defaults. No production scene or config asset was rewritten.

AccountSettingsPresenterBinder owns a separate AccountObservationConfig. Interval defaults
to one second. The presenter captures it at construction and observes only while its panel
is visible. This remains intentional polling because the authentication contract does not
notify every SDK expiry or late cleanup transition; this slice does not introduce a partial
Changed event or move a perpetual polling loop into shared services. Local save debounce
and cloud auto-save remain independently owned policies.

Both configs reject nonfinite values and intervals outside the positive common scheduler
range, 1 through Int32.MaxValue milliseconds. That range is a technical timer boundary,
not a gameplay or performance recommendation. The shared internal duration conversion is
owned by PlayerAccountTimingConfig. Config fields and tooltips use the default Inspector.

Timeout requests cancellation and retains pending work until it settles. It does not release
account ownership, allow an overlapping attempt, or treat the SDK as forcibly stopped.
Each command callback also captures the current panel's observation lifetime identity.
Completion/error from an earlier closed panel cannot update a later panel. Pending command
ownership remains until drain; the new panel's own observer can subsequently render current
service state. Back, deactivate and disposal cancel observation; repeated opening does not
share the old observation token.

Setup: edit Timing on the Player Account installer for restore/command seconds; edit
Observation on the Account Settings presenter binder for the visible-panel interval. Existing
serialized defaults preserve behavior. No custom Editor or global timing configuration is added.

Verification: Game, Game.Editor and Game.Tests compiled with zero diagnostics. Unity request
`ee967739630348408d92c0a432a2dbbf` passed **86/86** Edit Mode cases: 28 account service,
28 account presenter, 15 cloud config/runtime, 9 account configuration validator and 6
login-adapter cases. The two affected fixtures add 25 cases. No skipped/inconclusive cases
or compiler errors/warnings. Source hash:
`ac020f0e7e928778940e8e72e1956659da64120537a0ddb817555d7807f09d74`.
NUnit: `Library/UnityArchitect/Automation/TestResults/ee967739630348408d92c0a432a2dbbf.xml`.

Configured short deadlines are observed on actual cancellation tokens while checkpoint,
restore and fake SDK operations are gated; tests verify no early ownership release, blocked
provider invocation, retry after restore drain and shutdown waiting for SDK completion.
Changing the supplied config after construction does not alter captured deadlines/cadence.
The actual installer composition and binder factory receive nondefault serialized values;
focused behavior tests exercise those values through the service and presenter respectively.
Expiry/cleanup update the presenter, closed/deactivated/disposed views stop receiving writes,
and success/failure of a prior canceled checkpoint cannot refresh a reopened panel. These
are presenter/service observations with isolated fakes, not a production Canvas/device test.
The existing preview-scene account-installer registration test also passed.

Current-source identity, cleanup markers, fresh architecture export/Doctor, bounded authoring,
GUID/meta, diff and unrelated-change checks were reconciled. No real provider, Play Mode,
production player-data, target-device performance or whole-module completion is claimed.
The earlier intermittent cloud-platform Editor failure remains outside this slice.

Resume packet: R12A is locally verified. Next proposed slice is R12B, configurable local
settings save debounce under its owning persistence composition; R12C is bounded mission
stale-draft retry policy. Additional cloud HTTP timeout/poll cadence needs separate provider
scope. R12 remains open, as do R2, R5-R6, whole-module API mapping, CI and provider/device
gates. Capacity and large-save storage remain explicitly deferred.


## R12B repair — configurable local settings save window (2026-10-05)

Approved fingerprint: `ea06560e0fe30c8cec07bae676ac234873b0695f7648ca881e78bc623a811913`.
SettingsServiceInstaller now owns a serializable GameSettingsPersistenceConfig, exposed
through the default Inspector as Persistence > Save Debounce Seconds. The default remains
0.5 seconds. Zero schedules the next scheduler turn instead of inline storage I/O. Negative,
nonfinite or TimeSpan-unrepresentable values are rejected before persistence starts.
The installer captures configuration during composition; the service captures a TimeSpan
at construction. Existing constructor callers and null/missing config preserve defaults.
No cross-dependency on account timing or cloud auto-save configuration was added.

Only the existing delay input changed. Revision/window coalescing, operation serialization,
dirty-state ownership, profile synchronization, save key/schema and unscaled Update timing
remain unchanged. SaveNow and Shutdown bypass the window; disposal cancels waiting work.
Failed writes remain dirty and read-only data stays protected. Production asset/scene/prefab
files, capacity and cloud auto-save behavior remain unchanged.

Verification: Game, Game.Editor and Game.Tests compiled with zero diagnostics. Unity request
`3520dc60600542da90aa5a2b99ca95cd` passed **46/46** Edit Mode cases: 20 settings persistence
notification/configuration/scheduling cases (15 added), 6 settings presenter, 11 game progress
integration and 9 data/cloud restoration regressions. No skipped/inconclusive cases or
compiler errors/warnings. Current source hash:
`97a3039baf8575f6e262ebba3ebb34a972a3af741ad6cfd8e1b01314b55e190e`.
NUnit: `Library/UnityArchitect/Automation/TestResults/3520dc60600542da90aa5a2b99ca95cd.xml`.

Tests execute the installed UniTask scheduler against isolated save records and prove:
multiple changes coalesce to the newest snapshot; zero does not write inline; a configured
30-second window does not revert to the former 500-ms default; SaveNow bypasses that window;
SaveNow/Shutdown leave no duplicate scheduled write; disposal prevents pending saves and
rescheduling; failed scheduled writes remain dirty and recover through SaveNow; read-only
loads reject saving; later config edits do not change the active owner. Actual installer
composition passes a nondefault captured value and preserves the shared persistence instance.
The existing profile/data restoration cases protect the complete-checkpoint integration.

Installed UniTask forces Realtime for main-thread Edit Mode delays; these tests establish
Editor scheduling behavior, not player timeScale behavior or device performance. Player
configuration still uses UnscaledDeltaTime and PlayerLoopTiming.Update. No real backend,
production player-data write, Play Mode, device or performance claim is made.

Exact source identity, cleared request/active markers, owning architecture export/Doctor,
authoring, GUID/meta, diff and unrelated-change preservation checks were reconciled.
Operational setup is documented in Assets/Game/Runtime/Persistent/README.md. No whole-module
API status was promoted. The earlier intermittent cloud-platform Editor failure is unchanged.

Resume packet: R12A and R12B are locally verified. Next inspect R12C, bounded mission
stale-draft retry policy, before establishing its exact scope. Provider HTTP timeout/polling,
R2, R5-R6, complete API mapping, CI enforcement and provider/device gates remain open.
Capacity and large-save storage remain explicitly deferred by the user.


## R12C — Configurable mission commit retry policy

Implementation scope: mission result/reward stale-draft attempts only.
`MissionCommitRetryConfig` owns a positive `MaxAttempts`, including the initial attempt;
its default remains eight. Configure it in the default Inspector under
`GameplaySceneServiceInstaller > Commit Retry > Max Attempts`. Missing/null config uses
the default. Zero/negative input is rejected rather than clamped. Composition and both
repositories capture the value, so editing the source config cannot change an active owner.

Only `StaleDraft` is retried, using a fresh draft on every attempt. Session/operation
ownership, persistent commit before publication, checked arithmetic and reward sequence
idempotency are retained. I/O failure, cancellation and non-stale rejection are not retried.
No save schema or production scene/prefab/config asset changed.

Verification: **56/56** current-source Edit Mode cases passed: 24 progress integration
(13 added), 9 data/cloud restoration, 10 rewarded-ad claim, 10 mission runtime integration
and 3 mission session cases. No skipped/inconclusive cases or compiler diagnostics.
Game, Game.Editor and Game.Tests compiled sequentially before import.
Request: `f5d9e66a33fa496b8029681463a5defe`. Source hash:
`b30435d3567929637df6b9621cdb17e12b2c5118ea42ba0fc42105ff315947b6`.
NUnit: `Library/UnityArchitect/Automation/TestResults/f5d9e66a33fa496b8029681463a5defe.xml`.

The new cases validate default/custom/null/invalid configuration, captured configuration
for both repositories and both real installer factories, one-attempt stale rejection,
two-attempt fresh-state recovery, reward identity already claimed by a competing commit,
and cancellation while waiting for commit ownership. A gated real file-store fixture
observes write counts and reopens persisted results/balances. Existing failure/no-publication,
earned-reward shutdown drain and complete-checkpoint restoration cases remain regressions.

Test recovery boundary: initial request `dd290a19c8954505a52e26a046e43659` stalled in a
new synchronous NUnit async assertion; the user authorized Editor recovery. Assertions now
observe exceptions through `await`. A second fixture defect omitted the mission prerequisite
for a reward, so domain validation correctly rejected it before storage. The fixture now
seeds that mission and races the write-start signal against commit completion and a bounded
timeout. The canceled/recovery request `079863d731d341ae82264f1b99cf03df` is excluded from
passing evidence because its source identity changed. Only the fresh final request above
establishes this slice. No production save records were used.

Exact source identity and cleared automation markers were checked. Owning manifest export,
Architecture Doctor, authoring, unique GUID/meta, diff and preservation checks were reconciled.
All 4,092 outside-scope baseline files are unchanged; 2,090 asset GUIDs are unique.
No whole-module API status, real provider behavior, production UI flow or device performance
is promoted by these isolated tests. The earlier intermittent cloud-platform Editor issue
remains outside this slice.

Resume packet: R12A/R12B/R12C are locally verified. Next bounded review target is provider
HTTP timeout/polling policy. R2, R5-R6, full API mapping, CI enforcement and provider/device
gates remain open. Capacity and large-save work remain explicitly deferred by the user.


## R12D — Unity Cloud Save timing and cancellation

Approved scope: `4929682329c0f8108c20dbf49ecc9d97d912851e2d162127753bbced58e5b59c`.
`UnityCloudSaveTimingOptions` owns immutable read/upload deadlines and polling cadence.
Defaults stay 30 seconds per complete read, 30 seconds per upload and 10 milliseconds
between observations. Game exposes `UnityPlayerProgressTimingConfig` under the selected
Unity cloud config; CaptureTiming and CreateRuntime capture validated values before lazy
session creation. Null/missing timing retains defaults. Existing public session constructors
remain available; a capacity-plus-timing overload adds explicit composition.

Read timeout covers discovery, payload GETs and final metadata confirmation. Remaining
time decreases across requests. Upload timeout applies to POST; it never adds an automatic
retry. Positive integer configuration respects native/Task.Delay representability, polling
cannot exceed either deadline, and the unexplained one-minute transport cap is removed.
Capacity, serialization, account deadlines and auto-save policy are unchanged.

A cancellation-aware wait wakes the dispatcher loop. Once aborted, the request goes directly
to disposal instead of waiting another polling interval for isDone. The final response is
returned only after dispatcher-owned cleanup. This matters when polling is configured longer
than the former 10 ms. Pending upload uncertainty and reconciliation remain unchanged.

The first run `74ae0962766c40558c3c301e01968d1c` passed 153/155. Two new native loopback
cases exposed a real extra five-second wait after abort; that implementation defect was fixed,
not relaxed away in the tests. Final request `70a5d20552a143968d0ee0950e4f0710` passed
**155/155**: reader 55, writer 11, HTTP transport 9, progress session 31, session owner 24
and cloud config 25. Seventeen cases were added. There are no skips/inconclusive results or
compiler diagnostics. Source hash:
`3af90c141805be9b8c45a90dbf10197d1b228244d02d6cb0ba2245f969ea1857`.
NUnit: `Library/UnityArchitect/Automation/TestResults/70a5d20552a143968d0ee0950e4f0710.xml`.

New behavioral proof covers decreasing aggregate read budget, no partial candidates after
timeout, custom session deadline forwarding, custom POST expiry, cancellation during a
five-second poll, a GET deadline shorter than its poll and actual loopback connection closure.
Configuration tests cover default/custom/null/invalid/native-range values and the immutable
lazy-factory capture. The factory-capture assertion inspects its captured options without
initializing the SDK; session behavior uses synthetic authentication. It does not prove a
real account login or a deployed Unity endpoint. Existing uncertainty, stale-session,
drain, redirects, sanitization and capacity cases remain regressions.

Unity platform PlayerProgress, Game, Game.Editor and Game.Tests compiled sequentially.
Final source identity, fixture discovery and cleared automation markers were verified.
Architecture export/Doctor passed nine checks with no warnings; conditional AdMob assemblies
remain inactive as before. Authoring, GUID/meta, diff and preservation checks were reconciled:
2,092 unique asset GUIDs and 4,089 unchanged outside-scope baseline files.

Resume packet: the bounded R12 A-D findings are locally verified. R2 purchase policy and
R5-R6 enforcement/API evidence remain open, alongside full API mapping, live provider/device
and performance gates. The earlier intermittent cloud-platform Editor test issue is not
claimed fixed. Capacity/large-save work remains explicitly deferred. No production assets,
player data, actual cloud requests or commits were changed by this slice.


## R2 optional-verification correction — local validation (2026-10-05)

Applied scope `601b35dd9dcae473dd6fdc95d2a293e7de80dc10a3e85355c5337fce3ab1ce81`.
Removed only the R2A mandatory guard and its newly introduced service/tests/metas,
and restored the pre-R2A configuration, module, Shop, startup and test source.
Seven affected assemblies compile with zero diagnostics in sequential temporary
builds. Existing tests specify verifier-required-only-when-enabled, direct fulfillment
without a verifier, and verification-before-fulfillment when enabled. They were not
rerun in Unity: the earlier stalled request and separate recovery approval remain
outstanding. This is completed source correction and compile evidence, not current
Unity test, native store or device verification. Earlier R2 mandatory-release language
is superseded by the corrected policy above.


## R2 recovery — optional verification locally verified (2026-10-05)

The approved recovery fixes only the two existing tests and restarts Unity; it does
not restore the withdrawn mandatory-verifier policy. Catalog verification resolves
the configured entitlement product by ID rather than fixing the Catalog size/order.
The cancellation test awaits the operation without blocking Unity's synchronization
context and retains subsequent fulfillment/confirmation assertions. Production assets
and unrelated source are preserved.

Seven affected assemblies compile with zero diagnostics. Fresh Unity request
`57b6cff17aec43fd8f07283c1e924574` at source hash
`5809b37661cb83fe749cd3a47b1b54e2c572375dda53929490425de2eaa0747c`
passes **82/82**, zero failed, skipped or inconclusive, zero compiler errors/warnings.
Exact NUnit fixture totals: startup 2, Game fulfillment 9, Game composition 4, Shop 5,
configuration 4, Editor workflow 17, module composition 5, product references 3,
service contracts 10, service behavior 7, value contracts 9, verification contracts 7.
Current source identity and request-marker cleanup are confirmed. This supersedes
the earlier stalled-run and pending local-verification status, without claiming
real purchases, native restore, backend trust, production UI interaction or device
performance. Verification remains optional; missing optional verification is not
a release blocker. R5 CI and R6 complete API reconciliation remain outstanding.


## R6A — Save read contracts (2026-10-05, bounded verification)

Approved scope `742952f2ac0767f3210a7187f5d3bdc69da01809873bd880254e7209440d7da0`.
Read-only probes against the previous source reproduced a null-envelope
`NullReferenceException` with a replacement serializer, and `NotFound` from both
TryLoad APIs despite cancellation during a missing storage read. The existing Unity
serializer rejects null itself, and PlayerProgress also checks cancellation after
loading; these findings do not establish observed player data loss.

`SaveService.TryLoadAsync` and `VersionedSaveService.TryLoadAsync` now check
cancellation before storage and after its awaited result, including missing data.
Versioned envelope unpacking rejects a null deserializer result through the existing
Corrupted result path. No format, write/commit policy, persisted identifier or public
signature changed. Storage exceptions continue to propagate.

The new 17-case `SaveReadContractTests` fixture composes services through public
`SaveModule`, with independent storage/serializer fault controls. It covers missing
data, pre-cancellation, cancellation across an incomplete read with/without data,
null/invalid deserialization, storage failure, successful retry, read-only side
effects, and raw/v1/v2 migration compatibility. The test assembly adds only a Core
reference. Production saves, settings, provider assets and unrelated work are preserved.

Validation: ten affected Save/PlayerProgress/Game assemblies compile cleanly. Unity
request `380f72d706f44260ac551db296cef8f2`, exact source hash
`4b78f856229f348e0f25dce48eaf953af65bf623724a96b4f101ff4d1a1309d6`,
passes **96/96** with zero compiler errors/warnings, failures, skips or inconclusive:
Save read contracts 17, Save key authoring 12, local PlayerProgress session 58, and
whole-game cloud restore integration 9. Current source identity and cleaned request
markers match the NUnit result. These are isolated local tests, not real provider
requests or power-loss/device evidence.

Resume: R6A closes only the two read-boundary findings and their regression cases.
Save remains Inventory Pending for whole-surface reconciliation; storage crash
recovery, broader migration/lifecycle and remaining API mapping still require bounded
review. R5 CI host remains undecided. Keep IAP verification optional and capacity work
deferred; do not infer whole-project completion from this local pass.


## R6B — Recoverable Save keys and migration bounds (2026-10-05)

Approved scope `5dc542ff9d8994033b44dd4c6fdfbbfe98b97bcbc4f55f9e00a5bf0b7f91ec32`.
Before-source isolated probes showed that backup-only keys were absent from inspection
even though ReadAsync restored their committed bytes, and migration registration
accepted int.MaxValue -> int.MinValue through unchecked integer overflow. Neither
probe establishes data loss in a production game session.

ListKeysAsync now returns the ordinal-sorted union of destination and backup keys,
with duplicates removed. It ignores temporary-only and unrelated files and leaves
all file recovery to the existing read/write/exists owners. Migration registration
rejects negative targets and a maximum-int source before arithmetic, retaining the
valid int.MaxValue - 1 -> int.MaxValue boundary. No public signature or save format
changed; no runtime UI or filesystem abstraction was added.

Two fixtures add 30 cases: SaveStorageRecoveryTests (17) composes the real Unity
adapter in an isolated, uniquely named SaveConfig directory; SaveMigrationContractTests
(13) uses public module contracts for validation, chain ordering, missing-chain retry,
null results and newer-schema handling. File tests verify backup visibility without
mutation, recovery precedence, orphan temporary rejection, replace/reopen, existence
recovery, scoped deletion, pre-cancellation and repeated-disposal rejection.

Final Unity request `8b52510112194857a8425fbf024acc4d` at exact source hash
`81b56e2e7a58a7c9666b4f73f1242e72cef76cc9a17401571020445af621850f`
passes **126/126**, zero failed/skipped/inconclusive and zero compiler diagnostics:
storage 17, migration 13, read contracts 17, Save authoring 12, local PlayerProgress
58 and whole-game restore 9. Ten affected assemblies compile. Current NUnit/source
identity and marker cleanup are verified. Source authoring has no new findings;
the existing multiple-top-level-types warning in SaveMigrationRegistry is preserved.

This proves prepared interrupted-file states on the local Editor host, not power-loss
durability, actual I/O fault injection during File.Replace/fallback, queued shutdown
races or device behavior. Save's complete API reconciliation remains open. Next review
should map the remaining write/cancellation/disposal ownership and outstanding file
failure evidence; do not expand to a new storage abstraction without a concrete need.
R5 CI host remains undecided; IAP verification remains optional and capacity work deferred.


## R6C — Save shutdown ownership and write-failure recovery (2026-10-05)

Approved scope `a88d9b03ae7dde1e4e7010f602339bc9b6d6d4f7cc2535e6354b7d0394bd5b23`.
Before-source probe: 10,000 simultaneous Dispose pairs produced 11
ObjectDisposedException failures. The volatile check/set allowed more than one
caller to cancel/dispose the shutdown source. An atomic exchange now elects one
disposal owner; operation rejection uses a volatile state read and source cleanup
is in finally. Dispose still signals cancellation without blocking the Unity main
thread or disposing a semaphore that an owned operation may need to release.
The same 10,000-pair temporary probe reported zero failures after the fix; this
stress evidence is not an exhaustive scheduler proof.

SaveStorageRecoveryTests adds 17 cases: one concurrent-disposal stress case with
256 independently composed lifetimes, 14 queued-operation caller/shutdown
cancellation cases across inspection/read/try-read/exists/write/delete/delete-all,
and two write-error/retry cases. Tests hold the existing private semaphore only
to control scheduling, then invoke public APIs; no production hook was added.
Filesystem obstacles at temporary/backup paths cause a write error while preserving
exact prior bytes, then allow retry/reopen after removal. Fixture data is isolated
and cleanup remains in teardown. No production save, config, UI or API changed.

Ten affected assemblies compile cleanly. Final Unity request
`6bce8f27c50143cb859accd35193adad`, source hash
`c2e6fabbe0a742d8f8f616192f162e3ea8de30394702713c5976b25e7d5bc932`,
passes **143/143**, zero compiler errors/warnings, failures, skips or inconclusive:
storage 34, migration 13, read contracts 17, Save authoring 12, local PlayerProgress
58 and whole-game restore 9. Exact NUnit/source identity and marker cleanup match.
Authoring, GUID/meta and diff checks pass; unrelated files are preserved.

Boundary: queued-operation cancellation is deterministic; the simultaneous-dispose
case is stress coverage. These checks do not establish shutdown timing inside an
already executing native commit, all File.Replace fallback faults, power-loss
durability or device behavior. Save remains incomplete for whole-API reconciliation.
Next resume should reconcile the remaining member-to-evidence map before inventing
new abstractions; retain those external/fault-injection gates explicitly. R5 CI and
full R6 reconciliation remain open, with optional IAP verification unchanged.


## R6D — Save service and envelope verification (2026-10-05)

Approved tests-only scope
`c046ae65b9882cd91dce07fe50aee6ae602caf6a389015517a0fe4bad83c4c68`.
No runtime implementation, public signature, format or production asset changed.
The owning PublicApiSnapshotQuery returned 77 historical Save entries; the snapshot
omits the current ISaveInspection surface and was used only as navigation, not as
a fresh complete inventory. Current source and dated R6A-D fixtures own the claims.

SaveServiceContractTests adds 20 cases through real UnitySaveModule composition:
DTO roundtrip, optional versus required missing load, exists and scoped deletion,
invalid keys, null values, pre-cancellation, Unity serializer nested/array/Unicode
fields and malformed/null/empty inputs, configuration validation and missing inputs.
SaveEnvelopeContractTests adds 10 cases for the actual v2 envelope/checksum, altered
payload, missing/wrong checksum, invalid Base64/JSON, unsupported format, negative
schema and empty payload. Failed loads preserve exact stored bytes; invalid saves
retain the prior envelope. Existing legacy/migration evidence is reused.

Final request `b906e5e0f0ac4d9ca367222465f8dc86` at source hash
`6617b803a8ccb30d109624086aca251b2eae39766279bf5896bc0f1aa50e5856`
passes **173/173**, no compiler errors/warnings, failures, skips or inconclusive.
Fixture totals: service 20, envelope 10, storage 34, migration 13, read 17, Save
authoring 12, local PlayerProgress 58 and whole-game restore 9. The changed test
assembly compiles separately. Exact NUnit/source identity and marker cleanup match.
An AppLovin update offer temporarily blocked the Editor; Not Now was selected. The
analytics window remained visible, but the runner completed without further action;
no SDK update or analytics consent is part of this slice.

This closes the selected service/serializer/envelope evidence gap without a runtime
fix. It does not close complete member-level inventory, legacy public result-constructor
semantics, production Save Manager/Inspector interaction, native fallback fault
injection, power-loss durability or target-device gates. Next resume should consolidate
the remaining inventory and Editor adoption evidence before declaring Save complete.
R5 CI and project-wide R6 remain open; optional IAP verification remains unchanged.


## R6E — Editor deletion and recovery artifacts (2026-10-05)

Confirmed defect: SaveEditorDataUtility previously enumerated `.save`, `.save.bak`
and `.save.tmp`, while UnityFileSaveStorage recovers from `.save.backup`. An
isolated probe using the production utility and storage (with Unity configuration
and Editor API stubs) reported zero discovered/deleted files, then recovered the
old payload through the runtime. This proves the file-processing defect, not the
sole cause of the user's earlier cloud/local discrepancy.

The approved repair centralizes existing suffix constants in SaveConfig and uses
those definitions in runtime storage and Editor import/deletion. Delete All and
toolbar Clear Saves/Clear All Local Data now include runtime backups, legacy
backups, and Editor import artifacts. Single-slot deletion removes only the exact
key's artifacts. Enumeration no longer collapses case-distinct physical files.
Deletion rejects busy Editor states; existing confirmations and error handling
remain. Save Manager caches the complete artifact count during Refresh so Delete
All remains available when only recovery files exist, without scanning on repaint.
Persisted names, envelope format, cloud behavior and PlayerPrefs policy are unchanged.

Validation: all ten affected assemblies compile. Final Unity request
`76beded189334753acedbf10c01d90db`, source hash
`313554e6b1832b332a6a0277197b84a70e3597c0bcde3ed211d1451ce54c2081`,
passes **188/188** across nine fixtures with zero compiler errors/warnings,
failed, skipped or inconclusive cases. SaveEditorDeletionTests contributes 15 cases:
each recognized artifact, reopening runtime after deletion, exact-key/other-key
isolation, unrelated and nested files, invalid keys/configuration, repeated/missing
cleanup, physical case variants, and the production Manager's refresh snapshot.
Exact source/NUnit identity and automation cleanup are verified. Test data uses
isolated temporary configurations/directories; no actual player data was cleared.

Boundary: direct mouse/confirmation interaction in the production Manager and
toolbar remains unverified. The Manager fixture exercises its actual refresh
method and snapshot, not GUI input. Filesystem permission failure, native power
loss, external provider and device durability are not newly established. Save
remains Inventory Pending; this is a bounded deletion repair, not full module
completion. The existing multiple-top-level-types authoring warning in
SaveManagerWindow is unchanged and outside this behavioral repair.


## R6F — Save Manager import retry safety (2026-10-05)

Confirmed defect: CopyAtomic deleted the sole `.save.editor.backup` before copying
the selected source. An isolated executable using the unchanged extracted method
reproduced FileNotFoundException with neither primary nor backup surviving. This
is method-level filesystem evidence, not a native file chooser interaction test.

The repair stages source bytes before touching committed/recoverable data. A
source-copy failure preserves both the current primary and any recovery backup.
After staging, a current primary remains authoritative and becomes the rollback
backup; a sole Editor backup stays available until replacement commits. Failed
commit attempts preserve or restore recovery data without trying to move it over
a directory obstacle. Temporary cleanup no longer deletes recovery backups merely
because a destination exists. The existing suffixes and file formats are unchanged.

Replacement confirmation now recognizes primary, runtime backup, Editor backup
and legacy backup files. Preparation performs no directory creation or recovery.
The actual import revalidates configuration, key and Editor busy state after the
modal decision, rejects a changed target, then creates the directory and commits.
Cancel branches precede filesystem mutations. This preserves source-defined UI
behavior; native dialog interaction has not been executed in this slice.

SaveEditorImportTests adds 19 cases covering missing/unreadable source with a
primary or sole backup, retry and exact binary payloads, blocked destination and
backup paths, self-import, all replacement artifact kinds, read-only preparation
and invalid configuration/key rejection. Final request
`9b24d16c1f704db2bbbe98375a975bd6`, source hash
`e25a792b6d04ebe5f8827077b1096dc464dc2deb7b0ab30e6519049261c6d8f0`,
passes **207/207**, zero compiler diagnostics, failures, skipped or inconclusive.
Save Editor, Save tests and Game Editor compile. Exact current-source NUnit and
request cleanup pass; test files are isolated and actual player data is untouched.

Direct dialog/click behavior, forced process termination, device durability and
arbitrary permission/rollback failures remain outside this evidence. Multi-file
transactions are not guaranteed atomic across process death. Export behavior and
runtime/cloud policies are unchanged. The legacy multiple-top-level-types warning
in SaveManagerWindow remains outside scope. Save remains Inventory Pending.


## R6G — Save inventory reconciled; evidence gaps retained (2026-10-05)

Save moves from **Inventory Pending** to **Evidence Mapping**. The canonical
public API ledger now identifies all 88 entries (19 public types): 61 Systems.Save,
17 Platforms.Unity.Save and 10 Save.Editor. Every entry has its assembly, fully
qualified declaring type, kind, exact scanner signature and bounded evidence/gap
classification. Type declarations, implicit constructors and passive fields are
not counted as independent tested workflows. Public methods on internal types
are excluded from this public inventory.

Read-only preparation used the owning CompiledApiScanner against three freshly
compiled current-source assemblies, with a temporary .NET 6 Order-to-OrderBy
compatibility extension. Imported DLL timestamps alone were insufficient; the
historical 77-entry snapshot is not current authority. The ledger records source
and assembly hashes and surface SHA-256 `1d4929dc7d7a94982a72f66b2b93a6ab41cfa9a8c3649ee9c724cd12160a3bad`.
No global machine snapshots or repository tooling changed.

R6A-F behavioral evidence is reused. The latest bounded regression run remains
207/207 in request `9b24d16c1f704db2bbbe98375a975bd6`; it is not a new or
complete 88-entry verification run. Remaining gaps explicitly include
SaveKeyGenerator behavior, the legacy SaveLoadResult constructor, native drawer
and Manager interaction, persistent asset/Undo workflows, import/export dialogs,
native fault injection and device/process-loss durability. Save is not complete.

This approved slice changes only this review and the coverage ledger. Mapping
cardinality/uniqueness, evidence labels, governance, diff and preservation checks
are required; no code edits, new tests, Unity actions or repeated compilation.
Next choose a bounded missing consumer/Editor workflow, or defer host/device gates
explicitly before moving to another module. Project-wide R6 and R5 remain open;
optional IAP verification stays unchanged.


## R6H — Save Key behavioral and drawer interaction evidence (2026-10-05)

Tests-only slice; no production behavior or public API changed. Added 12 generator
contract cases and three real drawer interaction cases. An isolated EditorWindow
renders the attributed serialized property via EditorGUI.PropertyField and sends
mouse/key events through production controls. Tests verify Generate, rename draft
isolation, invalid Save rejection, Cancel, valid Save, Undo/Redo and disabled
multi-target authoring. Generated names cover PascalCase/acronyms, digits,
separators, Unicode, unusable names, repeatability and culture independence.

The initial 220/222 run exposed an incorrect test assumption about Unity's Undo
label, not a failed data-restoration assertion. The fixture now recognizes the
actual serialized-property Undo group and isolates its own group; all value
assertions remain. Final request `1dda109dd6cb4089b0ad162fc8dd3c00` at source hash
`292bd68a99ff6094642737595e0898370a3bd0f31e43e29c6274950e37530852`
passes **222/222**, zero compiler diagnostics, failures, skips or inconclusive.
Test compilation, exact-source NUnit, cleanup and authoring checks pass.
The canonical 88-entry mapping updates J/K evidence only; Save remains Evidence
Mapping rather than complete.

Test-owned windows/objects are disposed, previous Selection/focus restored and
Undo cleanup is object-scoped. No production asset/data is changed by the fixture.
One already-dirty External Dependency Manager project settings file changed
concurrently; it was retained untouched by the agent, and excluded from any
all-files-unchanged claim. No SDK preference or analytics setting was deliberately
modified in this slice.

Remaining: real Inspector and persistent asset workflows, live Play Mode guards,
visual caret/selection acceptance, legacy result constructor evidence, Save Manager
native dialogs, device and interrupted-process durability. Drawer test-host input
is stronger than helper geometry but does not close those different host gates.


## R6I — Save Key persistence through RemoteConfigConfig (2026-10-05)

Tests-only consumer slice: four new cases verify generated/renamed CacheKey values
and persisted Undo/Redo outcomes on an actual RemoteConfigConfig asset. Each
roundtrip saves only the fixture asset, unloads it, forces synchronous reimport,
and checks serialized bytes' interpreted field value, public CacheKey, Validate
and stable GUID. Changing the object's display name does not regenerate its key.
This complements R6H drawer input evidence without claiming native Inspector
interaction on a persisted asset.

Setup refuses an occupied disposable asset/meta path. Teardown checks ownership
and removes only the fixture asset; final checks confirm both asset and meta are
absent. No global SaveAssets/Undo clearing or production asset edits are used.
The only assembly additions are test dependencies on Save.Editor and EditorUi.

Final request `3e62eaec2f8d4df183ffd508e3ea38e1` at current source hash
`349ced9b22c22b421c170963da166de30df742b82684fe03b62e9c05cefdc1e1`
passes **183/183** Save and RemoteConfig cases. Compiler diagnostics, failures,
skips and inconclusive counts are zero. The affected test assembly compiles;
source/NUnit identity, automation markers and disposable asset cleanup pass.
The test group differs from R6H's 222-case Save/PlayerProgress/Game group; no
unexecuted fixture is promoted by this result.

No production fix was required. Save and RemoteConfig remain Evidence Mapping.
Still separate: native Inspector/asset-authoring interaction, actual asset-file
rename, application restart, Play Mode transitions, legacy result-constructor
evidence, migration of stored player data when its key changes and device/provider
checks. No new out-of-scope changes were observed during this slice.


## R6J — RemoteConfig notification recovery after output failure (2026-10-05)

Classification: verified project contract behavior. Topics: RemoteConfig, Changed,
output application, retry and session overrides. Scope: RemoteConfigService and
its existing shared commit path. Claim state: verified; confidence: high for the
controlled service workflow, with no live provider, UI or device claim.

Current remains committed before runtime output application, preserving cache and
snapshot semantics. Previously a failed applier left Current updated but emitted
no Changed event; a successful identical retry compared against Current and lost
the notification permanently. The service now compares values against the last
notified snapshot, initialized to defaults, and advances that baseline only after
successful output application and before dispatch. Failures stay observable;
repeated unchanged success does not notify again. Returning to the prior notified
values after an unannounced failed change produces no spurious change event.
No public signature, subscriber-exception policy or persistence policy changed.

Five new regression cases cover one/repeated apply failures followed by refresh
recovery, override set/clear recovery, ordering after output application, duplicate
suppression and return to previously notified values. The original source probe
changed from zero notifications after successful retry to one. Final Unity request
`e01abeabf2224220803aafa454ad2f2a`, source hash
`d85090ce96b4402e6a76e04d5a4aa93c30c3dd58bfafa9281568f2c8b7077d2d`,
passes **188/188** Save and RemoteConfig cases, including 16 service cases.
Compiler errors/warnings, failed, skipped and inconclusive counts are zero.
Ten affected/downstream assemblies compile. Current-source/NUnit identity and
request/fixture cleanup are verified. Authoring passes with one pre-existing
multiple-top-level-types warning in the legacy service test file. All 4,118
outside-scope files retain their baseline hashes; 2,101 asset GUIDs are unique.

Verification date: 2026-10-05. Freshness basis: current production/test source hash,
controlled before/after probe and exact-source NUnit output. Invalidate this
conclusion if commit serialization, output application, notification comparison,
override composition or dispatch ownership changes. Provider SDK integration,
player-facing output consumers, shutdown races and subscriber exceptions are not
newly verified by these cases. Save/RemoteConfig remain Evidence Mapping, and
project-wide R6 and R5 remain open.


## R6K — RemoteConfig cancellation and cache boundaries (2026-10-05)

Classification: verified project service-contract evidence. Topics: cancellation,
refresh serialization, cache persistence and disposal. Scope: existing
RemoteConfigService, exercised through nine added cases in its owning fixture.
Claim state: verified; confidence: high within the controlled service host.

Verified outcomes: pre-canceled refresh does not access dependencies; cancellation
of a waiting refresh preserves the active owner and permits later refresh;
a provider returning after cancellation cannot save, apply or notify; caller
cancellation immediately after successful cache persistence still completes
commit/output application and a fresh service reads the same values. A failed
cache write accompanied by cancellation leaves defaults and no persisted data.
Without cancellation, cache write failure leaves remote values usable and reports
LastError; a subsequent successful refresh clears the error and persists values
without duplicate Changed notification. Repeated disposal is harmless and later
refresh, set-override and clear-override calls reject mutation.

The tests use controlled completion gates and in-memory storage; a five-second
cancellation deadline guards against a hung test, rather than scheduling the
scenario by sleep. Independent service readers verify storage outcomes. No runtime
source, public signature, provider SDK or production asset changed.

Validation: affected RemoteConfig.Tests assembly compiles; Unity request
`73ffe92c67b946e69fd1ff2eb72392a3`, exact test-source hash
`6c2ea7e7978ba45c2c282407141c091bec508f85340fe5b32d908cec2ab8fb52`, passes **197/197**
Save/RemoteConfig cases, including 25 service cases. Compiler errors/warnings,
failures, skips and inconclusive counts are zero. NUnit identity, automation and
fixture cleanup pass. All 4,119 outside-scope files retain their baseline
hashes, including runtime source; 2,101 asset GUIDs are unique. Authoring
passes with the existing multiple-top-level-types warning in the legacy fixture.

Verified at 2026-10-05; freshness basis: exact test-source NUnit identity and
unchanged runtime-source hashes. Revalidate if refresh serialization, cancellation,
cache commit/apply ordering, disposal or override guards change. These tests do
not establish real filesystem durability, process interruption, provider SDK
cancellation or device lifecycle. No new production defect was found in the
covered cases. Save/RemoteConfig remain Evidence Mapping; project-wide R6/R5
remain open.


## R6L — RemoteConfig output error recovery through overrides (2026-10-05)

Classification: verified project service-contract behavior. Topics: RemoteConfig,
LastError, overrides, provider/cache diagnostics and output recovery. Scope:
RemoteConfigService shared commit path. Claim state: verified; confidence: high
for controlled service behavior, not native UI or provider/device integration.

The original source probe reproduced a successful override retry with applied
value 10 and one Changed notification, but LastError still reporting output
failure. Overrides had passed LastError back into the commit as its source error.
A separate private base-snapshot error now retains provider/cache diagnostics;
override commits reuse that diagnostic instead of recycling an output failure.
A failed applier still exposes its failure; successful reapplication restores
the base diagnostic or null. A later successful refresh clears resolved source
errors. No public signature, persistence, notification, cancellation or disposal
policy changed.

Six new cases cover refresh-output failure recovered through set/clear override,
and preserved provider/cache errors across both override operations, followed by
source recovery. Two existing set/clear cases now assert repeated failure remains
visible and repeated successful retry has no stale LastError. The probe now
reports the same applied value and notification count with no error.

Ten affected/downstream assemblies compile. Unity request `4e8eb137932449d29a67fbabbaf004b7`,
current production/test source hash
`950fa5671fc3b090db14bc2d243ab7b9309c78817e5bdaf4088549ec06615d67`, passes **203/203**
Save/RemoteConfig cases, including 31 service cases. Compiler errors/warnings,
failures, skips and inconclusive counts are zero. Exact-source NUnit and automation
and fixture cleanup are verified. All 4,118 outside-scope files retain their
baseline hashes; 2,101 asset GUIDs are unique. Authoring passes with the
pre-existing multiple-top-level-types warning in the legacy test fixture.

Verification date: 2026-10-05. Freshness basis: exact-source NUnit identity and
before/after source probe. Invalidate if base diagnostic ownership, override
serialization, commit/application ordering or error publication changes.
Runtime Debug reads LastError, but physical UI interaction was not tested.
Provider SDK/device behavior and subscriber exception policy remain separate
boundaries. Save/RemoteConfig remain Evidence Mapping; project-wide R6/R5 remain
open.


## R6M — Cloud confirmation through the real application route (2026-10-05)

Classification: verified project Play Mode integration. Topics: player progress,
cloud restore consent, Init route, settings, session ownership and scene lifecycle.
Scope: the extended ApplicationStartupFlowTests startup scenario. Claim state:
verified; confidence: high for the controlled-cloud/application-route boundary.

The existing startup UnityTest now installs a transient PlayerCloudConfig and test
cloud through PlayerAccountInstaller before Persistent services are constructed.
The real PlayerCloudRuntime, GamePlayerCloudProgressService, shared progress and
settings services, and IApplicationRouteRestart participate. Authentication and
cloud transport are controlled test adapters; no real login or UGS write occurs.
No runtime API, production scene, prefab or configuration asset changed.

After the previous local-load scenarios, the test enters Gameplay and supplies a
cloud candidate with distinct language/audio settings, mission sequence 12 and
reward balance 250. CheckAsync leaves the original session/language/data in place
and exposes AwaitingLoad. ConfirmLoadAsync then exercises the real reload owner,
replaces the session with the player profile, returns through configured
InitialRoute, unloads Gameplay and restores the expected settings and game values.
Shared progress/settings/scene services retain their identities. The old session
rejects BeginEdit and its old draft cannot commit through the shared owner. Cloud
state is Ready/save-capable, with no upload during restore. Existing startup,
local-load, transition, shutdown and scene-unload assertions remain in place.

Validation: UnityArchitect.Game.Tests compiles. Exact startup request
`41b5e305281c430889f322491c3fa200` at source hash
`7aac675acf733fccf4380c89378d7538cc8492e6d30a310e1e9977b7b0a42899`
passes **1/1**, zero compiler errors/warnings, failures, skipped or inconclusive.
This is an Edit Mode UnityTest which explicitly enters and exits Play Mode;
the bridge's EditMode label does not mean scene behavior was mocked. Exact NUnit
identity and cleared automation markers are verified. Test teardown shuts down
application services, destroys transient configs and restores playModeStartScene;
existing runner-scene and SessionState restoration assertions pass. The fixture's
unique isolated save directory remains as evidence under its established policy.
All 4,119 outside-scope files retain baseline hashes; 2,101 asset GUIDs are unique.

Verified at 2026-10-05. Freshness basis: current test source, successful production
composition/route assertions and unchanged outside-scope runtime hashes. Invalidate
if account composition, progress reload ownership, settings synchronization,
route restart, scene lifetime or fixture isolation changes. This closes the gap
between controlled cloud confirmation and real route reload for these data types.
It does not establish physical UI interaction, SDK authentication/transport,
OS-process restart, all registered data types, faulted real scene transitions,
or target-device behavior. Those remain separate gates; R5/R6 remain open.


## R6N — Account popup cloud controls through EventSystem (2026-10-05)

Classification: verified project Play Mode UI integration. Topics: account popup,
cloud consent, manual save, route restart, pointer dispatch and test readiness.
Scope: extended isolated ApplicationStartupFlowTests startup scenario. Claim state:
verified; confidence: high for the rendered Editor Play Mode host with controlled
cloud/authentication; physical touch and real SDK transport remain unverified.

The scenario opens Settings and Account through the production Button controls,
then requests cloud load, chooses Later, requests again, confirms, reopens Account
and manually saves an edited mission checkpoint. Each click is dispatched in the
PlayerLoop after EventSystem raycast verifies the top hit belongs to the target;
it does not invoke Button.onClick or presenter events directly. Test scrolling
positions controls within the viewport, so this is not a drag/scroll-gesture claim.
The production presenter, view, cloud runtime and real route owner are composed.

Assertions verify signed-in provider choices are hidden, load confirmation blocks
save, Later preserves local checkpoint/session with no upload, same-account import
advances revision and matches the cloud snapshot, and the old popup leaves the
active route. Reopened controls hide confirmation and enable save. An edited
mission checkpoint is uploaded exactly once with durable acknowledgement; a later
unchanged save sends no additional upload. Existing R6M data and route assertions,
startup/local-load and shutdown assertions remain part of the single scenario.

Initial failures exposed two fixture assumptions, not a confirmed production bug:
a popup can be active while its opening transition still disables input, and
same-account cloud import reuses the session object while advancing revision.
The test now waits for actual interactability and verifies import revision,
snapshot identity and restored UI state rather than requiring a new object.
The intermediate timeout/identity assertion are superseded only for this corrected
scenario. No runtime behavior was changed to satisfy the test.

Validation: Game.Tests compiles; final request
`90f393ee9f1041a18219c0e54718fad8`, exact test-source hash
`b0d3f7ef61f27991ee73193dec53618e0ee95f8d58ed61f04ec130d1e6ed90ae`,
passes **1/1**, zero compiler errors/warnings, failed/skipped/inconclusive results.
This Edit Mode UnityTest explicitly enters/exits Play Mode. Exact NUnit/source
identity, automation marker cleanup and fixture restoration pass. The unique
isolated save directory is retained under the existing fixture evidence policy.
All 4,119 outside-scope files retain baseline hashes; 2,101 asset GUIDs are unique.
Authoring, architecture Doctor, governance and diff hygiene pass.

Verified at 2026-10-05; freshness basis: exact-source host result and unchanged
runtime/prefab/config hashes. Invalidate if popup/presenter binding, serialized
controls, action semantics, UI navigation, route restart, import ownership or
fixture isolation changes. This does not verify interactive provider login,
physical pointer/touch delivery, device layout, real UGS/store services, process
restart, or performance. R5/R6 remain open; no module completion is claimed.

### R5A — Source-only local and CI gate (2026-10-05)

Implemented the approved local source gate in
`Tools/UnityArchitect.Validation/check_source.py`, with the same entry point in
`.github/workflows/source-checks.yml`. It checks the project/profile, owned source
assembly coverage and references, dependency order, project-owned Assets metadata,
all Assets metadata GUID collisions, package catalog, governance, and five Python
suites. Assembly graph rules are shared with Architecture Doctor. Doctor still
rejects missing/stale compiled evidence; source-only inventory explicitly leaves
compiled counts unknown. External named assembly resolution and embedded-package
asset metadata are outside this source gate; see the tool README for ownership.

Validation: the working tree and an isolated snapshot of current tracked and
non-ignored untracked source, without Library, pass the gate. **207/207** tests
pass: architecture 134, automation 12, packaging 44, documentation 5, validation
12. Isolated fixtures reject dangling/invalid references, reverse dependency
order, missing metadata, duplicate GUIDs, malformed/missing/incomplete profiles,
and failed or unavailable child commands. A regression test confirms source
success cannot bypass Doctor's missing-manifest failure. No Unity source or
production asset was modified to inject failures.

The workflow parses as YAML and uses pull_request/workflow_dispatch, an explicit
Python 3.12 runtime, read-only contents permissions, no path filters, no persisted
checkout credentials, and full official action commit pins. Pin provenance was
checked against the upstream actions/checkout v4 and actions/setup-python v5 tag
refs. Local workflow structure review does not establish hosted execution.

R5 remains open for a real GitHub Actions run and required-check enforcement.
Unity compilation/tests, the .NET 9 PublicApi scanner, real provider/device
workflows, and semantic hardcode/extensibility/API review are separate gates and
were not performed by R5A. No SDK installation, remote settings change, push, or
workflow dispatch was performed. Invalidate this source result when the gate,
profile, source, catalog, governance rules, or test inputs change.


## R6O — Cancel live uploads before send acquisition (2026-10-05)

Classification: verified project contract and controlled Game integration. Topics:
PlayerProgress, unsubmitted upload recovery, cancellation, atomic ownership and
local persistence. Scope: the live submission capability, journal/typed session,
Game cloud coordinator and existing diagnostics. Claim state: verified; confidence:
high within the controlled local host; remote delivery and process restart recovery
of an uncertain upload remain unverified.

Before this change, a provider rejection or exception before TryAcquireSend still
left the durable MayHaveSubmitted marker, preventing further cloud saves. The new
TryCancelUnsubmittedUploadAsync API validates the live session/capability, competes
atomically with send acquisition, and clears pending state only after revocation
and successful local persistence. It preserves the newest checkpoint and existing
cloud baseline. Failed persistence retains the revoked capability for local retry.
An acquired capability returns false; null, foreign, restored, completed or closed
ownership is rejected. No serialized schema or existing API signature changed.

Game uses that API after a failed write attempt. A cleared unsent attempt becomes
Unavailable so a fresh check precedes another user save; it is not a successful
upload. Failed cleanup retains Recovery and blocks account changes. Recovery retries
local cleanup and observation only, never the network send. Primary write diagnostics
remain intact, and cleanup failures have their own LocalPersistence stage. Existing
Unknown handling remains intact for acquired or restored uncertain submissions.

Validation: six affected assemblies compile, and final Unity request
`95808b0b3d3e4de38921049f7b35845a` passes **258/258** across journal, typed session,
Game cloud progress/diagnostics, auto-save, account presenter and account service.
Exact source hash: `80088dc88b3767b278b136562e8e38713a3599bdad3fce1b84b7b9027e985a4f`.
Twenty new cases cover initial/update pre-send rejection, exception/cancellation,
send-versus-revoke races, persistence failure/retry, newer durable/dirty gameplay,
foreign/restored/closed capabilities, unchanged acquired-upload protection, and
sanitized primary/secondary diagnostics. Compiler errors/warnings, failed, skipped
and inconclusive counts are zero; exact NUnit/source identity and marker cleanup
are verified. The first run passed 257/258 because one new local-session test
incorrectly expected ObjectDisposedException where the existing contract throws
InvalidOperationException. The corrected expectation passed; runtime exception
semantics were not changed to accommodate the test.

Freshness basis: current-source Edit Mode NUnit through production session and
Game coordinator code with controlled providers and isolated storage. Verified at
2026-10-05; invalidate if submission ownership, journal persistence, coordinator
recovery, account gating or fixture dependencies change. These tests do not establish
physical UI interaction, real Unity Cloud transport, process-kill recovery, provider
settlement after a possible send, or device performance. R6 remains open. GitHub CI
execution/enforcement is deferred by user choice; local checks remain the active gate.

## R6P — recover exact conditional updates after a lost response (2026-10-05)

Classification: verified project contract and controlled integration. Topics:
PlayerProgress, conditional writes, lost responses, recovery and local ownership.
Scope: optional captured-read certification, journal/typed session, Unity adapter,
Game coordinator and existing account Check action. Claim state: verified; confidence:
high for controlled local behavior, not real provider delivery.

A trusted provider can certify an exact pending conditional update using a changed
write lock, the original parent and its own current completed read. Local and typed
ReconcileConditionalUploadAsync acknowledge only the frozen revision and preserve
newer progress, including after journal reopen. Failed local commit retains retryable
Recovery and account-change protection. The coordinator never resends the uncertain
write; ordinary reads without the optional capability do not clear it. Unknown now
shows the existing Check action. Subsequent user saves still validate their baseline.

This explicitly refines the earlier conservative policy only for conditional updates.
Initial creation remains blocked when its result is unknown. A bounded eight-schedule
model found a delayed unconditional-create overwrite counterexample and no such
counterexample for its conditional-update schedules; this is an abstract model, not
a provider implementation proof. Unity adapter tests use scripted transport and the
production codec. Game tests model delayed stale-lock rejection before and after a
newer user save. No backend or provider configuration is required by this slice.

Six affected assemblies compile. Final Unity request `8dc45d2dd2f34088a1363defe39b7745` passes
**331/331** Edit Mode cases with zero compiler errors/warnings, failed, skipped or
inconclusive tests. Exact source hash: `cab6892695fef19a63f7fe45759b32a8e1d177f6c8cd243bfae58d58e70c6d20`.
NUnit: `Library/UnityArchitect/Automation/TestResults/8dc45d2dd2f34088a1363defe39b7745.xml`.

Forty-two new cases cover proof structure, exact identity/base/hash, restored/live
journals, newer dirty/durable data, cancellation, persistence failure/retry, absent
capability, create rejection, incomplete/foreign/stale observations, diagnostics and
account controls. The test group also includes existing adapter, auto-save and
account-service regression coverage. The first run passed 321/331: ten new adapter
fixtures changed only snapshot ID while keeping content identical, so checkpoint
deduplication correctly retained the baseline. Changing fixture content exercised
the intended update; runtime deduplication was preserved.

Freshness basis: exact-source NUnit, production local/coordinator/adapter code with
controlled dependencies and isolated storage. Verified at 2026-10-05. Invalidate
after proof semantics, provider lock guarantees, journal persistence, coordinator
recovery or dependent fixtures change. Real UGS delivery, physical UI/device input,
OS process-kill recovery and device performance remain unverified. R6 remains open;
GitHub execution/enforcement stays deferred in favor of the local gate.

## R6Q — cancel live preparation after begin-submission failure (2026-10-05)

Classification: verified project contract and controlled Game integration. Topics:
PlayerProgress, prepared upload ownership, cancellation and local cleanup. Scope:
local/typed session cancellation API, Game coordinator and diagnostics. Claim state:
verified; confidence: high for this controlled host, not provider/device behavior.

Previously, successful preparation followed by failed/canceled begin left a Prepared
journal with no cleanup API, blocking further saves even though no send capability
had been issued. CancelPreparedUploadAsync now validates the exact live preparation
and serializes cleanup against begin under the journal gate. It persists removal
before releasing ownership, retaining newer local data and the existing cloud base.
Copied/restored, transitioned, repeated or closed ownership is rejected.

Game retains preparation ownership until begin succeeds. Begin failure/cancellation
attempts local cleanup independently of caller cancellation; failed cleanup retains
Recovery and blocks account changes. Local retry never uploads. A fresh check is
required before another user save. Primary begin diagnostics remain available and
cleanup has a separate LocalPersistence stage. R6O/R6P send/recovery guards and
serialized data formats remain unchanged.

Six affected assemblies compile. Final Unity request `20f87a2ecff242e19283b6a9b7b77bb1` passes
**346/346** Edit Mode cases with zero compiler errors/warnings, failed, skipped or
inconclusive tests. Exact source hash: `c1f8f1aeec7a9884dfdbf2d7e122ca23a90edb6319ec9b23f6e6588a3ce553ad`.
NUnit: `Library/UnityArchitect/Automation/TestResults/20f87a2ecff242e19283b6a9b7b77bb1.xml`.

Fifteen new cases cover persistence failure/retry, newer local progress, both orders
of begin-versus-cancel contention, cancellation before entry and at commit, null/
foreign/restored/closed/repeated ownership, typed dirty/durable state and baseline
preservation, initial/update begin failure, canceled begin, Game recovery and
primary/secondary diagnostics. The group retains R6O/R6P and adapter/account/auto-save
regressions. First run: 345/346. The cancellation fixture unintentionally injected
a second failure into cleanup after cancellation skipped the begin write. Separating
that injection from cancellation fixed the fixture; runtime behavior was unchanged.

Freshness basis: exact-source NUnit through production session/coordinator code,
controlled cloud provider and isolated real-file storage. Verified at 2026-10-05.
Invalidate after ownership, journal commit, cancellation, Game recovery or fixture
changes. Restored Prepared recovery, unknown initial cloud creation, real provider
transport, physical UI/device input and OS-kill remain excluded. R6 remains open;
GitHub execution/enforcement is still deferred by user choice.

## R6R — bounded save/load acceptance with real sandbox (2026-10-05)

Classification: verified project workflow with explicitly separated hosts. Topics:
PlayerProgress, real cloud save/load, complete snapshots, account isolation, Settings
and Init route. Scope: existing sandbox A/B and isolated local test installations.
Claim state: verified; confidence: high for the executed scenarios. No runtime
implementation, production configuration, schema or public API changed in this slice.

| Acceptance scenario | Evidence and result |
| --- | --- |
| Initial save and changed save | Production Game coordinator and Unity cloud adapter over real sandbox transport; pass. |
| Full restore with fresh local data | Isolated old local directory removed; new local owner restores every registered section schema/payload; explicit settings and progress values match; pass. |
| Consent/defer protection | Deferring keeps default local language and does not upload; explicit load restores the saved values; cloud write lock unchanged; pass on real cloud. |
| A/B isolation and A restore | SDK restores existing A/B with account creation disabled; B read cannot expose A candidate; A restores same subject and data; pass. |
| Reopen accepted local state | New local owner restores selected player progress, remains Ready and does not ask again for unchanged cloud; pass. |
| Settings/Account controls and Init | Existing real Bootstrap/Settings/EventSystem scenario passes with controlled cloud/auth adapters; genuine route and UI integration, separate from real-cloud test. |
| Data restore/profile lifecycle regressions | Existing data-restore and profile-switch fixtures pass; controlled dependencies and isolated real local storage. |

Real sandbox test: `d5571a3dc0554b88832db0b7f25afa93`, **1/1**, source hash
`a84e55fb3219c210b4b377c4551b1229675f6fbc00971c9ed5cfa3c30b50932a`.
Local/application group: `ac8559d343b541eeb8801e2ad35ac3bf`, **22/22**, source hash
`4e2c9d9709126c189c2e8899ff2bd7a306569e2eacf52a247a05d6688413df76`.
Both requests report zero compiler errors/warnings, failed/skipped/inconclusive tests;
exact-source and NUnit identities are verified. Six affected/dependent assemblies
compile. The external test and the application startup test explicitly enter and
exit Play Mode even though the Test Runner request uses its EditMode fixture host.

The real-cloud fixture uses a test bridge to expose the SDK-authenticated subject to
the Game coordinator and a controlled route replacement callback. It does not prove
provider login-button UI or the full real-cloud route in one end-to-end application
session. Test registry includes settings, mission results/rewards and legacy data;
byte/schema comparison covers every section registered by this fixture. Arbitrary
future game data still requires correct registration and its own acceptance.

One newly created production-prefix candidate remains on sandbox A as retained test
evidence. Existing candidates, historical synthetic keys and account B were not
modified. No cloud deletion was performed. The test refuses an existing candidate
namespace and is not suitable for unchanged automatic reruns. Local deletion was
limited to fixture directories; Save Manager's physical Clear All button and an
actual second device were not exercised. Provider login cancellation, injected real
network packet loss, OS kill, native device behavior and performance remain outside
this acceptance. Earlier controlled cancellation/error tests retain their narrower
evidence. These boundaries are not a reason to expand rare-recovery code indefinitely.

Freshness basis: current-source NUnit, real sandbox SDK/HTTP interaction and separate
real application Play Mode integration. Verified at 2026-10-05; invalidate after
provider semantics, serializer/registration, cloud coordinator, settings capture,
profile ownership or route/UI composition changes. The bounded core save/load
acceptance is closed. R6's full public-API/device campaign remains open; GitHub
execution/enforcement remains deferred.

## G2 Pooling bounded verification — 2026-10-06

Classification: verified local contract/Unity-host slice, not whole-module closure.
Scope: public Pooling composition, controlled Resource/dispatcher with real Unity
GameObjects, and the existing Bootstrap composition/shutdown fixture. No runtime,
public API, config, scene, prefab, package or data changes were made.

- ObjectPoolTests resolves IObjectPoolFactory through PoolingModule: preload
  rollback, callback/cleanup failures, independent consumers, foreign/duplicate
  returns, retained versus active capacity, clear continuation, late return after
  disposal and invalid factory/capacity rejection.
- UnityGameObjectPoolServiceTests resolves public scene composition: initialization,
  active/inactive/fast-path rent, parenting and retention, ownership rejection,
  policy conflict, partial preload, first-create failure/retry, cancellation before
  creation commit and during reuse, external destruction, release-fault continuation,
  shutdown while creation is pending, repeated shutdown and owned-root disposal.
- Existing BootstrapComposition_WhenBuilt_StopsRoutesBeforeSceneAndPool verifies
  actual application composition, shutdown ordering, pool-root cleanup and host
  preservation in its preview-scene host. It uses its existing private diagnostic
  inspection; the new module tests use public registration/contracts only.

| Contract group | Evidence |
| --- | --- |
| PoolingModule.ConfigureServices; IObjectPoolFactory.Create | ObjectPoolTests public composition and two independent consumers |
| IObjectPool counts/Rent/Return/Clear; IDisposable lifecycle | Domain observable ownership, callback/cleanup and late-return scenarios |
| AddSceneScopedUnityGameObjectPooling; underlying registration; ISceneServiceLifetime | Unity setup, initialization, pending-creation shutdown and repeated shutdown |
| PreloadAsync; RentAsync; RentInactiveAsync; TryRent; TryReturn | Capacity/policy, real GameObject activation/parenting, creation and reuse cancellation |
| ReturnAsync; ClearInactiveAsync; ReleaseAllAsync; counts | Return/external destruction, clear, overflow and aggregate-release scenarios |
| Application composition/shutdown integration | Existing Bootstrap composition/shutdown fixture |

The mappings are bounded to exercised signatures/conditions; they do not assert
all overloads, options, busy-state races, constructor/registration failures or every
worker-thread path are covered. Pooling remains Inventory Pending until its full
owned surface and remaining evidence are reconciled. Capacity defaults 100/32 remain
compatible overrideable API defaults; actual Game consumers supply configured values.
No additional runtime/API or Editor/Debug surface is justified by this result.

Unity request `ec625de1c3834430908847e709a596fe` passed **24/24**, no failed/skipped/inconclusive tests,
zero compiler errors/warnings; required Pooling/Game test assemblies were discovered.
Source hash: `8ce1f3875f308633328bc4f51432e052c6c9c329c4f19822a6d9b40d296d00bb`. Exact NUnit XML:
`Library/UnityArchitect/Automation/TestResults/ec625de1c3834430908847e709a596fe.xml`. The two runtime Pooling assemblies and the new test assembly
compiled before import with no diagnostics. Normal Unity Test Runner owns the
Edit Mode host and coroutine lifecycle; this is not a device or Play Mode claim.

Remaining boundaries: full member-level reconciliation, additional justified
busy-state/worker-thread contracts, real Addressables fault behavior and target-device
allocation/frame measurements. Do not rerun this unchanged slice or reopen accepted
save/load merely to increase test counts. Continue G2 with Threading/Scheduling/Time.

Freshness: source-bound exact NUnit/bridge identity, dated 2026-10-06 local time;
invalidate affected evidence after Pooling contracts/implementation, Resource or
lifecycle composition changes. Final hygiene and preservation checks are recorded
in the task evidence pack; no commit/push or external/cloud write was performed.

## G2 Threading/Scheduling/Time bounded verification — 2026-10-06

Classification: verified bounded local contract/Unity-host slice. No runtime,
public API, scene, prefab, configuration, package or player-data changes. Each
fixture resolves the actual implementation through public module composition;
no reflection or friend assembly is used. Existing Game/Play Mode results retain
their original source/host boundaries and were not rerun in this slice.

| Module | Verified contracts and host | Explicit remaining boundaries |
| --- | --- | --- |
| Threading | Public options/module; immediate action/function success/failure; TryPost/Post capacity and post-dispose rejection; pre-cancel action/function; worker-to-main-thread result; FIFO/fault containment; operation budget observed across real UniTask Editor updates; cancellation removes queued capacity; pending invokes fault at disposal; dropped posts and repeated teardown. | Cooperative wall-time budget/device worst-frame behavior; all remaining constructor/registration and race permutations; Player-build/background behavior. |
| Scheduling | Public options/module and injected lifecycle/log/clock; invalid input rejection; scaled/unscaled pause; one-shot/handle state; repeat coalescing and cancellation; callback budget/fairness; CancelTask/Continue failure policies; cancellation of already collected due work; disposal during callback invalidates remaining due work and removes listener. | Actual device delta/pause/resume and performance; additional thread/cancellation permutations and full owned API mapping. |
| Time | Public TimeModule IClock and UnityTimeModule IGameClock; wall/Unix observations and monotonic samples; multiple pause owners/desired scale; preserved external zero and observed external positive scale; unchanged notification suppression and failing-subscriber isolation; invalid scale/worker mutation rejection; frame-value observations; fixed-step preservation; repeated cleanup and conditional entry-scale restoration. | OS clock corrections/background-suspend semantics, target-device timing/performance, and remaining full member/registration permutations. |

Current supported Scheduling modes are only Scaled/Unscaled and require Unity
updates. Earlier realtime wording is classified as unsupported here, not a reason
to add a speculative scheduler API. Clock/backend features own offline deadlines.
Queue and callback limits are immutable options; the scoped Game scheduler uses
its canonical default constant. No new Editor/Debug surface is justified.

Unity normal Test Runner request `d449da453ac94f33b7ac342646ccf7d4` passed **34/34** with no failed,
skipped or inconclusive tests; zero compiler errors/warnings; all three requested
module test assemblies discovered. Split: Threading 13, Scheduling
8, Time 13. Source hash: `9a43fb0355c56c5c1ba455ffe3c0bbd79aeeb40ef4ba535d92d0bcc73e45b0bf`. Exact NUnit result:
`Library/UnityArchitect/Automation/TestResults/d449da453ac94f33b7ac342646ccf7d4.xml`. Six existing domain/platform assemblies plus three new test
assemblies compile without diagnostics before Unity import.

The dispatcher uses the actual Editor UniTask pump and real worker tasks with
bounded coroutine waits; no Unity main-thread synchronous wait is introduced.
Scheduler time is deliberately controlled, not physical frames. Time tests touch
real Unity time globals and restore original scale/fixedDeltaTime in finally;
owned lifecycle and Editor update subscriptions are released. No Play Mode scene,
provider/account/cloud or device operation ran.

Formal Threading/Scheduling/Time status remains Inventory Pending until complete
owned API inventory/evidence reconciliation; this result closes only the finite
contracts listed above. No runtime failure was reproduced. Do not inflate evidence
with unchanged reruns or trivial accessor tests. G2 next: Events/Lifecycle, then
Core/Bootstrap/Resource/Scene integration. G3-G7 retain the whole-project plan.

Freshness: current-source NUnit and bridge identity; verified 2026-10-06 local time.
Invalidate only affected evidence after contract, implementation, lifecycle,
UniTask/Unity host or composition changes. Final source/authoring/GUID/governance,
architecture and preservation results are retained in the task evidence pack.

## G2 Events/Lifecycle bounded verification — 2026-10-06

Classification: verified bounded contract and supported-host slice. No runtime,
public API, Game, scene asset, prefab, configuration, provider or player-data edits.
Current-source normal Unity Test Runner request `6496b87744e84699a9357672f99120bb` passes **26/26**:
22 Events Editor cases, three Lifecycle Editor composition cases and one Lifecycle
UnityTest spanning 15 synchronous host scenarios in one isolated Play Mode session.
No failed/skipped/inconclusive tests; zero compiler errors/warnings. Source hash:
`363cccb137e19147d103f64a32192906c14517b1eabfde3164aa4eaea5b725b3`. Exact XML: `Library/UnityArchitect/Automation/TestResults/6496b87744e84699a9357672f99120bb.xml`.
Five affected platform/Editor/test assemblies compile with zero diagnostics.

Events adds only nested Raise ordering and committed-variable state after a
subscriber exception, including remaining callback delivery. Existing priority,
disposable ownership, session reset, references and Editor type-discovery/helper
coverage passes. Raise is synchronous on the calling thread; no automatic Unity
main-thread dispatch is promised. Asset creation guards/Undo/serialization were
inspected; GUI dialog and Undo interaction are not established by helper tests.

Lifecycle resolves its real implementation through public module/DI composition;
no reflection or friend assembly is introduced. Validation context has no driver,
main-thread rejection does not attach a driver, and explicitly resolving composition
validators eagerly creates one runtime driver. Core ApplicationBuilder.Build alone
does not execute validators: Unity bootstrap owns that resolution.

The supported Play Mode host gate observes duplicate owner rejection with the old
owner intact; all seven event families isolating/logging callback failures;
focus/pause/quitting state committed before callbacks and unchanged signals
suppressed; add/remove snapshot semantics and last-matching delegate removal;
nested dispatch order; disposal during dispatch allowing the current snapshot to
finish while disconnecting future callbacks; repeat service disposal; disconnected
driver reuse without old low-memory callbacks; and actual host destruction disposing
the service before application shutdown. These are 15 scenarios within one test,
not 15 separately discovered NUnit cases. Callback delivery is controlled through
Unity SendMessage; it is not natural PlayerLoop timing or OS-event evidence.

The fixture checks clean loaded scenes before changing state, uses an empty test
scene, and restores its entry scene setup/returns to Edit Mode in UnityTearDown.
Its Editor composition hosts live in preview scenes and release those scenes.
The Unity Test Runner owns outer user-scene restoration, including failure/cancel
cleanup. The accepted host test asserts restoration and Edit Mode return; clean
runner completion adds the outer pipeline evidence. No scene asset is saved by
the fixture and Game bootstrap is not started by its isolated scene.

Earlier harness requests `d4c3368ebd904338bf100beafe57a887` and
`9b0d37d294c54c06bcfbcffcec51ac41` are superseded, not passing gates. The first
mis-assumed Build-time validation and unsupported Edit Mode callback dispatch;
the second exposed that JsonUtility does not preserve SceneSetup properties.
The final fixture explicitly serializes scene fields and handles the runner's
untitled scene setup. Both were harness failures, not demonstrated runtime defects.
The intermediate 25-case Editor pass retains its narrower historical identity.

No new Editor/debug surface is justified. Public priority/description/owner
composition and concrete runtime asset discovery remain extension boundaries.
Technical generation/version values and Unity callback names are implementation
identities; this bounded review found no demonstrated product-policy hardcode.
Short adoption path: create typed Events assets and own/dispose subscriptions;
compose Lifecycle with its declared Logging/Threading dependencies and one host,
then consume IUnityLifecycle with owned teardown.

This finite Events/Lifecycle verification slice is closed. Formal full-module
statuses remain unchanged until complete public API inventory/evidence reconciliation.
Existing Events listener PlayMode workflows, physical OS focus/pause/low-memory/quit,
Editor dialog/Undo interaction and target-device performance remain separate QA
boundaries. No provider/cloud/device operation occurred. G2 next: Core/Bootstrap,
Resource and Scene ownership/composition review; G3-G7 retain the project plan.

Freshness: exact current-source NUnit identity, verified 2026-10-06 local time.
Invalidate only affected evidence after contract, lifecycle, host, Unity/Test
Framework or composition changes. Final authoring/source/GUID/governance,
architecture and unrelated-change preservation remain in the task evidence pack.


## Documentation and configuration authoring audit — 2026-10-11

Classification: source-bound investigation and proposed repair sequence. The user
approved reviewing documentation, hard-coded policy and selectable configuration
references together, and retaining the rules in the canonical authoring standards.
This section records findings, not approval to migrate every affected module.
Earlier review baselines and test results retain their original scope.

Evidence: current module/config/Editor source, all 32 module README headings,
central documentation metadata, documentation exporter check and its five passing
unit tests. No new Unity import, runtime/provider/device test or UI interaction was
performed for this audit. Invalidate individual findings when their named source,
authoring surface, catalog ownership or documentation generation changes.

### Coverage and confirmed findings

The structural documentation survey includes 32 module directories (all have a
README) and 52 central documentation pages. The detailed configuration review so
far covers Optimization, Quality, Authentication, PlayerProgress timing/capacity,
Privacy's app-owned provider, and representative localization and IAP surfaces.
It is not a completed semantic review of every field or API in every module.

| ID | Priority | Confirmed source finding | Proposed repair and acceptance |
| --- | --- | --- | --- |
| DC1 | P1 | All 52 central pages retain the 2026-08-29 snapshot; exporter `--check` stops because the architecture manifest is older than authored C# source. | Refresh owning evidence through its authorized workflow, then export/check. Do not edit generated pages individually or claim current API coverage from old counts. |
| DC2 | P1 | Root README has no usable onboarding navigation; central module index lacks Authentication, PlayerProgress and Optimization. | Add a short entry path and update generator coverage. A reader must reach current setup and limitations without searching source folders. |
| DC3 | P1 | PlayerProgressPlan's opening status says later phases are not started, while later sections record account/cloud integration, whole-game checkpoints and QA deployment. Game README still describes the old independent Settings persistence. Framework README says the Scene adapter depends on MVP, absent from the current Scene asmdef. | Reconcile current summaries and ownership with current composition; label historical decisions. Preserve evidence without presenting superseded instructions as current setup. |
| DC4 | P2 | NewProjectSetup is a generic seven-step outline; source-check CI runs exporter unit tests but not actual generated-document drift checking. | Separate running this project from adopting packages, name setup actions and expected outcomes, and separate source-only checks from fresh Unity-evidence checks. |
| CF1 | P2 | OptimizationPathRule.profileId remains a plain string in OptimizationModels.cs. OptimizationProjectConfigEditor customizes only defaultProfileId and draws pathRules normally. | Reuse profile choices from the same config for each non-excluded rule. Preserve IDs; disable duplicate/empty options; verify config switching, deletion, Undo and excluded rules. |
| CF2 | P2 | OptimizationSizeBudget.platformId remains a plain string even though the window has Add Current Target Budget. | Offer the existing supported platform identities plus wildcard with an explicit advanced/manual path where needed. Preserve existing IDs; do not confuse build-target IDs with provider platform IDs. |
| CF3 | P2 | QualityConfigEditor.DrawQualityLevelPopup assigns an empty string when QualitySettings.names is empty, during drawing. Its preset popup also offers blank/duplicate preset IDs. | Preserve the stored level and show an unavailable state; exclude invalid/ambiguous choices. Verify repaint without mutation, missing levels, duplicate IDs and Undo. No production reproduction of an empty Unity level list is claimed. |
| CF4 | P2 | AppOwnedPrivacyConsentProviderFactoryAsset.purposeId is a raw string, while Validate already checks it against the supplied PrivacyConsentCatalog. PrivacyManagerWindow embeds the provider's ordinary Inspector. | Supply catalog-scoped choices through the manager context; a standalone provider must expose an explicit catalog context or a documented unresolved state. Do not guess from all project catalogs or convert the persisted ID without migration. |

### Findings deliberately not classified as defects

- UnityPlayerAuthenticationConfig.environmentName already has a Game-owned
  environment dropdown and explicit refresh action. The literal default
  `sandbox` alone does not establish a hard-code defect. Package adoption of this
  Game-owned Editor remains a separate portability review.
- Quality default preset and Unity level selection already use dropdowns; CF3
  concerns invalid-state behavior rather than absence of a selector.
- Analytics consent and notification localization keys carry LocalizationKey
  attributes. A private string field alone does not mean manual entry.
- PlayerProgress read/upload/poll timing and account restore/command deadlines
  are configurable; their named defaults are intentional fallback values.
- UnityIAPModule's legacy constructor retains timing defaults, while the current
  IAPConfiguration constructor accepts configured timing. Do not flag the default
  literals as missing configuration without checking the actual consumer.
- External client IDs, store IDs and ad-unit IDs do not necessarily have a local
  authoritative catalog. Keep documented, validated manual entry when discovery
  is unavailable. Never fabricate dropdown choices or silently change identity.
- Notification scheduling minimums and serialized protocol/key identifiers need
  semantic classification before any numeric/string replacement.

### Bounded repair order and completion gates

1. Authoring slice: CF1-CF3, preserving config serialization and unrelated import
   behavior. Verify actual Inspector/Optimizer selection, invalid states and Undo;
   no asset reimport policy changes are implied by selector work.
2. Catalog-context slice: CF4 and remaining reference candidates. Establish the
   owner before drawing choices. Review IAP/Advertising/Privacy, Scene/routes,
   UINavigation, Localization and RemoteConfig consumers, then remaining modules.
3. Documentation slice: DC1-DC4, current-status reconciliation, onboarding and
   task-oriented guides. Generated inventories remain reference material, not
   the sole usage guide.
4. Enforcement slice: add proportionate checks that can run locally. Fresh
   compiled manifests and provider/device evidence remain separate gates; a
   passing generator unit test does not establish documentation freshness.

For each subsequent finding retain file/field, value category, owning source,
failure risk, compatibility decision and acceptance observation. Do not declare
all-project compliance until the remaining module surfaces have been reviewed.
No runtime code or asset was changed by this audit checkpoint.


### CF1-CF3 implementation checkpoint — 2026-10-11

Implemented the approved bounded authoring slice. Optimization's rule profile
selector shares the owning config's profile list, disables excluded-rule selection
and rejects empty/duplicate choices. Budget choices use ResolveSupported plus the
wildcard, retaining advanced manual BuildTarget IDs for other machines. Menu
callbacks reject a changed config snapshot. Quality excludes empty/duplicate
preset choices and preserves its stored level when Unity's list is unavailable.
No runtime policy, serialized ID or user config asset was migrated.

Both affected Editor assemblies compiled with isolated compiler outputs. Unity
import reported zero compiler errors/warnings. Request
`64b78e9c07cc452084f57ec8c468d1d4`, source hash
`105ec2e8e2fdb87fae993064fd3e855613c362c07aa7351d25144bcb17877830`,
executed 76 Optimization tests: all passed, none skipped/inconclusive. The outer
request was failed because Quality.Editor was incorrectly included as a requested
test assembly; it is a production Editor assembly with no tests. This discovery
configuration failure is separate from the fresh passing NUnit result and clean
compilation. Do not rerun unchanged tests just to replace that record.

Native UI opened Optimizer and Profiles & Rules, confirming the embedded custom
Inspector renders. Test Runner post-build cleanup returned to the main window
before rule/budget interaction was verified. Selection commit, Undo, invalid-state
and Quality Inspector interaction remain pending; the existing 76 tests are
regression evidence, not new selector interaction evidence. CF1-CF3 are implemented,
not fully interaction-accepted. CF4 and DC1-DC4 remain open.


### CF1-CF3 selection verification follow-up — 2026-10-11

Request `dd6b0f83cd174ada8b78a94de65113f2` passed 15/15 focused
OptimizationProjectConfigTests, zero compiler diagnostics, skipped or inconclusive
cases, bound to source hash
`6a0d8e3c537844c034b8cdc0be39d58ec5e33cdda26ad68fbca7c22bf3f417bc`.
The added parameterized fixture creates an isolated config and its production
custom Editor. Both default and rule-profile callbacks commit the selected ID,
Undo restores the prior ID, changed-config menu snapshots are rejected, and
ambiguous IDs cannot commit. It invokes the callback rather than synthesizing a
mouse click; no production config is edited by this fixture.

Native UI again opened Optimizer. A coordinate action aimed at the visible
Optimizer subsequently targeted the main Unity window; reconnect then timed out.
The previous attribution to Test Runner cleanup is not established: the mismatch
also occurred on this continuation. Native input routing remains unresolved, and
further coordinate editing was stopped to avoid unrelated asset changes.
Budget-menu commit/Undo, Quality interaction and complete visual/keyboard checks
remain unverified. Do not equate callback tests with production mouse acceptance.
No new runtime behavior, provider action or import policy was changed.


### Catalog reference review continuation — 2026-10-11

Classification: source-bound review. No runtime/Editor mutations or new behavioral
execution were performed in this continuation. Previous selector work and standards
were committed as `bf55f0f`; the pre-existing Game Optimization config Import Mode
change was excluded. Findings below require bounded implementation approval and
current-source behavioral acceptance before being called repaired.

| ID | Priority | Source and finding | Failure boundary and proposed acceptance |
| --- | --- | --- | --- |
| CF5 | P2 | IAPCatalogEditorUtility.RefreshProductOptions loads all catalogs; IAPProductIdPropertyDrawer consumes that global snapshot. AdvertisingCatalogEditorUtility also collects all catalogs, with placement filtering by behavior/format rather than the runtime configuration's catalog. UnityIAPModule and UnityAdvertisingModule each register the catalog selected by their configuration. | A globally unique item in an inactive catalog can be offered although the selected runtime catalog does not contain it. Separate active-owner selection from explicit project-wide browsing. Verify with two valid catalogs, an item present only in the inactive catalog, and independent catalogs sharing an ID. No wrong purchase/ad execution is claimed. |
| CF6 | P2 | IAPProductIdPropertyDrawer.ApplySelection and AdvertisingPlacementIdPropertyDrawer.ApplySelection forward snapshot IDs directly to EditorUiProperty.ApplyStringToTargets. The shared helper checks busy state, property existence/type and Undo, but does not know or revalidate catalog membership. Popup option arrays are captured when opened. | If catalog ownership/membership changes while the picker is open, a former choice can still be written. Revalidate owner and uniqueness immediately before commit in the module-owned callback. Test deletion, duplication, owner change and stale collection indexes before applying to any selected target. This is source evidence of a missing guard, not a reproduced native popup failure. |
| CF7 | P2 | GameSceneEditor.ApplyAddress writes the supplied address without confirming the current Addressables scene option. GameSceneAddressPicker holds the options captured on opening. | A scene address changed or removed after opening can leave a stale serialized selection. Refresh/revalidate on commit; preserve the old assignment and explain a rejected selection. Verify scene removal, address rename and successful Undo on an unchanged selection. Preserve the intentional Addressables string contract. |

Confirmed existing protections: IAP and Advertising already have searchable
pickers, loading/missing/ambiguous/mixed states and disabled duplicate options.
PrivacyPurposeReference includes an explicit catalog and validates membership;
CF4 applies to the separate app-owned provider's plain purposeId field, not every
Privacy reference. Scene already offers an Addressable scene picker. These
surfaces do not need replacement merely to satisfy a string-search checklist.

UINavigation initial-screen choices are derived from the installer's scene targets
and discovered resident screens. Its empty assignment represents an explicit None
choice, unlike the Quality empty-source mutation; do not classify the matching
string.Empty statement alone as the same defect. General ScreenRoute and PopupRoute
drawers use broader registered-screen/catalog snapshots. Their appropriate owner
context and prefab-authoring fallback remain candidates for the next review, not
confirmed missing-runtime-route defects.

Next bounded implementation proposal: CF4 first (catalog context for app-owned
Privacy), then CF5-CF6 together (owner-scoped IAP/Advertising choices and commit
validation). CF7 can be isolated to Scene authoring. Preserve serialized IDs and
public runtime APIs; do not introduce automatic catalog assignment, migrate user
assets or change store/provider policy as part of picker repair. RuntimeDebug,
Localization, RemoteConfig and remaining module configuration still require the
planned semantic review. Whole-project compliance is not claimed.

### CF4-CF7 implementation and acceptance — 2026-10-11

Implemented in the bounded authoring slice:

- CF4: `PrivacyPurposeIdAttribute` marks the app-owned provider's existing string.
  The base provider Inspector uses the Manager's selected Privacy Configuration
  catalog, or an explicitly selected standalone Catalog Context. Missing and
  ambiguous values remain stored. No runtime catalog reference was added to the
  provider asset. Provider-specific custom Inspectors retain their own workflows.
- CF5: IAP and Advertising pickers require an explicit Configuration context and
  only offer its catalog entries. Bare ID consumers do not encode their runtime
  service owner, so the tool does not claim to infer it. Context is temporary
  Editor state and does not assign runtime configuration. Independent catalogs
  may share an ID; duplicates within the chosen catalog remain unavailable.
  Advertising applies behavior/format constraints after scoped uniqueness.
- CF6: delayed selection captures serialized targets and configuration/catalog
  owners, rejects changed or destroyed inputs, and resolves current catalog
  choices again before the shared all-target/Undo write. Whole-target snapshots
  deliberately reject unrelated serialized changes too; reopening the picker is
  the recovery path. This prevents stale array paths from targeting reordered data.
- CF7: Scene selection rebuilds the Addressables scene index and requires the
  address to resolve uniquely to its originally selected SceneAsset. Rejection
  preserves the assignment and displays recovery guidance. The fixture tests a
  stale address snapshot without editing production Addressables settings.

Validation: 11 affected product/test assemblies compiled in isolated outputs.
Unity request `c6b7aeee7bef416285280bf3bab6168a` passed 25/25 tests, with zero
compiler errors, warnings, skipped or inconclusive tests, at source hash
`9e24f20f5174f6db7be0e99b2f9fee6996b62704acdd73e12a07bd93e87228b7`.
Fixtures: IAPCatalogSelectionTests (8), AdvertisingCatalogSelectionTests (5),
PrivacyProviderEditorTests (4), and SceneAuthoringTests (8). The Privacy-only
follow-up adds rejection after Inspector destruction. Request
`02c2e9e3756a4626a57977eba3c2546d` passed 5/5 current Privacy tests with zero
compiler diagnostics, skipped or inconclusive cases, at source hash
`3b5c4eeca2aa32b934ea84706e8e3896683e6feeb24dd612aac1bd7f0589b0ea`.
Other tested source remains unchanged. Both request markers are cleared.

These are production callback/serialization/Undo tests on isolated in-memory
assets. Native popup pointer/keyboard interaction, a real Addressables rename
while the popup is open, full multi-Inspector context usability and visual width
checks remain unverified. CF4-CF7 are implemented with bounded automated evidence,
not full native-interaction acceptance. No store/provider, runtime save data or
configuration asset migration is included. Existing user Optimization importMode
changes remain untouched. DC1-DC4, UINavigation candidates and remaining module
configuration review remain open; whole-project compliance is not claimed.

### UINavigation, Localization, RemoteConfig and Diagnostics review — 2026-10-11

Source-bound continuation; no product code, Unity state or configuration changes
in this review. Earlier CF4-CF7 changes remain uncommitted and retain their own
recorded evidence. This slice examines configuration/identifier authoring and
selected timing policies, not complete behavioral or public-API coverage.

| ID | Priority | Evidence and classification | Smallest proposed repair and acceptance |
| --- | --- | --- | --- |
| CF8 | P2 | RemoteConfigKeyCache.Refresh in RemoteConfigKeyDrawer.cs scans every RemoteConfigConfig and discards owning-config identity when creating KeyInfo. UnityRemoteConfigModule instead registers defaults from its supplied config. Existing-reference scope mismatch: inactive-config keys can be offered and independent configs sharing a key become globally ambiguous. | Explicit selected/consumer config context; preserve stored strings and runtime composition. Test independent configs sharing a key and keys present only in the other config. |
| CF9 | P2 | RemoteConfigKeyCache.BuildOptions skips entries of other types before counting duplicate keys. RemoteConfigConfig.CreateDefaults rejects duplicate keys regardless of type. Thus a Boolean/String duplicate inside one config can look unique in a typed picker. This is an Editor validation inconsistency; runtime already rejects it. | Count key ownership within the selected config before applying RequiredType. Test same key with different types, same type duplicates, valid typed key and unchanged invalid stored values. |
| CF10 | P2 | UINavigationRoutePicker.Select, LocalizationKeyDrawer's selection callback and RemoteConfigKeyDrawer's callback write through ApplyStringToTargets using options captured at opening. Busy guards exist but do not establish current membership, configuration ownership or stable target collection identity. | Reuse the serialized selection guard, with each module rechecking its current authoritative source and type constraints before an atomic Undo-aware commit. Cover source rename/delete, active-config switch, target destruction/reorder, multi-object rejection and valid Undo. Localization must include its table/source data, not only the config object's JSON. No native interaction failure is claimed. |
| CF11 | P2 | UnityRuntimeDebugHost.DrawButtonControl sets the destructive confirmation deadline with 3f and repeats 3 seconds in its status text. DiagnosticsUiConfig already owns UI policy but has no confirmation-window setting. This is configurable interaction timing, not a layout constant. | Add a validated finite positive duration with the existing three-second default; use the same value for deadline and text. Preserve two-step confirmation and cancellation on navigation/shutdown. Test default, custom duration, expiration and invalid config. |

Additional bounded observations:

- Localization GetActiveConfig honors an explicitly saved config; without one it
  only selects automatically when exactly one config exists. Multiple configs
  remain unresolved. Preserve this existing protection; do not replace it with an
  all-project key list. Choosing the authoring config does not prove runtime owner.
- UINavigation screen options aggregate registered installers in loaded scenes;
  popup options aggregate all UINavigationCatalog assets, while each installer
  receives its own catalog array. This is a scope candidate requiring a concrete
  scene/service-owner and prefab-authoring design before migration. The initial
  screen picker already uses the installer's assigned targets. A valid solution
  must support multiple catalogs per owner, not assume one catalog per module.
- RemoteConfig cacheKey already uses SaveKey authoring and the source is a typed
  provider asset. New remote/provider key identities legitimately require entry;
  a discoverable-reference picker must not replace creation of new keys. The
  default cache key is an existing storage contract, not an arbitrary literal to
  rename. Common/Android/iOS provider mapping has explicit current capabilities;
  no other-platform failure or required migration is established by this review.
- Diagnostics FPS corner, font size, offset, UI scale, reference edge and value
  refresh interval already have serialized configuration and validation. The
  launcher refresh still uses 0.25f separately from RefreshInterval; first clarify
  whether it is intentionally independent before sharing or adding a setting.
  Layout/touch-size constants are technical UI policy, not automatic hard-code
  violations. This review does not establish device responsiveness or compliance
  of every debug page.

Next repair order: CF8-CF9 RemoteConfig ownership/uniqueness, CF10 delayed selection
validation per owning module, then CF11 Diagnostics confirmation timing. Keep UI
Navigation owner-context design separate from the straightforward stale-callback
fix. Continue the remaining module/doc inventory after these bounded repairs;
DC1-DC4 and native selector interaction gates are still open.

### CF8-CF11 implementation — 2026-10-11

- RemoteConfig reference fields now select an explicit, transient Config Context;
  scoped options retain their owner and count duplicate logical keys before type
  filtering. No serialized key or runtime composition is migrated. Project edits,
  config Undo modifications and Undo/Redo invalidate cached display options.
- RemoteConfig and Localization callback guards capture serialized targets and
  config, then recheck membership/type or active-config identity before commit.
  LocalizationConfig owns inline locale tables; its serialized snapshot includes
  those table contents. The earlier warning about separately owned table sources
  does not imply such external sources exist in this implementation.
- Navigation callbacks re-resolve screen/popup choices and uniqueness and reject
  changed targets. Broader route discovery scope remains explicitly unresolved;
  this slice does not claim exact consumer-owner inference or an owner migration.
- Diagnostics exposes a finite positive destructive-confirmation duration with
  a compatible three-second default. Deadline and text share that value. Existing
  navigation/shutdown confirmation cancellation remains unchanged. Launcher FPS
  refresh timing and layout constants are not part of this change.

Eight affected assemblies compile in isolated outputs. Unity request
`98716b24b0dc4897ab08de3755af5351` expired across the initial import/reload with
zero tests; it is not behavioral evidence. After the owning Editor completed
reload and cleared the request, request `7f51f08e1e544fb09bdde511e52c3036` passed
40/40 focused Edit Mode cases, zero compiler errors/warnings, skipped or
inconclusive cases, at source hash
`16195fa5d8e743aa1ce6f71ef715a7b1842530eeb5a8cff0d0945689e2aa32f9`.
The group includes RemoteConfigConfigTests, UINavigationRouteEditorUtilityTests,
UnityLocalizedTextTests and the two Diagnostics confirmation-duration methods
(including four invalid-value cases). Current request/active markers are clear. No new files were needed; existing serialized fields were not renamed and
production assets were not rewritten. Authoring validation has zero errors and four existing-structure warnings
(AssemblyInfo without a primary type and pre-existing multi-type source files).
Native popup interaction, width/layout acceptance and device second-tap timing
remain separate from callback/config tests. No whole-module completion is claimed.


### UINavigation owner context and remaining audit queue — 2026-10-11

The owner-scope candidate is implemented with an explicit temporary
`Installer Context` on route drawers. Production `GameplayConfig` is an asset;
its binder resolves `IUIPopupService` from its supplied service provider, so the
asset alone cannot prove which scene installer is its runtime owner. The picker
therefore requires the author to choose a loaded scene installer. It includes
that installer's additional/resident screens and every assigned popup catalog,
not unrelated project catalogs. No runtime registrations, serialized IDs or
production scene/config assets are changed.

The shared Editor context caches options until authoring invalidation. Popup
uniqueness counts all assigned entries before target-type filtering. A delayed
write rechecks the selected installer, catalog snapshots, resident screen
snapshots, target snapshot and fresh option membership. Changed context rejects
even a clear operation. Temporary contexts must be reselected after an Editor
reload; prefab/config asset authoring requires opening the intended consumer
scene. Explicit context selection is not automatic runtime ownership proof.

Verification: both affected assemblies compile, and exact-path authoring
validation has zero errors/warnings. Unity request
`cba714ba70ff446fae3c5c854f1ba90a` passed 14/14 focused Edit Mode cases, with
zero compiler diagnostics, failed, skipped or inconclusive tests, at source hash
`afd38994f5a748a4df70474f28e8dcdb2d317168f4d36269177cf4aa04443e02`.
The three new cases cover installer-root isolation/context switching,
multiple assigned catalogs/source mutation, and rejected clearing after context
change. This is not a real prefab/type-filter interaction test. The new source
has a unique Unity meta GUID; diff hygiene passed and bridge markers cleared.
Native Inspector interaction remains unverified.

The remaining queue for this **documentation/config-reference audit** is finite.
Earlier lifecycle/API reviews remain evidence only for their original scope;
they do not automatically close this pass. The ten module surfaces examined in
this pass are Optimization, Quality, Privacy, IAP, Advertising, Scene,
RemoteConfig, Localization, UINavigation and Diagnostics. This is not a claim
that every API in those modules has been reverified.

| Next group | Scope | Exit observation |
| --- | --- | --- |
| Documentation DC1–DC4 | Root onboarding, current module coverage, stale plan/ownership summaries, generated-page freshness and drift check | A reader can run this project or find package adoption steps; generated content matches its owning evidence; historical plans are clearly marked. |
| Remaining configurable/provider modules | Analytics, Audio, Authentication, Haptics, Input, LocalNotifications, Network, PlayerProgress, Resource, Save, Transition | Each existing-reference field has an authoritative config/capability source or a justified manual contract; variable timing/provider choices have an owner; findings link to current source and a bounded repair. |
| Remaining infrastructure/presentation modules | Events, Lifecycle, Logging, MVP, Pooling, Presentation, PresentationLocalizationUGUI, PresentationMVP, Scheduling, Threading, Time | Distinguish technical constants and new identity creation from configurable content; inspect extension/composition contracts and setup docs without inventing settings for every literal. |
| Native authoring acceptance | The changed config selectors in this pass | Verify real mouse/keyboard selection, narrow Inspector, multi-object editing, stale popup rejection and Undo. Automated callback tests alone do not close this gate. |

Process each remaining module once in its assigned group, recording either a
source-backed finding or no actionable finding within that bounded scope. Do
not reopen unchanged passing tests or add speculative extension APIs to inflate
the review. Full-project completion requires closing this queue or explicitly
agreeing which acceptance gates are deferred. Recent selector changes remain
uncommitted; the user's unrelated Optimization import-mode change is preserved.

### DC1–DC4 documentation repair — 2026-10-11

- DC1: refreshed the owning Unity architecture manifest and regenerated the API
  inventory/candidate map before exporting all 55 central pages. The API scope
  now explicitly includes Authentication, PlayerProgress and Optimization: 30
  primary modules and 99 non-test assemblies in the existing inventory roots.
  This does not expand the inventory to previously excluded Foundation roots.
  4,734 API entries include 70 compiled assemblies and 29 declared source-fallback
  assemblies. Reference candidates remain navigation, not behavioral proof;
  stale/missing/provider evidence stays visible.
- DC2: root README now separates running the sample from adopting packages and
  links architecture, operational module guides, generated docs and review status.
  The exporter maps the three new module READMEs and emits their module pages.
- DC3: PlayerProgressPlan's initial phase status is explicitly historical, with a
  current reading guide. PlayerProgress README no longer describes account/cloud
  integration as universally unimplemented. Game README reflects settings in the
  shared game checkpoint and configurable debounce, preserving the legacy path.
  Framework README removes the obsolete Scene-to-MVP runtime dependency claim.
- DC4: generated adoption guidance now names the repository startup scene,
  configured initial-route outcome, external provider setup and distinct package
  adoption acceptance. Source CI invokes `--check-inputs`, which compares both
  authored-input and generated-Markdown fingerprints without requiring Library.
  Full `--check` still validates an evidence-backed export locally. The source
  gate fails on add/edit/delete or hand-edited generated pages and never claims
  fresh compilation. Regeneration writes the stamp only after export validation.

The full source check initially exposed missing Optimization assembly layers and
UINavigation.Tests before its Editor dependency. The profile now includes the two
Optimization assemblies and orders UINavigation.Editor before its tests, matching
current asmdefs. No runtime dependencies or assemblies were changed. A fresh
manifest was exported after this profile repair. Source inspection then reports
140 declared assemblies with no profile/reference/order/metadata errors.

Validation: exporter tests 8/8, source-check tests 12/12 and PublicApi tool tests
10/10 pass. The broader source gate also ran 134 governance/architecture, 12
automation and 44 packaging tests successfully. The first PublicApi test invocation
could not find dotnet on PATH; rerunning with the already installed SDK passed.
Generated tool build output was restored/removed; no binaries are part of this
change. Final full docs `--check` and the source-only gate both pass with no errors.
Authoring and diff hygiene checks also pass. Unity
refresh establishes the export boundary; no new Play Mode, provider, device or
native picker-interaction acceptance is claimed. DC1–DC4 implementation is closed
within these documentation/source-check boundaries; the remaining module review
and native authoring acceptance queue above remains open.

### Config-reference audit: Analytics, Audio, Haptics and Input — 2026-10-11

This is a bounded source review of configuration ownership, discoverable
references, extension contracts and existing test coverage. It is not fresh
runtime, provider, native-Inspector or performance acceptance. No module source
or production configuration was changed during this review.

| ID | Priority | Current-source finding | Required repair and acceptance |
| --- | --- | --- | --- |
| CF12 | P2 | `InputReferenceEditorUtility.BuildSnapshot` discovers every InputActionAsset and groups actions only by map name. `UnityInputModule` instead receives one asset; `UnityInputSource` clones only that asset. `InputFeatureInstaller.inputActions` is the production owner, while GameplayConfig's attributed string fields cannot identify it. A map/action from an inactive asset can be offered; independent assets with identical map/action names become falsely ambiguous. | Select an explicit InputActionAsset authoring context (or a provable consumer owner), use that asset for both map/action options, and preserve stored strings. Test two assets with shared map names, an action existing only in the inactive asset, duplicate entries within one asset, context switching and unavailable context. Do not infer ownership from the first discovered asset. |
| CF13 | P2 | InputActionIdPropertyDrawer captures `mapId` and options at popup opening. InputReferencePicker.Select invokes its callback after only a busy-state check; InputReferenceEditorUtility.ApplySelection forwards directly to ApplyStringToTargets. Changing the paired map, source asset or serialized target while the popup is open is not revalidated at commit. | Capture target/source identity, reread the paired map and exact current asset membership, validate all selected targets before writing, preserve changed values and show a rejected-selection message. Test changed map, renamed/deleted source action, reordered collection, destroyed target, mixed targets and valid Undo. |
| CF14 | P2 | AudioAddressPropertyDrawer.ApplySelection validates arguments but does not re-resolve the selected address or clip. AudioAddressPicker holds rows built at opening, closes and invokes `_onSelected` directly. A deleted/renamed address, newly duplicated address or address remapped to another clip can be committed from stale options. | Reuse the Scene-style address guard: capture targets and original clip identity, resolve fresh Addressables entries at commit, require a unique unchanged clip owner, and reject atomically with visible feedback. Test rename/removal/remapping/duplication, stale targets and successful multi-target Undo. Preserve the public string address contract. |

Existing tests establish narrower contracts: InputReferencePropertyDrawerTests
checks cache reuse, name-based map filtering, display states and duplicate-row
selection; it does not prove configured-asset isolation or delayed commit
freshness. AudioAddressPickerTests includes display/search/cache behavior and a
multi-target write/Undo case; direct helper acceptance does not prove that the
selected address still exists. These tests were inspected, not rerun, because
no implementation changed in this review.

Decisions that avoid unnecessary settings or speculative APIs:

- AnalyticsConfig already exposes collection, queue capacity, batch size,
  payload property count and string length and constructs validated
  AnalyticsOptions. Provider contracts are separate from Game composition.
  User-property names and retired names author external identities; no local
  authoritative catalog was found that would make them mandatory dropdowns.
  The numeric upper bounds in AnalyticsOptions are explicit module policy,
  not measured vendor limits. Reconsider them against a concrete larger-payload
  consumer rather than removing bounded-queue safety or inventing new APIs.
- HapticsConfig already exposes enablement and minimum interval. Its default
  adapter declares Basic/None capabilities and returns Unsupported where the
  platform cannot vibrate; IHapticsProvider is the replacement boundary.
  The 0.05-second default is configurable, and the 10-second upper bound is
  module validation policy. No missing existing-reference selector was found
  in this surface. Hardware feel/capability and provider replacement execution
  remain outside this review.
- UnityAudioHost already serializes prewarmed and retained SFX source counts
  (defaults 8/16); UnityAudioSourcePool consumes those values. Neutral volume,
  pitch and 2D blend resets establish reused-source state, not content IDs to
  move into a catalog. Retained pool capacity is not a cap on concurrent
  playback. This observation makes no device allocation/performance claim.
- Audio's project Addressables catalog is a legitimate lookup source for its
  address-based resource contract. Unlike Input, no evidence in this slice
  justifies inventing a separate selected Audio catalog; CF14 is freshness and
  identity validation, not a new runtime ownership model.

Coverage position: 14 of 32 module-directory surfaces have now been inspected in
this configuration/documentation pass. The original ten are listed above; this
slice adds Analytics, Audio, Haptics and Input. **18 remain**: Authentication,
LocalNotifications, Network, PlayerProgress, Resource, Save, Transition, Events,
Lifecycle, Logging, MVP, Pooling, Presentation, PresentationLocalizationUGUI,
PresentationMVP, Scheduling, Threading and Time. This count tracks bounded review,
not complete module verification. CF12–CF14 remain implementation work. Repair
Input scope/freshness together, then Audio address freshness; next review group
is LocalNotifications, Network, Resource and Transition. Native authoring
acceptance and the previously listed provider/device boundaries stay open.


### CF12–CF14 implementation — 2026-10-11

Input map/action drawers require temporary Input Asset Context, scoped to the
asset the author intends to use at runtime. An action list requires a unique
paired map in that asset. Context is per field and must be reselected after
Editor reload; it does not assign the runtime module's asset or prove automatic
consumer ownership. Existing strings remain unchanged. Source/options are cached
and invalidated on project/Undo changes; commit rebuilds the scoped options and
checks the captured InputActionAsset JSON, target snapshot and paired map before
an all-target Undo-aware write. Source replacement is rejected by context identity.

Audio retains its Addressables string contract. Commit rebuilds current entries,
requires the same unique live clip as the original option and rejects changed
serialized targets. Both pickers keep a stale selection open with feedback instead
of closing after a rejected write. No runtime API, provider, production asset or
persisted identifier was changed. No new Unity source files were required.

Four affected assemblies compile. Initial request
`5a3427fdfe7747edafca1c2a4c3cd771` timed out during compilation with zero tests;
foregrounding the Editor allowed its terminal timeout to be observed and markers
to clear. It is not a test pass. After final context-label corrections, request
`d5c58c56ade54b88b577ac55d28c5ecf` passed 18/18 cases, zero compiler diagnostics,
failed/skipped/inconclusive tests, at source hash
`787baa21ab461eb8a039023ccfcb750c53bc00e9b4aab81d5b6990f08a8cd11f`.

The four new cases cover asset isolation/unavailable context, Input multi-target
Undo and changed map/source/destroyed target, Audio unique live clip identity
including removal/remapping/duplicates, and rejected clearing of a changed target.
Audio identity cases use constructed clip/entry fixtures; they do not simulate
native Addressables authoring during an open popup. Existing Audio Undo coverage
still tests the write helper. Native mouse/keyboard selection, collection reorder,
and a real consumer's runtime asset binding remain separate acceptance gates.
Authoring validation and diff hygiene pass. CF12–CF14 implementation is complete
within this bounded evidence; module review count remains 14/32, with 18 surfaces
and the recorded native interaction gates remaining. No commit or push performed.

### Config-reference audit: LocalNotifications, Network, Resource and Transition — 2026-10-11

Bounded source review only: configuration/reference ownership, delayed Editor
writes, extension surfaces and existing test scope. No runtime/module source,
production asset or external provider state changed in this slice.

| ID | Priority | Current-source finding | Repair and acceptance |
| --- | --- | --- | --- |
| CF15 | P2 | ResourceAddressPropertyDrawer captures filtered options and a property path at opening. ResourceAddressPicker.Select only checks Editor busy state; ResourceAddressEditorUtility.ApplySelection writes directly. ResourceOption retains address/display/detail/type but not asset identity. Rename/removal, same-address replacement or target reorder can leave a stale callback capable of writing. Production consumers include GameplayConfig level/player prefabs and MissionConfig orb resources. | Capture targets and original asset identity, then resolve current Addressables membership with the declared asset type/prefix before committing atomically. Reject a changed owner, incompatible asset or stale target; keep stored values and show feedback. Test removal, rename, replacement, same-type duplicates, type/prefix constraints, target changes and valid multi-object Undo. |
| CF16 | P2 | LocalNotificationTemplateAssetUtility.CreateAndAssign captures only target/path before a GenericMenu and SaveFilePanelInProject. AssignCreatedTemplate checks target/template existence and property type but does not recheck the original target snapshot, empty reference or busy state. A changed reference can be overwritten, and an array path can identify a different element after reorder. | Capture stable target state before opening the menu; recheck before creating and again before assignment. Reject changed/destroyed targets, replaced references and reordered collections. Define cancellation/created-asset ownership explicitly so rejection cannot delete unrelated assets or leave an unexplained result. Test unchanged assignment/Undo, cancellation, existing-reference replacement, reorder, destruction and busy-state rejection. Native menu/file-dialog interaction remains a separate gate. |

Classification decisions and extension observations:

- LocalNotificationsConfig owns the registry key, Android channel identity/name/
  description and presentation switches. Registry/channel IDs create persistent
  external identities; they are not references to a proven existing local
  catalog. Template references already use typed object fields, and schedule
  presets expose the content timing. Initial one-hour/09:00 values are editable
  authoring defaults, not forced runtime schedule policy. Calendar ranges and
  notification ID hashing constants are technical constraints. The string-length
  guards are module policy; this audit does not establish them as vendor limits.
  Notification templates allow request content overrides; no automatic
  localization integration is claimed. The provider adapter and domain service
  remain separate; platform delivery/permission behavior needs device evidence.
- UnityNetworkConfig exposes Disabled/LocalInterface/BackendConnectivity mode,
  endpoint, interface polling, request timeout, expected HTTP status, online
  check interval and offline retry interval. Probe options validate absolute
  HTTP(S) URIs and supported numeric ranges. RetryOptions exposes attempts,
  delays, multiplier, jitter and a required classifier for retrying. The default
  maximum delay is overridable; Task.Delay and HTTP status bounds are technical
  contracts. No authoritative endpoint catalog exists in this module, so manual
  endpoint entry is not itself a missing dropdown. Probe/monitor interfaces
  provide replacement seams; this is not a provider replacement execution test.
- TransitionConfig owns initial coverage and cover/reveal durations with finite
  nonnegative validation. UnityTransitionSetup holds explicit config, visual
  and input-blocker references, validates them and composes the module.
  UnityTransitionVisual defines async cover/reveal, immediate states and
  validation. No string-ID catalog picker is needed for these typed references.
  The fade implementation's numeric tolerance is a technical boundary. This
  review does not verify seamless rendering, cancellation handoff or frame time.
- Resource's Addressables source matches its runtime loader's key contract;
  IResourceLoader is the replacement seam. Type and prefix filters are authoring
  constraints, not evidence of runtime ownership. Do not blindly classify a
  duplicate address across *different asset types* as the same bug as Input:
  runtime uses generic LoadAssetAsync<TResource>. Resolve the typed lookup
  contract before broadening ambiguity rules. CF15 needs same-asset identity
  revalidation regardless of that separate decision.

Existing ResourceAddressPropertyDrawerTests cover cached discovery, type/prefix
filtering, display states and duplicate selectability. They do not close delayed
selection identity. The notification creation helper's source checks are not
native dialog acceptance; no new workflow test was run for this read-only slice.

Coverage position: **18/32 module-directory surfaces reviewed**, **14 remain**:
Authentication, PlayerProgress, Save, Events, Lifecycle, Logging, MVP, Pooling,
Presentation, PresentationLocalizationUGUI, PresentationMVP, Scheduling, Threading
and Time. This counts the bounded config/documentation review, not complete API
verification. CF15–CF16 remain repairs; fix Resource freshness and notification
create/assign ownership before returning to the remaining review queue. Existing
native picker and provider/device acceptance gaps are preserved. Diff hygiene and
the documentation input/output stamp check pass; no commit or push performed.


### CF15–CF16 repair verification — 2026-10-11

Resource selections now retain the original asset identity, refresh the typed,
prefix-filtered Addressables source at commit, and reject changed owners or
non-unique/replaced/missing assets. Rejection keeps the picker open with feedback.
Local notification creation captures the empty reference owner and revalidates
before the save dialog, after path selection and before assignment. Cancellation
creates nothing; a created asset is retained with an actionable message if the
assignment becomes stale. No runtime IDs, provider behavior or saved data changed.

All four affected assemblies compile locally. Unity request
`8291252834a54ee5b02fecf2f59cb8f5`, source hash
`45d25b145a7789cbf03502023b9124470c53e6ba3ee8c1db4daf967c55d9c5d5`,
passed **44/44**, zero failures/skips/compiler diagnostics; request markers are
clear. Four new regression methods cover source replacement/removal/duplicates,
destroyed assets, current multi-object selection and Undo, changed targets,
notification reference replacement, assignment Undo and destroyed/invalid owners.
The 140-assembly source graph has no errors. Bounded authoring validation has
zero errors; its one warning is the existing multi-top-level-type notification
test fixture, already recorded by prior slices.

This closes the implementation and automated repair gates, not native popup,
menu, save-dialog cancellation, collection-reorder or busy-state interaction.
Those acceptance boundaries remain open. Review coverage remains **18/32**;
next are Authentication, PlayerProgress and Save, followed by the remaining
infrastructure/presentation modules listed above. No commit or push performed.

Final source validation passes (210 Python tests; no source/graph errors).
Documentation export/check is current for 55 pages, fingerprint
`494874a431607e1d891ecd5f9a63000d9145a2268d472528024304da23057c6e`.
Public API inventory remains 99 assemblies (69 compiled, 30 source fallback);
fallback and stale evidence candidates are not promoted to behavioral proof.
The existing governance warning about AGENTS.md context size and two pending
package rollout entries remain outside this repair slice.


### Config-reference audit: Authentication, PlayerProgress and Save — 2026-10-11

Scope: current module configuration/contracts and Game-owned cloud/login/platform
composition, account environment Inspector, progress configuration/lookup setup,
and Save Manager/toolbar selection and destructive callbacks. This is a bounded
source/configuration/documentation review, not a new end-to-end cloud test or a
complete public API certification. No login, cloud write, local deletion, deploy,
Unity refresh or runtime change was performed in this slice.

| ID | Priority | Current-source finding | Proposed repair and acceptance |
| --- | --- | --- | --- |
| CF17 | P1 | `SaveEditorDataUtility.FindDefaultConfig` sorts all SaveConfig GUIDs and returns the first. SaveQuickAccessToolbar uses that result for Reveal, Clear Saves and Clear All. SaveManagerWindow also uses it on enable. Runtime instead uses SaveServiceInstaller's explicit reference. With multiple configs the toolbar can clear a different save directory from the selected game's directory; its confirmation names only a count, not the config/path. This is a supported multi-config ambiguity, not evidence that the current single-config project already lost data. | Auto-resolve only an unambiguous config. With multiple configs require an explicit choice, preserve that choice by asset identity, and show config/directory in the confirmation. Snapshot the confirmed directory and reject changed/destroyed config before destructive work. Test two configs with isolated directories, no selection, changed selection/directory, cancellation and preservation of the other directory. Never infer runtime ownership from GUID order. |
| CF18 | P2 | SaveQuickAccessToolbar disables actions when its GenericMenu is built, but ClearPlayerPrefsWithConfirmation calls PlayerPrefs.DeleteAll after the dialog without rechecking IsEditorBusy. ClearAll has the same path when config is null; with a config, only DeleteSaveFiles supplies a busy guard. Menu-time state does not protect the later destructive callback. | Revalidate authoring state before confirmation and immediately before mutation in every destructive path. Validate all preconditions before either half of Clear All; reject a stale context without clearing PlayerPrefs. Cover menu-open-to-busy and confirmation-to-busy transitions through a controlled callback seam; native interaction remains separate. |
| CF19 | P2 | PlayerProgressCloudConfigEditor.RefreshPlatforms uses only provider.SupportsHost. PlayerCloudLoginConfig.Validate checks the provider and catalog, and UnityPlayerProgressCloudConfig.Validate checks exchange existence but not each enabled host against that exchange. CreateRuntime checks captured exchange.SupportsHost later. Thus a provider supporting Editor and Android paired with an Android-only exchange can advertise Editor, pass config/build validation, then fail at runtime creation. Existing CreateRuntime_WhenExchangeCannotUseHost_RejectsBeforeLoginFactory covers runtime rejection, not early authoring validation. | Define one cloud-owned login/platform capability query used by Inspector and validation; Unity intersects provider and credential-exchange support. Preserve selected invalid IDs for explicit repair. Keep runtime validation as defense. Test the mismatched pair, valid intersection, unsupported selection removal, custom cloud defaults and additive exchange registration without provider-brand switches. |
| DC5 | P2 | Authentication README's Cloud-owned login configuration section still calls the old PlayerProgressCloudSelectionConfig the current path, tells readers to choose hosts on the provider asset, and says cloud writer/load UI is unfinished. Later paragraphs partly supersede it; current code uses PlayerCloudConfig, cloud-owned platform entries, guarded writes and route-restart loading. Historical evidence is mixed into the setup path. | Put one current setup/extension path first; label/archive earlier evidence and link to the owning ledger/plan. Explain optional cached-session restoration and SDK cancellation boundaries separately from the normal setup. Do not promote historical OAuth/device evidence. |
| DC6 | P2 | Canonical authoring conventions and Game AGENTS describe dotted save keys, but SaveKeyValidator, SaveKeyPropertyDrawer and Save README accept only letters/digits/hyphen/underscore. Following the project-wide example produces a rejected Save key. | Clarify the difference between logical/domain identifiers and physical Save keys in the canonical guidance. Preserve existing storage names and validators; a dotted-key runtime migration is not implied or authorized. Include valid examples for each identifier owner. |

Classification and extension conclusions:

- Authentication is a provider/platform adapter with Game-owned composition.
  Environment discovery already uses the Unity Services Editor list and retains
  an unverified stored value. Client ID remains SDK-owned. Provider assets are
  typed references, platform choices come from the cloud catalog, and default
  platform IDs are centralized technical mappings rather than duplicate Editor
  brand lists. Authentication service/provider interfaces support replacement;
  this audit does not establish a real Google/Facebook/Apple implementation.
- Account command/restore deadlines are configurable in PlayerAccountTimingConfig.
  A cancellation deadline does not prove SDK settlement; the existing unresolved
  browser-flow ownership boundary remains explicit. No timeout-to-force-release
  change is proposed.
- PlayerProgress is a configured system with provider adapters. Local payload and
  envelope budgets come from PlayerProgressStorageConfig; cloud capacities and
  timing come from the selected Unity cloud's config and immutable options.
  These are application budgets, not verified service quotas. CandidateReader's
  legacy constants/constructor are not the active configured read budget: the
  current request path consumes `_options.MaximumResponseBytes` and other options.
  Do not report every numeric search hit as an active hard-code defect.
- Cloud auto-save is optional and configured independently from local persistence.
  Typed section registrations belong to Game composition. Cloud load and QA-copy
  load share GamePlayerProgressLoadFlow and IApplicationRouteRestart; authentication
  alone grants neither import consent nor permission to overwrite cloud progress.
  Existing tests are present for capacity, profile handoff, full game data restore,
  pending uploads, guarded auto-save and QA isolation; they were not rerun here.
- QA lookup is selected through a typed PlayerProgressLookupConfig and each provider
  creates its own adapter. The active Unity implementation is the C# module route
  in UnityCloudCodeProgressLookupConfig. Module/function and arbitrary player IDs
  are external identities; validated manual entry is legitimate without a trusted
  discovery catalog. UnityPlayerProgressQaLookupConfig is retained legacy source,
  not the active inline cloud configuration. Tool installation/deployment is not
  needed for this read-only review.
- Save is configured infrastructure. SaveServiceInstaller already holds a typed
  SaveConfig reference, and the directory is configured/validated. Extension and
  envelope version/checksum constants are persistence contracts, not settings.
  SaveKey creates an identity rather than referencing a discoverable catalog, so
  validated generation/rename is appropriate; automatic key migration is not.
  Import already snapshots config/destination around overwrite confirmation; the
  toolbar's ambiguous config and later destructive checks remain distinct gaps.

Adoption: keep existing environment/cloud/provider and Save Manager surfaces;
no new dashboard or Runtime Debug page is justified. The shortest account path
is linked Services project -> PlayerCloudConfig -> chosen cloud -> environment,
login entries/platforms and optional lookup -> persistent installer/GameFlow.
Save uses an explicit SaveConfig in persistent composition. External provider
setup, actual browser cancellation/account switching, deployment and device
acceptance remain external/manual boundaries.

Coverage: **21/32 module-directory surfaces reviewed**, **11 remain**: Events,
Lifecycle, Logging, MVP, Pooling, Presentation, PresentationLocalizationUGUI,
PresentationMVP, Scheduling, Threading and Time. This is config/documentation
coverage only. Next repair priority is CF17–CF18 (destructive Save tooling), then
CF19 (shared login capability validation), then DC5–DC6 (current setup and identifier
rules). Exact implementation scopes and their focused tests must be prepared
before code mutation. Existing CF15–CF16 native interaction exclusions remain.
Only this report changed in the current audit; unrelated source/assets and prior
uncommitted repairs are preserved. No commit or push was performed.


### CF17–CF19 and DC5–DC6 implementation — 2026-10-11

Implemented unique-only SaveConfig discovery and an explicit toolbar route to
choose a config in Save Manager. The window serializes its selected asset.
Clear All is disabled without an unambiguous toolbar config; PlayerPrefs has its
own separately confirmed command. Confirmations show config/directory, validate
before opening and again before deletion, and reject a changed/destroyed config
or a busy Editor. Save Manager also rejects changed selection. This is not an
atomic rollback guarantee across filesystem failures and PlayerPrefs.

Cloud-owned SupportsLoginOnPlatform now supplies one capability query to Inspector
and validation. Unity checks both credential provider and registered exchange;
legacy and current login lists fail early on unsupported enabled platforms.
Runtime checks remain. Existing invalid IDs remain visible for repair.

Authentication README now starts with the current setup path and labels the old
cloud-selection instructions historical. Canonical authoring and Game guidance
now distinguish physical Save keys (letters/digits/hyphen/underscore) from logical
dotted IDs. No persisted key rename or data migration was performed.

Validation: Save request `65744efb9bf54be88fc3b3e73d859453` passed 40/40; login
request `9e6a52eb859d4b5a89336d2483acf419` passed 25/25. Both have zero compiler
diagnostics. Source hashes and public capability evidence are in the API ledger.
The first login request timed out with zero tests during compilation; only the
completed retry counts. Five affected assemblies compile locally. Authoring has
zero errors and one existing SaveManagerWindow multi-type warning. The 134
repository skill tests pass. Native popup/confirmation, real PlayerPrefs deletion,
OAuth/device and whole-module acceptance remain outside these automated checks.

Review coverage remains 21/32; next review queue: Events, Lifecycle, Logging,
MVP, Pooling, Presentation, PresentationLocalizationUGUI, PresentationMVP,
Scheduling, Threading and Time. No commit/push, package manifest changes, cloud
writes or production save deletion. Prior Optimize asset changes are preserved.

Final documentation export/check passes for 55 pages. The current API scanner
reports 99 assemblies, 67 compiled and 32 source fallback (4380 API entries).
This differs from the previous mixed inventory and is not a claim that APIs were
deleted or that all assemblies were behaviorally verified; fallback/stale evidence
remains unpromoted. The affected Unity assemblies and exact tests are verified
independently above. Source graph checks pass for 140 declared assemblies;
automation request/active markers are clear.


### Config-reference audit: Events, Lifecycle and Logging — 2026-10-11

Bounded current-source review: module READMEs, Events creation drawers/helper and
signal/reference/listener ownership, Lifecycle composition/driver/dispatch,
Logging config/Inspector/build advisory, existing test surfaces, and Game's
CoreInfrastructureFeatureInstaller. No source mutation, live Unity action, new
performance measurement or test execution was needed for this read-only audit.

| ID | Priority | Current-source finding | Proposed repair and acceptance |
| --- | --- | --- | --- |
| CF20 | P2 | Events ScriptableAssetCreationUtility.ShowCreateWorkflow captures a SerializedProperty in GenericMenu callbacks (`property.displayName`) and only retains target/path for assignment. CreateAndAssign checks busy state before the save dialog but not after it, and does not recheck owner snapshot or an empty reference before writing. A replaced reference can be overwritten, a reordered array path can identify another entry, and a disposed SerializedProperty can fail before the dialog. Both ScriptableAssetReferenceDrawer and ScriptableReferenceDrawer use this helper. | Capture display text and serialized owner state before opening; never retain SerializedProperty in delayed callbacks. Recheck owner, field compatibility, empty reference and Editor state before dialog, after path selection and before assignment. Define retained-created-asset feedback/Undo when late rejection occurs. Cover valid assignment/Undo, changed reference, reordered collection, destroyed owner, cancellation, incompatible field and busy transitions; native menu/file-dialog acceptance remains separate. |
| CF21 | P2 | LogConfigEditor disables authoring only with EditorApplication.isPlaying. It does not cover isPlayingOrWillChangePlaymode, compilation or asset import, and ApplyPreset has no own busy-state admission check. This differs from the documented immutable startup-config boundary and shared Editor authoring rules. | Apply the common authoring-busy scope to fields/presets and recheck at preset commit. Preserve serialized Undo and existing preset semantics. Test unchanged valid presets/Undo and rejection during each busy state; native transition interaction remains a separate acceptance gate. |

Classification and adoption decisions:

- Events is a content-authoring workflow, not a DI service or general command bus.
  Channel/variable fields already use typed Unity asset references. Constant-or-
  variable mode, initial values, listener priority and invoke-current-value choices
  are authored at their owning fields; no typed identity needs a manual ID picker.
  TypeCache discovers compatible concrete player-assembly types instead of a
  provider-brand switch. Discovery is cached. Asset/type display names are labels,
  not persisted runtime lookup keys. Existing tests cover type discovery/filtering,
  default folder policy and caching, but not the delayed creation assignment above.
- ScriptableSignal dispatch captures a stable subscriber array, preserves priority
  and subscription ordering, skips disposed subscriptions and aggregates callback
  failures. Listener bindings release subscriptions on disable; runtime-session
  generation resets retained ScriptableObject state when Domain Reload is disabled.
  These are source observations with existing fixtures, not a new Play Mode run.
  Keep the existing Inspector/Create workflow; no extra manager/debug page is needed.
- Lifecycle is zero-configuration infrastructure. Its module declares Logging and
  Threading dependencies and resolves one shared driver through composition
  validation. The driver forwards Unity callbacks and disconnects the static
  low-memory handler on shutdown; the service contains subscriber/logging failures.
  There is no content catalog, endpoint, retry interval or provider list needing
  a config selector. Unity event names and the initial pause fallback are adapter
  semantics. No new defect was established in this bounded config/adoption review.
  Keep module registration plus IUnityLifecycle injection as the shortest setup;
  do not create an empty configuration asset or dedicated Editor tool.
- Logging is configured infrastructure. Optional LogConfig controls master enable,
  per-level enable/tag/color and source tag; absent config has the documented
  enabled fallback. Enum-derived entries and severity thresholds share LogLevel;
  presets are authoring conveniences, not unchangeable product policy. Source tags
  identify new diagnostic categories, so free text/type-scoped APIs are appropriate.
  ILogService is the replacement boundary; no unrequested sink pipeline is needed.
  Game supplies a typed LogConfig through CoreInfrastructureFeatureInstaller.
  Build validation scans all config assets and only warns; its wording can imply an
  unused asset is active, so treat that advisory as project-wide inspection rather
  than proof of actual build composition. This is a wording recommendation, not a
  reason to block release or add automatic config mutation.
- READMEs describe the relevant setup, synchronous/threading boundaries, ownership
  and allocation limitations. Copy-on-write source structure is not target-device
  profiling. Keep focus/pause/low-memory/device logging and real frame-budget
  acceptance open. No new hard-coded operational setting was established beyond
  the Editor admission defects above.

Coverage: **24/32 module-directory surfaces reviewed**, **8 remain**: MVP,
Pooling, Presentation, PresentationLocalizationUGUI, PresentationMVP, Scheduling,
Threading and Time. Next repair priority is CF20's stale Events creation callback,
then CF21's Logging authoring guard. Prepare an exact bounded repair/test scope
before implementation. Existing native/provider/device exclusions remain.
Only this report changed in the current audit; no commit or push performed.


### CF20–CF21 implementation and automated evidence — 2026-10-11

Events Create now captures plain display text and a serialized owner snapshot;
no delayed callback retains SerializedProperty. It rechecks the owner, compatible
type, empty reference and busy Editor state before the dialog, after path choice
and before assignment. Late assignment rejection keeps the created asset with
manual-assignment/Undo feedback. Logging's Inspector and ApplyPreset share the
Play-transition/compile/import guard. No runtime event or log API was changed.

Four affected assemblies compile locally. Request
`46e89ef1ccb7433294250471c915572c`, source hash
`ec2275a3dbb2e1a7918b5c001f7342f5f1a6bd9f07050d1a713e2471cc0a88c8`,
passed **16/16**, zero compiler diagnostics/failures/skips. Regression cases cover
current assignment/Undo, incompatible asset types, replacement references,
reordered serialized owner data, destroyed owners, and Logging's idle-state
predicate; existing preset Undo and type-discovery cases also pass. Native dialogs,
actual busy-state UI transitions and the post-creation rejection message remain
separate acceptance gates. Authoring has zero errors and one existing multi-type
Events test-file warning. The 140-assembly source graph and diff hygiene pass.

Review remains **24/32**; the next bounded review is MVP/Presentation and its
UGUI localization/MVP integrations, followed by Pooling, Scheduling, Threading
and Time. Existing provider/device/native acceptance exclusions remain open.
No commit/push or production asset/data changes were made in this slice.


### Config-reference audit: MVP and Presentation integrations — 2026-10-11

Bounded current-source review of MVP, Presentation, PresentationLocalizationUGUI
and PresentationMVP: README setup paths, serialized configuration, custom
Inspectors, migration service/window, presenter and UI scope ownership, and
existing focused test surfaces. This is source evidence; no new Unity tests,
live Inspector interaction, migration execution or device profiling occurred.

| ID | Priority | Current-source finding | Proposed repair and acceptance |
| --- | --- | --- | --- |
| CF22 | P1 | LocalizationMigrationService retains TransformIndexPath and CurrentText from Scan. ValidateSelected checks key/value conflicts only; ResolveText checks only whether a TMP_Text exists at that index. Reordering children can target another label, changing text can import an obsolete fallback, and assigning a binding after Scan can be overwritten. Apply saves assets sequentially before writing fallback entries, so a later failure can leave partial changes. | Bind preview to current asset/config identity and reject stale candidates before any write. Revalidate target identity, literal and existing binding for the complete selected batch. Define failure recovery for already-saved assets instead of relying on Undo for unloaded prefab/preview-scene objects. Test reorder, changed literal, newly assigned binding, deleted target, changed config, later-asset failure and unchanged valid/idempotent application. Native scene/prefab persistence and recovery require separate workflow evidence. |
| CF23 | P2 | UnityLocalizedText serializes fontProfile and Render uses it, but UnityLocalizedTextEditor draws only target and localizationKey. The documented optional font profile cannot be assigned through the normal custom Inspector. Existing runtime tests assign it through SerializedObject, which does not verify the Inspector setup path. | Expose the existing field with serialized Undo and preserve null behavior. Verify assign/clear/Undo, prefab persistence and locale font resolution; confirm the real Inspector exposes it. No new runtime font API is needed. |
| CF24 | P2 | LocalizedFontProfile.LocaleFont.locale is plain text with no locale picker. ValidateConfiguration checks empty/duplicate IDs and missing fonts, but not catalog membership. A typo is accepted and Resolve silently uses defaultFont for the actual locale. | Offer locale selection from an explicit LocalizationConfig authoring context; retain existing IDs, surface unknown values, and handle missing/multiple configs without selecting an arbitrary first asset. Preserve runtime independence and default-font fallback. Test valid/unknown/renamed locales and missing/ambiguous contexts. |
| CF25 | P2 | ViewRootEditor leaves the binder field editable and guards Collect only for Play transitions. UGuiToggleVisualStateViewEditor leaves fields editable, guards preview only with Application.isPlaying, and ApplyPreview has no admission guard. UnityLocalizedTextEditor guards fields only with isPlaying; Reuse/AssignKey is unguarded although Create already checks transition/compile/import. | Apply consistent authoring guards to these mutation paths, including commit helpers, while leaving read-only validation/navigation available. Preserve Undo and prefab overrides. Test valid operations and busy-state rejection; actual Editor transition interaction remains a separate gate. |

Classification and design observations:

- MVP is scope-owned infrastructure with authored binder references. PresenterBinder,
  IPresenter and IPresenterView/IView provide the existing extension boundary;
  no string-based presenter registry or extra config asset is required. ViewRoot
  validates null/duplicate/foreign binders before construction and owns cleanup.
  Keep hierarchy collection as an authoring aid, with explicit serialized order.
- Presentation combines engine-independent interaction contracts with optional
  Unity/UGUI adapters. UnityUIScope discovers nearest-scope participants, orders
  them by declared Order and performs reverse rollback/disposal. Equal order/type
  does not establish a semantic dependency; consumers must declare order when
  required. The current review does not certify every public lifecycle path.
- Motion timing/brightness/scale are already in UGuiActionButtonMotionConfig.
  Spinner speed, virtualized-list height/spacing/overscan and canvas reference
  resolutions are serialized choices. Their numeric defaults are not inaccessible
  hard-coded product settings. Canvas Expand is the documented adapter policy;
  alternate behavior can use a different adapter. Fixed-height list limitations
  are documented; do not add speculative variable-height/grid APIs.
- PresentationLocalizationUGUI is a content-authoring/provider integration.
  Key selection already uses the Localization catalog; newly created keys remain
  authored identifiers. Its existing Inspector and migration window serve real
  workflows, but CF22–CF25 prevent declaring authoring setup complete. Font
  coverage diagnostics and runtime per-locale font selection are separate paths.
- PresentationMVP is an optional adapter with same-GameObject ViewRoot validation,
  typed scope participation and reverse cleanup. Its order 100 is a documented
  lifecycle phase between localization and sensory feedback, not a player tuning
  setting. Keep the default Inspector; no separate manager/debug page is needed.
- READMEs describe ownership, shortest setup, optional integrations and important
  limitations. Repair documentation with the affected behavior: expose the font
  assignment path and explain migration freshness/recovery. Existing test files
  are evidence of test coverage intent, not newly executed acceptance. No claim
  of zero-allocation runtime or target-device smoothness is made here.

Coverage: **28/32 module-directory surfaces reviewed**, **4 remain**: Pooling,
Scheduling, Threading and Time. This denominator is the bounded config/docs audit,
not module completion or full public-API verification. Repair priority: CF22,
then CF23/CF24, then CF25. Prepare bounded implementation scopes and targeted
regressions; retain native/provider/device exclusions. Only this report was
changed in this audit; no runtime/config assets, commit or push were changed.


### CF22 implementation and automated evidence — 2026-10-11

Approved exact scope fingerprint:
`2cc1380b59eb9ea3ac132edffd5cc558f6a71bc5d0c8d40ca22118a39d1f8e34`.
Changed only LocalizationMigrationService, LocalizationMigrationWindow,
LocalizationMigrationServiceTests, the integration README, this report and the
public API ledger in this slice. Earlier dirty work remains untouched.

The migration service now binds scan results to the selected saved config,
asset bytes, GUID/dependency hash and original target fields. It validates the
complete selected batch and fallback document before creating any changes,
then rechecks at each commit. Changing the window config clears the preview.
Open target scenes/Prefab Mode and dirty config/assets are rejected. Existing
keys and persisted runtime schemas are preserved.

A unique temporary backup directory contains the selected files and config
before writes. A handled failure restores every attempted file and reimports it;
errors retain the backup directory and identify incomplete recovery. Successful
migrations remove backups. This is a disk operation: version control owns
reversal after success, and no misleading config-only Undo is created. It does
not guarantee recovery from process termination or external concurrent writes.

The new scene tests also exposed an existing production defect: ApplyScene
attempted to save an Editor preview scene, which Unity rejects. Reading still
uses preview scenes; writing now owns an additive scene, saves it, closes it,
and restores the previous active scene. Test fixtures create isolated saved
scene files without replacing the Test Runner's untitled scene.

Both affected assemblies compile locally. Final Unity request
`32db36bcd7ce4fabb5d1017e98de637a`, current source hash
`bdedde8a7ae035d91a7d0fe64d039ded800ec1242910bab24072732e033734a9`,
passed **16/16**, zero compiler errors/warnings/failures/skips. Earlier runs
returned 14/16 because the two scene fixtures used incompatible creation paths;
those failures are superseded by the exact final-source result, not ignored.
Passing regressions cover changed text, reordered hierarchy, new bindings,
deleted targets, changed/alternate config, stale later candidates, byte-level
rollback and reloaded config state after commit failure, dirty open scenes,
scene persistence, active scene/count preservation and existing idempotence.
Authoring validation and source graph pass (140 assemblies, zero source errors).

Workflow boundary: native window interaction and actual disk/permission failure
while restoring remain unverified. No production migration, cloud write, commit
or push was performed. Generated Documentation/UnityArchitect pages/input stamp
are now stale against updated source documentation; regeneration is outside this
six-file scope and remains a follow-up, not a passing documentation freshness
claim. Canonical README/report/ledger are updated.

Config/docs audit coverage remains **28/32**. CF23 (hidden font profile), CF24
(locale selection) and CF25 (Editor authoring guards) are still open, followed
by the four remaining audit surfaces: Pooling, Scheduling, Threading and Time.


### CF23–CF25 implementation checkpoint — 2026-10-11

Approved fingerprint:
`d73aba0f3ee28ff5bca902ac17016a74cec04906d5e35763e555d79e72b5550d`.
The existing fontProfile field is visible in UnityLocalizedText Inspector.
LocalizedFontProfileEditor selects locale IDs from the active LocalizationConfig
shared with Localization Manager. Its source is Editor context; no runtime config
reference or locale list was added. Unknown/ambiguous stored IDs remain visible;
empty, duplicate and already assigned choices are disabled. Commit checks both
serialized owner/config snapshots and the current active config. Three existing
Inspectors now share authoring-busy scopes and guard their mutation helpers.

New tests cover serialized font assignment/Undo, key assignment/Undo, locale
selection/Undo, missing and duplicate IDs, changed config/owner/active selection,
changed arrays, destroyed owners, duplicate row assignment, toggle preview/Undo
and the Play-transition/compile/import admission predicates. Final current-source
Unity execution passed all 45 cases.

All six affected Editor/test assemblies compile with zero diagnostics after an
initial disk-space failure. Authoring reports zero errors/warnings, both new
script GUIDs are unique, and the source graph reports 140 assemblies with zero
errors. No runtime schema, assembly dependency, production asset or package.json
was changed. The first test request `926c46d50ec6402cb4df5d6412aabae1` expired
before processing while Unity was starting. After the Editor recovered, request
`624e045dacd541eaa4f09398a225dc30` passed 44/45: the preview Undo test expected
Off color although its original serialized Image was white. The test now checks
restoration of the original color and indicator active state. Production preview
code did not require a change.

Final request `5ae968e7d286456ea8b58b0c6692617a`, source hash
`11a5e4a6594688dc998f670b4414eaa1ddefb8c91e1807d5546ad0203863f4ea`,
passed **45/45**, zero failures/skips/inconclusive results and zero compiler
errors/warnings. All three requested test assemblies were discovered. Request
and active markers cleared. The architecture manifest refreshed successfully.

Native Inspector/menu interaction and real busy-state transitions remain separate
acceptance boundaries. Automated implementation gates pass; this does not claim
complete native authoring workflow verification. Config/docs audit coverage is
still 28/32; Pooling, Scheduling, Threading and Time remain to be reviewed.

Documentation follow-through: the owning Unity Editor exported a fresh manifest;
Architecture Doctor passed 9/9 with zero errors/warnings (140 declared assemblies,
137 compiled; the three inactive AdMob assemblies remain source-only). API
inventory/evidence candidates were regenerated without promoting candidate
references into behavioral proof. All 55 generated documentation pages and their
input stamp were regenerated; full byte-for-byte export validation passed for
4,379 API identifiers. Source authoring and diff hygiene checks pass. Automation
and architecture request/import markers are absent. No commit or push performed.


### Final config/docs audit: Pooling, Scheduling, Threading and Time — 2026-10-11

The bounded source/configuration/documentation audit now covers **32/32** module
surfaces. This is audit coverage, not complete module, public API, provider or
device acceptance. Existing native Inspector gates from CF23–CF25 remain open.

Pooling supports caller-owned capacity, resource address keys and independent
scope ownership. No new pool catalog or manager is needed. The literal defaults
were repeated in interface and implementation; the approved repair centralizes
100 at IObjectPoolFactory.DefaultMaximumSize and 32 at
IUnityGameObjectPoolService.DefaultMaximumRetained. Optional argument values and
retention semantics remain unchanged, preserving source and compiled callers.

Scheduling and Threading already expose immutable options. Game's Bootstrap
installer previously always chose defaults. Its default Inspector now exposes
queue capacity, operation count, cooperative millisecond budget and application
scheduler callback count. Existing serialized components retain field defaults;
invalid values are rejected before module/service registration. The module options
remain authoritative for validation. Values are captured during construction;
there is no live retuning. Persistent's existing SchedulerServiceInstaller owns a
separate scoped scheduler and is not changed by application budget edits.

Time's ownership, external pause handling and clock distinctions require no new
configuration asset. The README's obsolete slider description now matches the
existing speed preset buttons. QA presets remain project presentation choices;
no extra selector catalog or Editor window was added.

Approved scope fingerprint:
`1e69d0742885f834011f4e8e37c2dea36e17bee7d6294b09b5b22aa570f24610`.
Four affected assemblies compile locally with zero diagnostics. Authoring passes
with two pre-existing multi-type-file warnings (CoreInfrastructureFeatureInstaller
and IObjectPool). Focused Unity test and documentation freshness results follow.
No scene, prefab, package.json, player data, commit or push is part of this slice.

Current-source Unity request `f857417d21344a6abf894c1067568711` passed 35/35:
22 GameApplicationCompositionRoot cases (including nine new budget cases) and
13 UnityGameObjectPoolService cases. Compiler errors/warnings and skips were zero.
Source hash: `b64a55eda936d69c6e8b11b2cbe78ee72eb93759a025c90ecdc4b987b50693bd`.
The new cases exercise real composed service queue capacity, dispatch count,
scheduler callback budgeting, default setup and invalid-budget rejection before
registration with successful retry on the same builder. Millisecond deadline
accuracy is not measured by these tests. The first filter used the wrong namespace
for ObjectPoolTests, so that fixture is tracked by a separate focused request;
35/35 does not claim generic pool coverage.

Supplemental request `3e8359b79a234721a022bf5450f13616` at the same source hash
passed ObjectPoolTests 10/10, zero compiler diagnostics/failures/skips. Together the
two runs cover 45 distinct cases. Request/active markers cleared. Existing scene
composition also built successfully with the new fields' default initializers.
This is automated composition evidence, not native Inspector interaction or
measured target-device frame performance.

Final documentation gate: the architecture manifest refreshed, Architecture
Doctor passed 9/9 with zero errors/warnings, and API inventory now includes the
two added constants (4,381 API identifiers). All 55 generated pages and input
stamp were regenerated; full export drift check passed. Diff hygiene passed;
request/active/refresh markers are absent. No new Unity assets or GUIDs were
introduced. This closes the approved implementation/documentation slice, while
native authoring, provider and measured device-performance exclusions remain.


## Settings and Startup Editor workflow review (2026-10-11)

Approved scope: `8906820ca591bb983fe029ad48b9830bb3469b7c4777af021d795ac9f22280d5`.
Settings Manager, defaults Inspector and Startup Settings now resolve only unique
configuration assets, preserve explicit owner selection, and explain ambiguity.
Locale/quality repair uses owner-scoped choices while preserving invalid IDs.
Repaint consumes cached choices and Inspector validation; callbacks are disposed
with the owning surface. Settings mutations and startup authoring share the idle
Editor guard. No runtime config schema, player data or provider behavior changed.

Acceptance: an invalid ID can be repaired from its owner and undone; a changed
or invalid owner cannot commit a stale choice; multiple configs cannot cause an
arbitrary automatic selection; stored Editor choices survive serialization.
Automated results and production interaction boundaries are recorded below.

Validation: Game.Editor and Game.Tests compile locally without diagnostics.
Current-source Unity request `ca7d8726b18046d58f169fedc9357edf` passed 11/11
SettingsEditorWorkflowTests, with zero compiler errors/warnings, failures,
skips or inconclusive cases. Source hash:
`f7d08a243bf89ab67d96838492a68c230ee87f7028427756acc821e51b0babcd`.
The first request failed because the fixture used EditorJsonUtility to populate
plain serialized fields and requested the non-test Game.Editor assembly in test
discovery. The corrected fixture uses JsonUtility and the test assembly only;
no product assertion was weakened. Temporary test assets were removed.

The tests establish selector/catalog rejection, cache reuse and disposal,
Undo/Redo, unique-owner discovery and window serialization. They do not simulate
a complete domain reload, click through the production windows, enter Play Mode,
exercise import/reset dialogs, or profile repaint performance. Play/compile/import
locking is implemented and source-reviewed; live interaction remains pending.
The wider tool-layout review and generated documentation export remain separate
from this exact eight-file implementation scope. No commit or push was performed.


## Editor owner selection review — package 1 (2026-10-11)

Approved scope: `6a78fc8375f306ce216f32f84b16e3a83daf133727a7a386acae72443b05875b`.
IAP, Advertising and Privacy Managers now auto-select only unique owners and retain
cleared/deleted selections through serialized window state. Localization preserves
missing/empty active GUID choices instead of falling back to another config.
Privacy Use lists explicit provider assets and revalidates owner/type/asset/state
before assigning with Undo. Scene Catalog and Save Manager share project-scoped
GUID selections with Scenes/Data; moving an asset preserves its selection, and
missing assets do not select another owner. Scene labels handle suffix/reserved-name
collisions. Initial UI routes use the existing owner-revalidated picker, preserve
ambiguous IDs and disable duplicate choices. Installer authoring has the busy guard.
No runtime schema, persisted game identifier, save payload or public signature changed.

Validation: all 14 affected Editor/test assemblies compiled locally. Unity request
`0253b70aefc64c8e8139c7b2fa1855f3`, source hash
`242cb6d7b40598d0b95aee5cabe50da19bb3b6703920a74bf296efeb0b6b56e9`,
passed 80/81 tests with zero compiler diagnostics. The Privacy fixture attempted to
persist a test-only provider without a matching MonoScript asset. It now uses the
existing AppOwned provider; no product assertion was relaxed. Focused repair request
`30d9abe2457d49a6b5ea9846e792e368`, source hash
`af76419050d31bba66819a8e5d356b87e4b5a092c76b76b6bd97a508327ac8ab`,
passed Privacy 9/9 without compiler diagnostics. Together these establish 81 distinct
passing cases (72 unchanged non-Privacy cases plus 9 current Privacy cases).
Temporary assets were removed. Save deletion tests use temporary directories;
no real player data or cloud data was cleared.

Automated evidence covers owner ambiguity/deletion/clear, GUID persistence and move,
provider revalidation and Undo, route duplicate rejection and Undo, scene label
collisions and existing Save cancellation/directory-change regressions. It does not
prove native menu clicking, full domain-reload interaction, narrow-window layout,
Play Mode/import interaction or repaint performance. Those remain the production
workflow acceptance boundary. Packages 2 (repaint/state work) and 3 (native UX) and
generated documentation exports are still outside this slice.

Authoring diagnostics match pre-existing file organization: one filename/primary-type
error in LocalizationConfigEditorUtility and seven multiple-top-level-type warnings.
No new authoring diagnostic was introduced; splitting legacy files is a separate
migration. New test meta identity and diff hygiene are checked separately. No commit
or push was performed.


## Editor repaint review — package 2A (2026-10-12)

Approved scope: `ea34462bf451f53695e9d5a4a721689da2a2106470b80abdce20c791b6f230e8`.
LocalizationConfigEditor now renders cached locale/key coverage and error strings.
ViewRootEditor renders cached binder validation, including overflow text, instead
of traversing the hierarchy for each GUI event. UnityLocalizationScopeEditor renders
a cached owned-text count. Deferred callbacks coalesce invalidations; pending work
is labelled updating rather than presenting the old snapshot as current. Closing
an Inspector cancels its callbacks and subscriptions; reopening rebuilds its state.

Invalidation is tied to selected-asset dirty versions, project/Undo events and,
for hierarchy Inspectors, hierarchy/component/prefab and Play Mode transition
events. ViewRoot additionally filters relevant object-property events. Explicit
Validate actions refresh before reporting; Localization Scope has Refresh Count.
No public signature, runtime ownership, serialized identity, scene or config asset
was changed. Added literals are Editor messages and test timeout bounds, not new
product policy or manually entered references.

Verification: all five affected Editor/test assemblies compile without diagnostics.
Initial request `38b0f945299c47338eeb2d04fddfcc88`, source hash
`14bc62b9d72b750ba0366cfe4709753194bbad67e732f77519387389e1bdc8e7`,
passed 26/28. It includes the three unchanged LocalizationOwnerSelectionTests cases.
The Scope Undo fixture initially combined add and delete into one Undo group;
isolating the operations corrected that fixture. Reparent/create/destroy/scene
object-change events were also added to the hierarchy invalidation path.

The follow-up and diagnostic runs exposed a separate evidence boundary: direct
Transform.SetParent without Undo did not schedule a refresh in this Edit Mode test
host, although direct validation saw the updated hierarchy. The final fixture
therefore distinguishes notification-driven authoring from explicit recovery:
Undo.SetTransformParent must refresh automatically; unnotified scripted edits are
verified through the explicit Validate refresh path. The earlier automatic-refresh
expectation for all script mutations is not claimed as passed. Scripts bypassing
Unity dirty/change notifications require Validate/Refresh Count or reopening the
Inspector. No per-frame deep scan was added to conceal that limitation.

Final request `01adafbd74694e9daaf9949aaaa1e288`, source hash
`31ba6ddc64218793e7b2df37b47e433dce3baf1d5dcc356ee79dfbec7868bd9c`,
passed 25/25 ViewRootEditorTests and UnityLocalizedTextTests with zero compiler
errors/warnings, failures, skips or inconclusive results. Combined with the three
unchanged Localization cases, all 28 distinct cases have passing evidence for the
stated contracts. Tests exercise reuse, coalescing, error recovery, nested ownership,
component removal, notified reparenting, Undo and disabled/reopened Inspector state.
They do not prove native IMGUI responsiveness, complete reload or Play Mode behavior.

Exact-path authoring and diff hygiene checks are recorded at handoff. Existing
metadata is retained; no new assets or assemblies were introduced. Quality preset
snapshot work, Startup scene-reference work, native width/interaction/Profiler checks
and generated documentation export remain separate. No commit or push was performed.


## IAP Products authoring layout — bounded slice (2026-10-12)

Approved scope: `f5c19a66d6056df41993db3b32be7e99025b056f04dd1432578063a813c1b184`.
Products now has a compact searchable list, selected details, independent scrolling
and a bounded stacked list on narrow layouts. Creation is above the list; removal
belongs to selected details. Store Mapping and Offline Fallback are foldouts.
Configuration issues are separately expandable and scroll within a bounded region;
the Products tab omits the redundant setup summary. Existing native property controls
and their stable control names remain in use.

Rows cache runtime entry validation and duplicate product/store-ID checks. Search
also covers fallback titles. Stable drawing does not rediscover catalogs or rebuild
row validation. Unique IDs retain selection across reorder; local ID editing owns
the current row. Externally changed/missing/ambiguous identity clears selection.
Undo of an ID rename deliberately requires reselection rather than guessing that the
same array index is still the same product. Delete never selects its neighbor, and
Undo restores data without silently selecting a row. Catalog switching/clearing and
window disposal release serialized state. Confirmation rechecks owner, selection,
busy state and the serialized catalog snapshot before deleting.

No runtime API, purchase/fulfillment/verification semantics, serialized schema,
product/store identifier, provider registry or assembly dependency changed. UI sizes
and labels are local Editor presentation constants. Product IDs create content;
external store IDs have no local authoritative catalog and remain validated manual
input. Asset owners remain typed references. There are no new manually entered
cross-config references or duplicate provider choice lists.

Initial request `85e2170f79ce4d5b9c65e4d6fb190544`, source hash
`4151d9c96d398e3f8a538ea93d383c90fd074e7babd507997124cc0441d2cc42`,
passed 26/26 IAPEditorWorkflowTests with zero compiler diagnostics. After the
bounded configuration-issue layout adjustment, final request
`5dbb647202f640ceb15d823c2d10a214`, source hash
`bef4c133340fac9f7651e238adb497fe809bd499fe6e46834e7f479307f4bb3e`,
also passed 26/26 with zero failures, skips, inconclusive results or compiler
diagnostics. Both affected assemblies compiled before the final import. Automation
request/active markers are cleared. Exact-path authoring passed with zero errors
and the existing multiple-top-level-type warning in IAPManagerWindow; no new type
was added. Diff hygiene passed, existing metas were retained, and unrelated dirty
paths were preserved.

Production-window interaction is not closed by these tests. Mouse/caret/scroll,
modal UI, width matrix 240/280/320/480/680/780, Play/import locking and Profiler
measurements remain separate native acceptance. Quality/Startup work, generated
exports and legacy file splitting remain deferred. No commit or push was performed.


### IAP layout correction after user acceptance feedback (2026-10-12)

The user rejected the earlier visual interpretation: the required reference was
specifically Localization Manager's Keys tab. The prior state-test passes remain
valid within their contracts but did not prove that visual requirement. The same
approved six-file scope is continued as a correction, without new permissions.

Source comparison found a material mismatch: IAP stacked below 720 px while Keys
uses 640 px, so the default 680 px Manager displayed different layouts. IAP now uses
the same 640 px transition and 260 px list width. The list has search, new-ID input
and Add; Add preserves the existing IAP creation dialog, prefilled with the entered
ID. The selected pane is titled Selected Product. Its ID and Rename/Remove actions
stay above the scrolling fields, following Keys. Rename has Save/Cancel, identity
validation, same-catalog uniqueness, serialized Undo and stale-snapshot rejection.
The pane shows an explicit empty selection within its frame. Runtime behavior,
store mapping and existing serialized identities are unchanged by this UI correction.

The rename workflow tests now call the actual Begin/Commit operations and cover
Cancel, malformed/empty/duplicate ID, external reorder and selection changes. Native
visual/input acceptance remains open; no claim of a pixel-identical UI or measured
performance is made. The narrower stacked-list height remains bounded to preserve
space for product detail. Final correction evidence follows below.

Correction request `0b47ac01d96d460db1a18d443a12cc4d`, source hash
`a0fe7ef8f895f03052b840d1831b8503733399fc82d1c258474790945bcc48a3`,
passed 27/27 IAPEditorWorkflowTests with zero compiler diagnostics, failures, skips
or inconclusive results. Both affected assemblies compiled before import. Authoring
checks report zero errors and the existing IAPManagerWindow multiple-top-level-type
warning; diff hygiene passes. No new assets, assemblies, commit or push.


## Quality Editor selectors — bounded slice (2026-10-12)

Scope: `e522ba5451c3af5c82c4c74e9d7fa25d5b7520a781a234bcc6137a1913c1cea4`.
The prior Inspector rebuilt preset lists on each draw and unconditionally assigned
the selected Unity level name, which could change stored casing without an explicit
user selection. Both selectors now use cached snapshots and only commit on a changed
popup selection. Matching is trimmed, case-insensitive, consistent with runtime
lookup. Missing, blank and ambiguous values remain stored; ambiguous candidates are
excluded. Commit rechecks current candidate membership/uniqueness and the previous
stored value. New presets require an explicit Unity level selection.

Snapshots refresh on dirty versions, local serialized edits, Undo and project events.
An enabled-Inspector-only 0.5-second poll detects Unity quality-name changes outside
Inspector repaint; Validate refreshes synchronously. Disable cleans subscriptions and
snapshots. Stale validation messages are invalidated. Play/compile/import lock asset
editing. This is an allocation/work reduction design, not measured native performance.

The new Editor-only Quality test assembly references the owning runtime and Editor
assemblies; runtime dependencies, APIs, schemas, actual config assets and Project
Settings are unchanged. Existing module API status is retained. Added choices use
their authoritative config/Unity sources; polling cadence is an Editor implementation
constant and no provider list or gameplay policy was introduced.

Local Editor and test compilation passed; authoring reported zero errors/warnings.
New test/folder/assembly metadata has unique GUIDs. Final Unity evidence follows.
Native Inspector interaction, target player availability, IAP visual acceptance,
Startup scene-reference work and generated documentation export remain deferred.
No commit or push was performed.

Unity request `7c87d7d871494cacb4e9a4e7207f498c`, source hash
`54352c65bf6220eaac6ae30a963deb9fedc1634375ea063ba6296e0b21e11885`,
passed 9/9 QualityConfigEditorTests with zero compiler errors/warnings, failures,
skips or inconclusive results. The new test assembly was discovered after import.
Automation request/active markers are cleared. Exact-path authoring passed with zero
errors/warnings, new GUIDs are unique, and diff hygiene passed. These are serialized
state/lifecycle checks; native Inspector interaction and performance remain separate.


## Startup scene reference — bounded slice (2026-10-12)

Scope: `c9ad214382ed1990b91015a6a9d554ee27a553b531a0f1dbc2bb32498b5f7e3d`.
StartupSettingsWindow no longer embeds an application Bootstrap scene path. A typed,
serialized Bootstrap Scene picker owns this window's authoring target. Path resolution
uses AssetDatabase on that reference for both Validate and Apply. Empty, cleared,
deleted and unsaved references fail explicitly; discovery does not choose a replacement
scene by name. Selection supports Undo; Undo/project changes invalidate status. Runtime
routes, scene assets, configuration assets, ProjectSettings and assembly dependencies
are unchanged. The scene must be assigned explicitly on first use of this workflow.

The existing loaded-scene reuse, dirty-scene rejection for Apply and temporary-scene
cleanup behavior is retained. The tests do not execute production Apply or change
ProjectSettings. SettingsEditorWorkflowTests uses temporary copied scenes, moves them
(including across folders), checks current-path resolution and deletion failure, verifies
Undo and serialized window restore, and removes the copies afterward. Existing tests
remain in the Game test assembly; no new public API or source/meta file was introduced.

Both Game.Editor and Game.Tests compiled with zero diagnostics before the focused Unity
request. Authoring reported zero errors/warnings. Final Unity evidence follows. Native
Startup picker/Apply interaction, IAP/Quality visual acceptance and generated exports
remain separate. No commit or push was performed.

Final request `34d1e4f1f233404a9fbfc21b21fa1dfe`, source hash
`f9cd4845c6667101ef98cb18d9d0c827c2f20a423a68ebcd7e34ecc496b79934`,
passed 14/14 SettingsEditorWorkflowTests with zero compiler errors/warnings, failures,
skips or inconclusive results. Automation markers and temporary scene copies are
cleared. Exact-path authoring and diff hygiene pass; existing metadata is preserved.
This closes the bounded selection-state tests, not native visual/Apply acceptance.


## Native Editor acceptance and documentation refresh — in progress (2026-10-12)

Scope: `f97dca26e7a7084cc8d0e40bc2c64ba44840245838b300e553f32cc42cd6ee07`.
Native observation confirmed the owning game-architecture Unity 6000.3.25f1 Editor.
IAP Manager opened with the Products/Selected Product two-column layout. Selecting
premium_access displayed its detail fields; Rename displayed Save/Cancel and accepted
a temporary ID draft. A concurrent user window change interrupted the subsequent
Cancel action; cancellation and the full width/scroll matrix are NOT marked verified.
The on-disk catalog retains its original IDs; no draft string or asset diff is present.
Quality and Startup native interaction remain pending. No production asset write,
Play Mode, save/remove product or ProjectSettings change was performed.

Documentation source checking confirms stale generated output. Architecture Doctor
also found missing assemblyLayers registration for the newly introduced
UnityArchitect.Platforms.Unity.Quality.Editor.Tests. The earlier 9/9 test result remains
valid, but architecture integration of the Quality slice is reopened until this
registration is corrected. A one-line patch was prepared for separate exact approval
because .agents/unity-architecture.json is outside this slice. Do not export stale
or invalid evidence or report the documentation refresh complete before correction.


### Approved integration correction and export continuation (2026-10-12)

The approved one-line profile correction registers
UnityArchitect.Platforms.Unity.Quality.Editor.Tests. A fresh manifest exported from
the owning Editor passes Architecture Doctor 9/9 with zero errors or warnings.
The registration blocker above is resolved; the earlier focused test evidence is
unchanged. API inventory and evidence candidates were regenerated for 99 assemblies,
887 types and 4,398 APIs. Candidate mappings are navigation, not workflow verification.

Native control repeatedly rejected actions after reporting a changed Unity window
state. IAP Cancel, the width/scroll matrix, Quality Inspector and Startup picker
acceptance therefore remain open. No additional native acceptance is inferred from
compilation or fixture results. The documentation export is refreshed against these
explicit boundaries; its generated-content and source-input checks are the export
gate. No production content edits, Play Mode, commit or push are part of this slice.

Export verification passed: 55 generated documents, no new output paths; full
documentation comparison, source-input freshness, API snapshot/evidence-map checks
and diff hygiene passed. This closes the documentation gate only.
