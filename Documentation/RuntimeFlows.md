# Runtime Flows

Current behavior: how modules cooperate in each runtime flow of the Android and
iOS application, traced from source and configuration on 2026-11-29. Startup
detail is in [Startup Flow](StartupFlow.md); the target behavior is the
[Application Flow](ApplicationFlow.md) standard. Gameplay test content is out of
scope. Gap IDs (X1 and so on) are tracked in the
[refactor checkpoint](../.agents/knowledge/architecture-refactor-checkpoint.md).

Update this document when a flow gains or loses a participant, or a gap closes.

**Contents:** [Flow map](#flow-map) · [Memory](#memory) ·
[Background and interruptions](#background-and-interruptions) ·
[Connectivity and recovery](#connectivity-and-recovery) ·
[Input](#input) · [Gaps](#gaps)

## Flow map

| Flow | Participants, in order | Owner of the outcome |
| --- | --- | --- |
| Startup | Bootstrap → GameFlow (15 phases) → route navigator → optional services | GameFlow; see Startup Flow |
| Route change | Navigator: cover → load target scene (Scene, Addressables) → prepare → commit → release exited route → unload unused assets → reveal | `ApplicationRouteNavigator` |
| Popup or screen | UINavigation: load prefab (Resource) → instantiate → enter; `KeepAlive` targets stay cached inactive per scene scope | UINavigation target provider |
| UI feedback | Button → `GameUiSensoryFeedbackService` → Audio `PlaySfxAsync` (load clip, play, release) + Haptics | Audio |
| Settings change | Settings → synchronizers (Audio, Haptics, Localization, Quality) → persistence (0.5 s debounce) → Save | `GameSettingsPersistence` |
| Progress and cloud | PlayerProgress local journal (Save, off main thread) → cloud upload with retry and reconciliation | `GamePlayerProgressService`, cloud auto-save |
| Consent | Privacy (consent update and form) → analytics consent → analytics collection policy; ads and analytics start only in optional services | Privacy, Analytics coordinators |
| Purchases | Shop opens → IAP initialize or retry → purchase → verification → grant | Shop presenter, IAP |
| Full-screen ad | Ad guard acquires a game-time pause and input suspension → show → release | `GameAdvertisingPresentationGuard` |
| Background and resume | Lifecycle → Network refresh on focus; Analytics flush on background | Lifecycle subscribers |
| Low memory | Lifecycle `LowMemory` → Analytics flush, GameObject pools clear idle instances, Resource unloads unused assets (throttled) | Each cache owner |
| Shutdown | Bootstrap → reverse shutdown handlers → dispose | Bootstrap |

## Memory

- Scenes other than Bootstrap are Addressables. The `Scenes` group packs all six
  scenes into one bundle, and Persistent is always loaded, so that bundle never
  unloads. Assets used only by an exited route therefore stay in memory until
  Unity unloads unused assets. Since 2026-11-29 the navigator does that in its
  covered cleanup stage (X1, partly closed).
- `Default Local Group` packs UI click audio, menu popups, gameplay popups and
  gameplay content into one bundle. Any loaded item keeps the whole bundle open
  (X2). UI feedback sounds stay resident for the Persistent scene's lifetime
  through the Audio SFX bank, so a press no longer loads or releases them.
- Rebuildable caches: GameObject pools, the Resource unloader and inactive
  UINavigation `KeepAlive` targets react to `LowMemory`. Resident UI sounds are
  kept on purpose (small, and needed on every press).

## Background and interruptions

- Going to background: Analytics flushes; settings changes inside the 0.5 s
  debounce are not flushed (X5). PlayerProgress commits at its own business
  points and does not rely on pause callbacks.
- Resume: Network refreshes connectivity. Remote Config refreshes when the app
  resumes 12 hours or more after the last refresh, deferred until the Menu
  route, settled and online, because new values apply to gameplay Variables at
  once.
- Full-screen ads pause game time, input and game audio until the ad closes.

## Connectivity and recovery

- Analytics recovers when connectivity returns. IAP retries initialization when
  the Shop opens. Cloud progress retries through its own recovery workflow.
- Advertising initialization that fails (for example an offline start) is
  retried on reconnect or online resume, at most every 30 s. A retry refreshes
  a degraded consent state and never re-runs native SDK initialization.
- Connectivity checks back off from 3 s to 60 s while the internet or probe
  endpoint stays unreachable.

## Input

- Android back (Escape, gamepad East) in Menu closes the top popup; on the root
  Menu screen it moves the app to the background. Gameplay keeps its
  `ReturnToMenu` action on the same keys.

## Gaps

| ID | Gap | Planned batch |
| --- | --- | --- |
| X1 | Exited-route assets stay while the shared Scenes bundle is open | 5 (unload at route exit, done); 8 (split the Scenes group per scene plus a shared dependency group) |
| X2 | Default Local Group mixes lifetimes | 8 (groups by lifetime); UI audio churn closed in 6 |
| X3 | UINavigation `KeepAlive` cache ignored `LowMemory` | Closed in 6 |
| X4 | Game audio continued under full-screen ads | Closed in 6 |
| X5 | Settings debounce not flushed on background | 8 |
| X6 | No in-session Remote Config refresh policy | Closed in 7 (resume after 12 h, Menu only) |
| X7 | Advertising not re-initialized after an offline start | Closed in 7 |
| X8 | No Android back handling | Closed in 6 (Menu); Gameplay uses `ReturnToMenu` |
| X9 | Route reveal and leave hooks missing | Startup Hardening Plan P4.3 |
