# Application Flow

Approved standard flow for the Android and iOS application, agreed on
2026-11-28. It is the target that startup and navigation work is judged
against, not a statement that every rule is already implemented. How the code
runs today is in [Startup Flow](StartupFlow.md); open work items are in the
[Startup Hardening Plan](StartupHardeningPlan.md). Gameplay content is out of
scope: routes are described only as navigation targets.

Change this standard only by an explicit decision, and record the reason in the
Decisions section.

**Contents:** [Principles](#1-principles) · [Targets](#2-targets) ·
[Stages](#3-stages) · [Critical path order](#4-critical-path-order) ·
[Consent order](#5-consent-order) · [Route navigation](#6-route-navigation) ·
[Background and resume](#7-background-and-resume) ·
[Open decisions](#8-open-decisions) · [Work items](#9-work-items)

## 1. Principles

- The first interactive screen waits only for what it needs. Everything else
  starts after the player can interact.
- A valid visual owner (splash, loading screen, transition cover or route)
  covers every moment between launch and the first route, and every route
  change.
- Consent is resolved before any tracking or advertising SDK initializes.
- Every wait on IO, a provider or the network has a timeout, or a recorded
  reason why it needs none (the step's `untimedReason`). A timed-out step that
  ignores cancellation is abandoned after a short grace period, so a timeout
  always bounds startup.
- Startup is called fast only after device measurement on both platforms.
  Compilation and Editor timings are not evidence.

## 2. Targets

Measured on Development Builds on the agreed reference devices for each
platform, from launcher tap to the first interactive screen:

| Start type | Target | Hard limit | Basis |
| --- | --- | --- | --- |
| Cold start | under 3 s | 5 s | Android vitals flags 5 s or longer as excessive |
| Warm start | under 1 s | 2 s | Android vitals flags 2 s or longer as excessive |
| Hot start | – | 1.5 s | Android vitals flags 1.5 s or longer as excessive |

- iOS has no published threshold; Apple's launch guidance (WWDC 2019) aims for
  a first frame within 400 ms. Use the same cold and warm targets as Android
  for the interactive screen.
- No visible hitch during the startup transition or route changes; frame cost
  is checked against the project's target-device frame budget.
- Record results in the Startup Hardening Plan baseline (P6.1).

## 3. Stages

| Stage | Owner | Does | Must not | Ends when |
| --- | --- | --- | --- | --- |
| 1. Launch | OS, Unity player | Starts the process and shows exactly one splash: the game's Splash phase ([decision](#8-open-decisions)) | Show the Unity splash or any second branded splash sequence | The Bootstrap scene runs |
| 2. Bootstrap | `UnityApplicationBootstrap`, composition root | Validates and installs features, builds the application, starts GameFlow | Load content, call SDKs or wait on the network | GameFlow is running |
| 3. Critical path | GameFlow under the Loading screen | Runs only the phases the first route needs ([order](#4-critical-path-order)) | Initialize analytics, ads or IAP; block on optional work | The first route is prepared |
| 4. Interactive | Route navigator | Activates the first route, reveals it, reports fully drawn (Android) | Start heavy work on the main thread in the same frames | The player can interact |
| 5. Session | Route navigator, routes | Navigates between routes ([route navigation](#6-route-navigation)) | Bypass the navigator or leave a route without a visual owner | The app goes to background or quits |
| Deferred services | `OptionalServicesStartup` | Starts analytics, advertising and IAP recovery after stage 4, independently | Fail or delay stage 4; hide a failed service | Each service is ready, failed or skipped, and visible as such |
| Background and resume | Lifecycle module and owners | See [section 7](#7-background-and-resume) | Rely on quit callbacks to save | – |
| Shutdown | Bootstrap | Reverse-order async shutdown ([Startup Flow §8](StartupFlow.md#8-shutdown)) | Dispose while cleanup is pending | All owned work is released |

## 4. Critical path order

The pipeline keeps the current 15 phases. Their order follows data dependencies:

1. Splash (if enabled) → Prepare and Enter Loading → release Bootstrap.
2. Initialize Persistent: shared services exist from here on.
3. Local profile and settings, then saved quality.
4. Connectivity: blocks only when the route policy is `OnlineRequired`.
5. Remote Config refresh in parallel with the first route preload. Remote
   Config falls back to cached or default values; the route preload is
   required.
6. Privacy consent, then analytics consent ([consent order](#5-consent-order)).
7. Prepare and enter the first route (stage 4), then start deferred services.

Allowed optimizations, each only after the device baseline shows a benefit
(P6.2, P6.3): start Firebase initialization in the background after
Persistent; run profile and settings loading together; start the route preload
right after Persistent.

## 5. Consent order

The same order applies on Android and iOS:

1. Request a consent information update on every launch (Privacy phase).
2. Show any required consent form; record a pending decision instead of
   failing startup.
3. iOS only: resolve App Tracking Transparency before the advertising SDK
   initializes, either through the consent platform or the advertising
   provider's own flow. Exactly one of them shows the system prompt.
4. Analytics collection stays disabled until consent allows it.
5. Advertising and analytics SDKs initialize only in deferred services, and
   ads are requested only when the consent service allows it.
6. Settings provides a privacy options entry point when the consent platform
   requires one.

## 6. Route navigation

- Every route change goes through the route navigator, which serializes
  navigation and keeps one visual owner: a navigation loading scene, or the
  shared transition when the route override says so.
- The transaction is load → prepare → commit → release previous route →
  reveal. Failure before commit restores the previous route; failure after
  commit still releases and reveals.
- Routes start time-dependent behavior only after they are revealed and stop it
  before they are left (planned route lifecycle hooks; see the plan's P4 work).

## 7. Background and resume

- **Going to background:** state is already persisted at its business commit
  point; do not depend on `OnApplicationPause` or quit callbacks to save
  critical data. Time-dependent systems pause; audio follows the platform's
  interruption rules.
- **Resume:** refresh connectivity status; refresh stale remote data only under
  its own staleness policy; never re-run the startup pipeline.
- **Low memory:** owners release caches they can rebuild, through the Lifecycle
  module's low-memory signal.
- **Interruptions** (full-screen ads, calls, system dialogs) are treated like
  background: time-dependent systems pause and resume with the app.

## 8. Open decisions

| Decision | Options | Status |
| --- | --- | --- |
| Splash | (a) only the game's Splash phase, Unity splash disabled (allowed on Unity 6, including Personal); (b) only the Unity splash, Splash phase off; (c) keep both | Decided 2026-11-28: (a). Not yet applied: today both are on (`m_ShowUnitySplashScreen: 1` and the Splash phase); P6.5 applies it |
| Startup failure | (a) a terminal startup failure covers the screen and shows a message asking the player to restart; (b) an in-app Retry that tears the application down and runs Bootstrap again | Decided 2026-11-28: (a), already implemented by `UnityBootFailureHandler`. GameFlow runs once per application, so (b) needs a Bootstrap-level restart and stays out of scope |

## 9. Work items

| Gap | Plan item |
| --- | --- |
| Android fully-drawn is reported when the Bootstrap scene loads, not when the first route is interactive | P6.4 |
| Two splash sequences | P6.5 (decision: keep only the game's Splash phase) |
| Background and resume contract is undocumented and unverified | P4.3 |
| Startup targets are not defined | Added to P6.1 acceptance |
| iOS tracking prompt order before advertising init is unverified | P1.5 |

## Decisions

- 2026-11-28: splash decision (a): the game's Splash phase is the only splash; the Unity splash is disabled.
- 2026-11-28: startup failure decision (a): show a restart message; no in-app
  retry.
- 2026-11-28: standard flow, targets and consent order approved by the user.
  Gameplay content is excluded until gameplay development resumes.
