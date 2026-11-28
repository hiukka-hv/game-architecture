# Startup Hardening Plan

Hand-written plan created on 2026-11-20. It collects every finding from the
2026-11-20 architecture and startup review into one ordered list so none is
lost. Phases follow the migration table in [ARCHITECTURE.md](../ARCHITECTURE.md).

**Priority:** the path from app launch to entering the initial route. Gameplay
items are recorded in their own deferred track and wait until gameplay
development resumes.

This plan does not authorize changes by itself. Each slice is approved,
implemented and verified on its own. It is separate from the
[Foundation verification checkpoint](../.agents/knowledge/foundation-module-verification-checkpoint.md)
(Campaign 6); the two meet only at the Service Health page (P1.4).

## How to use this plan

- Work in ID order unless a dependency says otherwise. Update **Status** and
  **Evidence** in the same change that completes a slice.
- A slice is done only when its acceptance check passes on the stated host.
  Compilation or test presence alone does not close a slice.
- Verify each slice with: compile → focused tests through
  `Tools/UnityArchitect.Automation` → `check_source.py` → documentation export
  and `--check`. Device claims need Development Build measurements.
- Keep each slice small. Do not combine a P0 slice with renames, moves or
  assembly splits.

Status values: `Done`, `Next`, `Planned`, `Deferred`.

## Summary

| ID | Finding | Phase | Size | Status |
| --- | --- | --- | --- | --- |
| S1 | Release build could ship Sandbox runtime mode | P0 | S | Done |
| S2 | Consent steps dominated the loading bar | P1 | S | Done |
| S3 | `OnlinePreferred` startup waited for a probe | P1 | S | Done |
| P0.1 | Boot failure has no recovery (S4, G) | P0 | M | Next |
| P0.2 | Cleanup between retries of required steps | P0 | M | Planned |
| P0.3 | Addressables handle audit on the startup path | P0 | S | Planned |
| P1.1 | Validate all installers before installing (S5, C) | P1 | S | Planned |
| P1.2 | Steps declare their required scope (S5, B) | P1 | M | Planned |
| P1.3 | Async loads between route preload and prepare (S6) | P1 | S | Planned |
| P1.4 | Optional service status is invisible (I) | P1 | S | Planned |
| P1.5 | iOS tracking prompt order before advertising init (N5) | P1 | S | Planned |
| P2.1 | Duplicate services across shared scopes (A) | P2 | M | Planned |
| P2.2 | Feature boundary rule in source checks (D) | P2 | S | Planned |
| P3.1 | Split `ApplicationRouteNavigator` (E) | P3 | L | Planned |
| P4.1 | Timeout policy for external waits | P4 | S | Planned |
| P4.2 | Reconcile changed public APIs with the ledger | P4 | S | Planned |
| P4.3 | Background, resume and route reveal/leave contract (N3) | P4 | M | Planned |
| P5.1 | Startup configuration build gate | P5 | S | Planned |
| P5.2 | Deliberate-violation tests for every new rule | P5 | M | Planned |
| P6.1 | Device startup baseline (H) | P6 | M | Planned |
| P6.2 | Initialize Firebase early in the background (S7) | P6 | S | Planned |
| P6.3 | Parallelize independent startup work (H) | P6 | M | Planned |
| P6.4 | Report fully drawn when the first route is interactive (N1) | P6 | S | Planned |
| P6.5 | Show a single splash sequence (N2) | P6 | S | Planned |
| GP.1–GP.4 | Gameplay lifecycle and reward findings (F, X, Y, Z) | Track | – | Deferred |

## Done

### S1 – Release build could ship Sandbox mode
`GameRuntimeConfig.mode` also selects the guest save environment. Shipping
Sandbox and later switching would show players an empty profile.
`GameRuntimeConfigBuildValidator` now rejects a non-Development build whose
shipped config is not Production.
Evidence: `GameRuntimeConfigBuildValidatorTests`, 4/4 through `nunit-contract`.
Note: the committed config is still Sandbox, so the next release build fails
until the mode is switched. Add an explicit QA opt-in only if a release-type QA
build is required.

### S2 – Consent steps dominated the loading bar
`InitializePrivacyConsent` (default weight 1) and `ResolveAnalyticsConsent`
(weight 1) took about 61% of the bar. Both now use 0.02, and
`ApplicationStartupPipelineContractTests` requires the initial route load to
keep the largest share. The same change repaired the contract test, which had
missed the Initialize Player Account phase.
Evidence: `ApplicationStartupPipelineContractTests`, 2/2 through `nunit-contract`.

### S3 – `OnlinePreferred` waited for a probe
`CheckConnectivityGameFlowStep` awaited an active probe for every policy,
delaying startup by up to `connectivityTimeoutSeconds` (5 s) on a weak network.
Only `OnlineRequired` now awaits a fresh probe.
Evidence: `CheckConnectivityGameFlowStepTests` and `OptionalServicesStartupTests`,
15/15 through the Unity Test Runner. Offline timing on a device is unmeasured.

## P0 – Ownership, cleanup and recovery

