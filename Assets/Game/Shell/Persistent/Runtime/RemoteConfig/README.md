# Shell Remote Config

Checked against the code: 2026-12-22, commit 3bddc550.

## Purpose
Installs the core [Remote Config module](../../../../../UnityArchitect/Modules/RemoteConfig/README.md) in the
Persistent scene and refreshes the values when the app returns after a long time in the background. It does not
declare keys or defaults; the game's `RemoteConfigConfig` does. Layer: Shell.

## When to use
- Read a remote value: the core module (`IRemoteConfigService`, or a Variable it writes).
- Change when values refresh after a resume: this part.

## Setup and use
`RemoteConfigServiceInstaller` in the Persistent scene, after `SaveServiceInstaller`, with a `RemoteConfigConfig`
(the game's feature set can replace it through `GameConfigOverrides`). The startup flow fetches once.

## Flow
1. Startup fetches during the loading screen (`Shared/Flow/Steps/RefreshRemoteConfigGameFlowStep.cs`).
2. On resume after 12 hours or more in the background (wall clock, because Android's monotonic clock stops while
   the device sleeps), `RemoteConfigResumeRefresher` queues a refresh (`RemoteConfigResumeRefresher.cs`).
3. The queued refresh runs at a safe point, checked once per frame: on the initial (menu) route, not navigating, and
   online. Without routing services it never runs (`RemoteConfigServiceInstaller.cs`).

## Extending
- Configure: `RemoteConfigConfig` (keys, defaults, provider).
- The refresh interval (`RefreshAfterHours`, 12) and the safe point are code, not config.

## Must not break
- Values are never refreshed during gameplay or navigation: new values write straight to gameplay Variables.
  `RemoteConfigResumeRefresherTests`.

## Used by
- Shell: `RefreshRemoteConfigGameFlowStep`, Analytics (`AnalyticsServiceInstaller`,
  `AnalyticsConnectivityRecoveryCoordinator`), `IAPServerPurchaseReporterFactory`, the Remote Config debug page.
- Template `level-base`: `GameplayFeatureInstaller` and `GameplayRouteContributor.Level`, for keys such as the
  win-double first level.
- Search for `IRemoteConfigService`.

## Decisions
- 12 hours follows Firebase's production minimum fetch interval; refresh only where new values cause no visible jump
  (Firebase guidance, quoted in `RemoteConfigResumeRefresher`).

## Tests
`RemoteConfigResumeRefresherTests` in `UnityArchitect.Game.Tests`
(`Assets/Game/Shell/Tests/Editor/Persistent/RemoteConfig`). No test: the installer's safe-point wiring.

## Editor and device
On a device, background the app for over 12 hours (or change the device clock), resume on the menu and check the
log for the refresh.
