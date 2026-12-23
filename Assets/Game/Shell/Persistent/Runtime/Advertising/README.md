# Shell Advertising

Checked against the code: 2026-12-22, commit 3bddc550.

## Purpose
How the shell installs the core [Advertising module](../../../../../UnityArchitect/Modules/Advertising/README.md) and
adds what every game on `main` shares: ad removal (by purchase, by a pack's reward, by debug), rewarded ads that
respect removal, pausing the game while a fullscreen ad shows, and retrying advertising after an offline start. It
does not choose placements, ad units or when an interstitial is due; the game's configuration and the template do.
Layer: Shell.

## When to use
- Show a rewarded ad: `GameRewardedAds`, never `IAdvertisingService` directly, so a removed format still pays.
- Ask whether the player removed a format: `AdRemoval`.
- A claim button with an ad: use Rewards' `RewardClaims`, which calls `GameRewardedAds`
  ([Rewards](../Rewards/README.md#claiming-rewards)).
- Interstitials, banners and placement rules: the core module.

## Setup and use
- `AdvertisingServiceInstaller` in the Persistent scene. Its `AdvertisingConfiguration` usually comes from the game's
  feature set (`GameConfigOverrides`); without one nothing is installed and optional consumers skip ads.
- For Remove Ads, set the configuration's access policy factory to an `AdRemovalPolicyFactory` asset
  (*Game > Advertising > Ad Removal Policy*) and list the formats the purchase removes (default banner, mrec,
  interstitial, app_open; rewarded stays).

```csharp
bool earned = await rewardedAds.ShowAsync(placementId, trackingPlacement, cancellationToken);
```

## Flow
1. The installer builds `UnityAdvertisingModule` with `GameAdvertisingPresentationGuard`, which pauses game time,
   input and game audio while a fullscreen ad holds the screen (`AdvertisingServiceInstaller.cs`).
2. With `AdRemovalPolicyFactory`, `AdRemovalAccessPolicy` blocks every placement whose format is in `AdRemoval`
   and re-evaluates when it changes, hiding a visible banner (`AdRemovalAccessPolicy.cs`).
3. `AdRemovalEntitlementSync` applies the IAP remove-ads entitlement at startup and when it is granted
   (`AdRemovalEntitlementSync.cs`); `AdRemovalProgressSync` applies a saved `remove_ads` reward whenever progress
   opens or changes (`AdRemovalReward.cs`). Both only add removals.
4. `GameRewardedAds.ShowResultAsync` returns `RewardEarned` without an ad for a removed format; otherwise it raises
   `Requested`, shows the ad and starts a load when none was ready (`GameRewardedAds.cs`).
5. `AdvertisingRecoveryCoordinator` retries a failed or unable start when the connection returns, or when the app
   resumes while online, at most once per 30 seconds, and reloads placements whose provider gave up
   (`AdvertisingRecoveryCoordinator.cs`).
6. `AdvertisingFailureLog` logs each failed start, load or show as a warning with the placement, the network's error
   code and the next retry; the same failure at most once a minute (`AdvertisingFailureLog.cs`).
7. `AdsDebugSection` adds a toggle per format to the Debug popup; debug removal lasts for the session and never
   restores a purchased removal (`AdsDebugSection.cs`).

## Extending
- Configure: the `AdvertisingConfiguration` and the formats on `AdRemovalPolicyFactory`.
- Add: a pack that removes ads lists a `remove_ads` reward item ([IAP](../IAP/README.md)).
- Replace: another access policy factory on the configuration; ad removal then no longer blocks placements, while
  `GameRewardedAds` still pays a removed format.

## Must not break
- Saved data: progress section `ads.removal` (`AdRemovalData.Removed`, version 1, optional), reward kind
  `remove_ads`. Guarded by `AdRemovalRewardTests`.
- A removed rewarded format pays without an ad; debug never restores a purchase. `AdRemovalTests`.
- `GameRewardedAds.Requested` fires before each shown ad and not for a removed format; ad tracking listens to it.
  `AdRemovalTests` covers the removed case.
- Recovery retries once per reconnect and is throttled. `AdvertisingRecoveryCoordinatorTests`.
- The presentation guard pauses time, input and audio: no test.

## Used by
- Shell: `Rewards/Claims/RewardClaims.cs`, `RewardsServiceInstaller.cs`, `Tracking/AdTrackingObserver.cs`,
  `Tracking/TrackingServiceInstaller.cs`, the IAP pack tests.
- Template `level-base`: the Mission example's rewarded claim and win popup.
- Games: their rewarded boosters and offers. Find more with a search for `GameRewardedAds` and `AdRemoval`.

## Decisions
- Rewarded ads go through one wrapper so removal, tracking and reloading behave the same everywhere.
- A removed rewarded format grants the reward: the player paid to skip ads.
- A pack's `remove_ads` reward is saved in progress, apart from the store's remove-ads entitlement; both only add
  removals (`AdRemovalProgressSync.Apply`). Why two sources was not recorded.

## Tests
`AdRemovalTests`, `AdRemovalRewardTests`, `AdvertisingRecoveryCoordinatorTests`, `AdvertisingFailureLogTests` in
`UnityArchitect.Game.Tests`
(`Assets/Game/Shell/Tests/Editor/Persistent/Advertising`). Run them with
[Automation](../../../../../../Tools/UnityArchitect.Automation/README.md). No test: `GameAdvertisingPresentationGuard`,
`AdvertisingServiceInstaller` wiring.

## Editor and device
The Editor shows the provider's simulated ads. On a device check: a rewarded ad pays once, the game stays paused
while an ad shows, banners hide after Remove Ads, ads load after starting offline and reconnecting.
