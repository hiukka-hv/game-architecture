# Changelog

## [1.0.0-beta.35]

- The Mission sample has two levels (`MissionLevelCatalog`) and a Next button on its win popup.
- **Fix:** Mission shows its win or lose popup after every attempt, not only the first one since the gameplay scene
  opened, so a retry no longer ends without a popup.

## [1.0.0-beta.34]

- **Fix:** a won level is saved also when another save lands first, and a save that fails is tried twice more, one
  second apart. When it still fails, the player can retry the level. Needs core 1.0.0-beta.85.

## [1.0.0-beta.33]

- Folders follow the functions of the game: `Gameplay/Flow` is gone, its parts are in `Gameplay/Level`, `Pause`,
  `Result`, `Runtime` and `Prefabs`. Files keep their GUIDs, so references in a game stay valid.
- The level prefab cache, the transition cover and the route lease are classes of their own.
- Mission is split by function, and its orbs leave the session.
- Template READMEs match the code. Needs core 1.0.0-beta.83.

## [1.0.0-beta.32]

- The sample's feature sets are in `GameFeatures`, outside `Resources`; Sync Addressables registers them. Needs core
  1.0.0-beta.81.
- The Gameplay route is recognised by its id, so another copy of the route asset in a build still opens the level.

## [1.0.0-beta.31]

- **Fix:** `level_exit` is no longer sent when a full-screen ad covers a level; only when the player leaves the app.
- The Gameplay scene closes popups in the way before a tutorial step shows. Needs core 1.0.0-beta.80.

## [1.0.0-beta.30]

- Debug popup: the level number field opens the phone's number keyboard. Needs core 1.0.0-beta.77.

## [1.0.0-beta.29]

- Level result popup: Next, retry, skip and back home only lock the buttons while they run, as the double reward
  does; no button switches to its busy look any more, so the win popup looks the same whichever button was pressed.

## [1.0.0-beta.28]

- Win popup: x2 waits for the coin flight to finish before closing and opening the next level.

## [1.0.0-beta.27]

- Win popup: Claim and x2 stay visible with input disabled during the rewarded ad.
- A win popup can specify a reward flight origin independently of its button artwork.

## [1.0.0-beta.26]

- Win popup: starting the rewarded ad hides Claim and x2. A completed ad pays the bonus and opens the next
  level immediately. A skipped or failed ad restores both available buttons.
- Result popup: Home navigation continues after the popup is dismissed.

## [1.0.0-beta.25]

- Level result popup: Next and back home start the win interstitial and go on at once; they no longer wait for the
  ad to close. On Android an ad whose close callback never arrived (the app left and reopened from its icon while
  it showed) held the player on the finished level. The next level or the menu now loads behind the ad.

## [1.0.0-beta.24]

- Debug popup: Back, Replay, Next and Play level save the level they open as the next to play, lower than the
  progress or not, so the game reopens there (`ILevelCampaignCurrent`, `GameplayLevelFlow.PlayLevelAsCurrentAsync`).
  The level test keeps it in memory.

- Win double: `LevelResultPopupView.doubleRewardAmountText` (optional) shows on the double button what its ad ends
  with, twice the win, such as 300 for a 150 coin win; the claim keeps the win's amount until the ad pays.

## [1.0.0-beta.22]

- Win double: `LevelResultPopupView.doubleRewardButton` (optional) offers a rewarded ad on a won level that paid,
  from `GameplayConfig` > Level Win Double First Level (or its remote config key) on; once watched the win's
  rewards are paid again as a `rewarded_ad` grant, once per attempt, reported under the double's tracking
  placement. `ILevelWinDouble` can be replaced. The sample popup and configs use it.

## [1.0.0-beta.21]

- The sample `AdjustConfig` lists AppLovin MAX ad revenue under `applovin_max`, the key the MAX gateway reports,
  so ad revenue reaches Adjust. Needs Adjust 1.0.0-beta.6.

## [1.0.0-beta.20]

- The LevelBase sample sends analytics to Firebase and Adjust through a composite `AnalyticsProvider`; its
  `AdjustConfig` has empty app tokens, so Adjust stays off with one warning until a game fills them.
  `LevelBaseRemoteConfig` declares `inter_first_level`, `inter_level_interval` and `inter_cooldown_seconds`.
- Needs core 1.0.0-beta.57 and Adjust 1.0.0-beta.5.

- Back home on a won level's result popup shows the win interstitial when it is due, after the coins fly and
  before leaving for the menu, as Next does; skipping the ad through Back home is no longer possible.

## [1.0.0-beta.19]

- **Breaking:** the template's Gameplay scene, prefabs and configs ship as the **LevelBase** sample instead of
  package content; the package keeps the scripts. A game imports it and moves it into its own folder with
  *Game Setup > Package samples > Import And Move*; GUIDs are kept, so an existing game's references resolve to
  its own copies. Needs core 1.0.0-beta.45.

## [1.0.0-beta.18]

- `GameplayScreenConfig` marks its prefab with `[ScreenPrefab]`, so *Customize Screen For Game* gives a game
  a variant of the Gameplay screen and its own config. Needs core 1.0.0-beta.44.