### P0.1 – Boot failure recovery (S4, G)
**Problem:** `UnityBootFailureHandler` shows an `OnGUI` overlay with hard-coded
English text and only a Quit button. `Application.Quit()` does nothing on iOS,
and `GameFlow.RunAsync` cannot run twice, so the player is stuck.
**Change:** add Retry: shut down the application, then reload Bootstrap to build
a new one. Use a small embedded fallback localization table, because
Localization may be the failed service. Hide Quit on iOS.
**Acceptance:** inject failures in phases 4, 10 and 13; Retry reaches Menu each
time; three consecutive retries leave no orphan scene or handle. Check on an
iOS device.
**Depends on:** none. Shares cleanup checks with P0.2.

### P0.2 – Cleanup between retries of required steps
**Problem:** phases 2, 4, 10 and 13 use `RetryThenAbort`. It is unverified that
a failed attempt releases its partial scene or handles before the next attempt.
**Change:** add fault-injection tests per step; fix any partial ownership found.
**Acceptance:** each retried attempt starts clean, with no "already loaded"
failure and no double release.

### P0.3 – Addressables handle audit on the startup path
**Change:** count Loading, Persistent and initial route handles across
startup → shutdown → startup in the Editor, including failure paths.
**Acceptance:** every handle is released exactly once.

## P1 – Missing prerequisites fail before side effects

### P1.1 – Validate all installers before installing (S5, C)
**Problem:** each installer validates only when it is installed, so a later
missing asset is reported after earlier installers registered services.
**Change:** `GameApplicationCompositionRoot` runs every `ValidateFeature`
first, then every `InstallFeature`.
**Acceptance:** a missing asset on the last installer fails before any
registration.

### P1.2 – Steps declare their required scope (S5, B)
**Problem:** steps choose `GetRequiredService` or `GetRequiredSharedService`
implicitly. Moving a shared-service step before phase 4 fails only at runtime,
after Splash and Loading have run.
**Change:** add a declared required scope to `GameFlowStep`. Make
`GameFlowPipelineConfig.Validate()` reject a shared-scope step placed before
the phase that publishes Persistent.
**Acceptance:** a deliberately misordered pipeline fails validation before
Splash. Record the API change in the ledger (P4.2).

### P1.3 – Async loads between route preload and prepare (S6)
**Problem:** scenes load with `activateOnLoad: false`. Menu waits unactivated
from phase 10 to phase 13. In Unity, a pending scene activation can delay later
async operations. Phases 11–12 load nothing today, so this is a latent risk.
**Change:** document the rule in [StartupFlow.md](StartupFlow.md) and add an
integration test that would hang if an async load were added in that window.
Move the route load later only if the rule cannot hold.
**Acceptance:** the rule is documented and the test fails on a deliberate
violation.

### P1.4 – Optional service status is visible (I)
**Problem:** `OptionalServicesStartup` only logs warnings. ARCHITECTURE requires
optional failures to stay visible as unavailable.
**Change:** keep a snapshot per service (`Pending`, `Ready`, `Failed`) and show
it on the existing `ServiceHealthDebugPageProvider`. Do not add a page. Also
check what Shop does when opened before IAP is ready.
**Acceptance:** a simulated failure shows `Failed` on the Health page.