- The Mission example ships as a Package Manager sample (`Samples~/Mission`) instead of package content, so games
  compile none of it. Its mode, level address and Addressables manifest moved into the sample
  (`MissionGameplayConfig`, `MissionLevelModeCatalog`, `MissionAddressablesManifest`); the template's own
  `GameplayConfig` now names no mode and `Level1`. Needs core 1.0.0-beta.44 (an Example's configs replace the
  template's).

## [1.0.0-beta.17]

- The Gameplay scene mounts its screen from the prefab that `GameplayScreenConfig` names, so a game shows its own
  gameplay screen by supplying that config; the scene no longer holds a `GameplayScreen` instance. Needs core
  1.0.0-beta.43 (`UnitySceneContentMount`).

## [1.0.0-beta.16]

- A game can replace the template's logic from its own installer: `ILevelWinInterstitial`, `ILevelWinRewards` and
  `ILevelAnalytics` are now registered through these interfaces, next to `IGameplayModeSelector`. See the Gameplay
  README, "Replace the template's logic". Needs core 1.0.0-beta.42 (`ReplaceSingleton`).

## [1.0.0-beta.15]

- Mission: claiming the win reward with a rewarded ad gives the coins without an ad when the rewarded format is
  removed (Debug sheet or a remove-ads pack); before, the claim reported the ad unavailable.
- Needs core 1.0.0-beta.41: IAP purchases in the Editor, rewarded ads for removed formats, tutorial Shape
  highlight, analytics sending each event right away.

## [1.0.0-beta.14]

- Needs core 1.0.0-beta.34: on-screen logs (Game Runtime Config), Localized Text previews in the Editor, Analytics
  `Log Events On Device`, shared popup transitions and the optimizer fixes.

## [1.0.0-beta.13]

- Gameplay Config `Interstitial Show On First Due Win`: the level win interstitial can show on the first due win,
  then keep the level interval.

## [1.0.0-beta.12]

- Gameplay Config: the level win interstitial reports the tracking placement `level_end` and the level win rewards
  `level_win`, picked from the game's `TrackingConfig`. Needs core 1.0.0-beta.20.

## [1.0.0-beta.11]

- Level tracking follows the studio tracking template: `play_type` `win_continue`, `result` `replay` for a retry
  during play, `play_duration` in milliseconds, no `mode`; `level_exit` each time the app leaves mid-level; user
  property `current_level_n`.
- Core 1.0.0-beta.17: `TrackingConfig` and `[TrackingPlacement]`, tracking names from the studio template.

## [1.0.0-beta.10]

- Level tracking: `level_exit` once per attempt when the app goes to the background mid-level (`result` `exit`).
- Core 1.0.0-beta.14: Adjust provider package, composite analytics, `ad_request`, `iap_show` and `iap_click`.

## [1.0.0-beta.9]

- `LevelMode.IsOpening`: the level tutorial's start signal also waits until the mode's opening is over, so a
  tutorial never points at a board still arriving. False by default; `GameplayLevelFlow.LevelBegun` follows `Begin`.

## [1.0.0-beta.8]

- The template's `LevelResultPopup` is a working example of the reward arriving: a reward row (`rewardRoot`,
  amount) and a coin counter in a safe-area header that the reward lands in.

## [1.0.0-beta.7]

- Requires core 1.0.0-beta.11 (Reward Presentation).
- The level result popup shows the paid reward arriving: it reserves the reward when it opens and, on Next or Home,
  flies it from `rewardRoot` into a coin counter on the popup before it closes and the interstitial shows.

## [1.0.0-beta.6]

- Retry is as smooth as Next: the playing level's prefab stays loaded while it plays, so releasing an attempt no
  longer unloads it and a retry instantiates it again without loading it. The route holds one more asset handle.
- `GameplayConfig > Level Transition`: a retry fades a full-screen cover in, replaces the level and fades it out.
  The cover is the `LevelTransitionFade` prefab (0.2 s in, 0.3 s out, unscaled time); the template assigns it.

## [1.0.0-beta.5]

- Requires core 1.0.0-beta.10: the Shop lists IAP packs (rewards, purchase limit, timed sale) and new purchases can
  be reported to a backend. See core's `Shell/Persistent/Runtime/IAP/README.md`.

## [1.0.0-beta.4]

- `GameplayConfig > Return Home From Level`: from that level on, Next on a won level goes back to the return route
  after the interstitial instead of opening the next level. 0, the default, keeps opening the next level.

## [1.0.0-beta.3]

- Requires core 1.0.0-beta.9 (the pause popup's Retry works while playing), applovin-max and firebase 1.0.0-beta.2.
- Win rewards pay every won attempt, replays included, as soon as the win is saved: pausing and retrying or leaving
  during the win delay keeps the reward.
- A mode's own revive popup resumes or declines through `LevelSession.ReviveAsync` and `DeclineRevive`; a declined
  revive shows the loss. The template has no revive popup; revive stays off by default.

## [1.0.0-beta.2]

- First bundled release over git; includes the mode pause route and the pause popup's Retry.