### P1.5 – iOS tracking prompt order before advertising init (N5)
**Problem:** no project code requests App Tracking Transparency directly. The
prompt may come from the consent platform or from the advertising provider's
consent flow; which one runs on iOS is unverified.
**Change:** confirm on an iOS build which component shows the tracking prompt,
and that it resolves before the advertising SDK initializes, as required by the
[consent order](ApplicationFlow.md#5-consent-order). Fix the order only if the
check fails.
**Acceptance:** an iOS Development Build log or trace shows consent update →
tracking prompt → advertising initialization, on a fresh install.

## P2 – Remove scope fallback and harmful edges

### P2.1 – Duplicate services across shared scopes (A)
**Problem:** `UnitySceneServiceRegistry` resolves the most recently published
provider first. A duplicate service type silently shadows Persistent, and a
scene keeps a snapshot of providers taken when it was initialized.
**Change:** reject a duplicate service type at `Publish` unless it is declared
as a replacement. Then decide whether named scopes (Application → Persistent →
Route) should replace the anonymous stack; design before implementing.
**Acceptance:** publishing a duplicate type fails with a clear message.

### P2.2 – Feature boundary rule in source checks (D)
**Problem:** `Features/Gameplay` joins the single `UnityArchitect.Game`
assembly (61 references) through an `.asmref`, so the compiler does not stop
features from using each other's internals.
**Change:** add a `check_source.py` rule: `Features/<X>` must not reference
internal namespaces of `Features/<Y>`. Split assemblies only under P6.
**Acceptance:** a deliberate violation is rejected.

## P3 – Consolidate

### P3.1 – Split `ApplicationRouteNavigator` (E)
**Problem:** 1,384 lines and about 10 synchronization primitives cover initial
route startup, navigation, restart, retention, pending cleanup and shutdown.
**Change:** extract route state and leases, the navigation transaction
(load → prepare → commit → rollback) and restart coordination. Keep public
contracts unchanged.
**Acceptance:** existing `ApplicationRouteNavigatorTests` pass unchanged.
Do this as its own change, never inside a feature slice.

## P4 – Normalize contracts

### P4.1 – Timeout policy for external waits
**Change:** list startup steps that wait on IO, providers or the network with
`timeoutSeconds: 0` (for example Initialize Privacy and Load Local Guest
Profile). Give each a timeout, or record why it waits for the user.
**Acceptance:** a validator warns about an external wait without a timeout or a
recorded exemption.

### P4.2 – Reconcile changed public APIs with the ledger
**Change:** reconcile APIs changed by P1.2, P2.1 and P3.1 in the
[public API ledger](../.agents/knowledge/module-public-api-coverage-ledger.md).
**Acceptance:** the ledger matches source for every changed API.

### P4.3 – Background, resume and route reveal/leave contract (N3)
**Problem:** the startup documents cover launch, navigation and shutdown, but
not background, resume, interruptions or the moments a route is revealed and
left. Time-dependent route work has no defined start and stop point.
**Change:** document and implement the [background and resume](ApplicationFlow.md#7-background-and-resume)
rules on top of the Lifecycle module, and add route reveal/leave hooks to the
navigator contract.
**Acceptance:** focused tests cover pause, resume and route reveal/leave
ordering; a device check confirms pause and resume on Android and iOS.

## P5 – Enforcement

### P5.1 – Startup configuration build gate
**Change:** run pipeline validation, routing validation, the runtime mode check
(S1) and the progress weight rule (S2) together in one preprocess build gate.
**Acceptance:** a build fails on each deliberately broken configuration.

### P5.2 – Deliberate-violation tests for every new rule
**Change:** every rule added by P1, P2 and P4 gets a test that breaks it on
purpose.
**Acceptance:** each rule rejects its violation in the source gate or tests.

## P6 – Measured optimization

### P6.1 – Device startup baseline (H)
**Change:** measure Android and iOS Development Builds per phase, cold and warm,
online and offline, using `GameFlowRunner` frame samples.
**Acceptance:** a dated table of phase durations, worst frames and GC exists,
compared with the [startup targets](ApplicationFlow.md#2-targets): cold start
under 3 s (limit 5 s) and warm start under 1 s (limit 2 s) to the first
interactive screen. P6.2 and P6.3 start only after this baseline.

### P6.2 – Initialize Firebase early (S7)
**Problem:** on first launch Firebase initialization and the Remote Config fetch
share one 5 s budget in phase 10, so the first session often uses defaults.
**Change:** start Firebase initialization in the background after phase 4.
Initialization already survives caller cancellation.
**Acceptance:** the first-install measurement shows Remote Config ready more
often, with no added main-thread hitch.

### P6.3 – Parallelize independent startup work (H)
**Change:** if the baseline shows benefit, run Load Settings and Load Local
Guest Profile together and start the initial route preload right after phase 4.
**Acceptance:** measured startup time improves on the device without new
hitches.

### P6.4 – Report fully drawn when the first route is interactive (N1)
**Problem:** the project never calls `DiagnosticsReporting.CallReportFullyDrawn`,
so Unity reports it when the first scene loads, before the first route exists.
Android's time-to-full-display then measures the Bootstrap scene.
**Change:** on Android, call it once after Enter Initial Route reveals the first
route.
**Acceptance:** an Android Development Build shows the fully-drawn event after
the first route is revealed, and the P6.1 baseline uses it.

### P6.5 – Show a single splash sequence (N2)
**Problem:** the Unity splash (with logo) and the Splash phase both run, so the
player sees two splash sequences before Loading.
**Change:** per the [splash decision](ApplicationFlow.md#8-open-decisions)
(2026-11-28, option a), disable the Unity splash in Player Settings and keep the
game's Splash phase. Confirm the Unity 6 license allows it before building.
**Acceptance:** a cold start on both platforms shows one splash sequence, and
the P6.1 baseline is re-measured.

## Deferred gameplay track

Resume these when gameplay development starts. They are recorded here so the
findings are not lost.

| ID | Finding | Source |
| --- | --- | --- |
| GP.1 (F) | `MissionRewardedAdClaimService` holds a PlayerProgress operation while the ad plays, blocking edits, cloud reload and shutdown. Show the ad outside the operation, then re-check `Sequence` and commit. | `Features/Gameplay/Runtime/Mission/Rewards` |
| GP.2 (X) | `MissionSession.StartAsync` runs during route prepare, so the timer counts down behind the cover. Start the session clock only after the route is revealed. | `GameplayRouteContributor`, `MissionSession` |
| GP.3 (Y) | If `RecordAsync` fails, the result popup never opens. Show the result with a save-failed retry state. | `MissionNotificationCoordinator` |
| GP.4 (Z) | Returning to Menu loads Menu while gameplay still ticks. Pause the game clock when leaving the route. | `ApplicationRouteNavigator` override path |

GP.2 and GP.4 share one root cause: contributors have no "revealed" or
"leaving" lifecycle point. Design `OnRevealedAsync`/`OnLeavingAsync` hooks for
route contributors or leases as a P4 contract when this track resumes.
