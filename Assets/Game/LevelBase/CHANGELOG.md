# Changelog

Changes to the `template/level-base` template. Changes to the core and the shell are in the root `CHANGELOG.md`,
which comes from `main`.

## [Unreleased]

### Added
- `Tasks/LevelGame.md` says which Addressables groups levels and what they share go to.
- Mission has two levels (`MissionLevelCatalog`) and a Next button on its win popup.
- `Tasks/LevelGame.md` and the landing page start a new game from the core's one guide, *A game* in
  `Documentation/Templates.md`, instead of a copy of this branch.
- Task guide `Tasks/LevelGame.md`: making a level game from the template, step by step with its rules and checks;
  the landing page links it.
- Debug popup: the level number field opens the number keyboard.
- Win double: a rewarded button on the level result popup pays the win's rewards once more (`ILevelWinDouble`,
  `GameplayConfig` placement / tracking placement / first level + remote key, `win_x2_first_level`);
  `LevelResultPopupView.doubleRewardAmountText` (optional) shows twice the win on the button.
- Adjust in the template (`AdjustConfig` with empty tokens, Adjust provider, composite `AnalyticsProvider` with
  Firebase) and the interstitial keys `inter_first_level`, `inter_level_interval`, `inter_cooldown_seconds` in
  `LevelBaseRemoteConfig`; Gameplay README "Set up a new game".
- Gameplay Config `Interstitial Show On First Due Win`: the level win interstitial shows on the first win past the
  first level and cooldown, then keeps the level interval.
- Tracking placements in Gameplay Config: the level win interstitial's ad events report `level_end` and the level win
  rewards' `resource_earn` reports `level_win`, both picked from the game's `TrackingConfig`.
- Level tracking: `level_exit` each time the app goes to the background mid-level, with the `level_end` parameters
  and `result` `exit`; `result` `replay` for a retry during play; user property `current_level_n`.
- The level result popup shows the paid reward arriving: it reserves the reward when it opens and, on Next or Home,
  flies it from `rewardRoot` into the coin counter before it closes and the interstitial shows. The template's
  `LevelResultPopup` has a reward row (`rewardRoot`, amount) and a coin counter in a safe-area header.
- `ILevelContinuation` gives the level Play opens next without a gameplay scene, and `NextLevelLabelView` (with
  `NextLevelLabelPresenterBinder`) shows it on a Menu, such as "Level 10" on the Play button.
- Package `levelbase` (`0.1.0-beta.3`): the template installs from the registry on top of the shell. Its feature set
  supplies the AppLovin MAX advertising configuration, the Firebase analytics provider and a remote config with the
  Firebase source, which the shell no longer ships.

### Changed
- The template's tests and Editor tools sit at its root (`Tests`, `Editor/Level`), as D13 lays them out; assemblies and
  GUIDs are the same.
- Comments follow B4: only interfaces and base classes explain contracts, a method keeps one line where the code cannot
  say why. No behavior changed.
- Changelog and open work of the template moved to `Assets/Game/LevelBase/CHANGELOG.md` and
  `Assets/Game/LevelBase/Backlog.md`; the root `CHANGELOG.md` and `Documentation/Backlog.md` are `main`'s.
- Mission: each function (`Hud`, `Input`, `Rewards`, `Player`, `Orbs`) splits its files by kind (`Runtime`,
  `Prefabs`); the snapshot channel asset is in `Events`; `World/` is gone.
- READMEs: the Gameplay layout lists `Tutorial`, `Debug` and the win parts in `Result/Runtime/Win`; the landing page
  starts a game with Game Setup and adds modes under `Assets/Game/<Game>/Gameplay/<Mode>`.
- Level result popup: Next, retry, skip and back home only lock the buttons while they run, as the double reward
  does, instead of showing the busy look.
- Level tracking follows the studio tracking template: `play_type` `next` → `win_continue`, `play_duration` in
  milliseconds, no `mode` parameter.
- Win rewards pay every won attempt, replays included: the grant id is `level_win_<mode>_<level>_<run>`
  (`LevelOutcome.RunId`). A re-settled win of the same attempt still pays nothing more.

### Fixed
- Mission shows its win or lose popup after every attempt, not only the first one since the gameplay scene opened.
- A won level is saved also when another save lands first, and a save that fails is tried twice more, one second apart.
  When it still fails, the player can retry the level.
- Level result popup: Next and back home start the win interstitial and go on at once instead of waiting for it
  to close, so an ad whose close callback never arrives no longer leaves the player on the finished level.
- `Services/Adjust/AdjustConfig` lists MAX ad revenue under `applovin_max`, so it reaches Adjust.
- Mission: the rewarded-ad win claim goes through `GameRewardedAds`, so a removed rewarded format gives the coins
  without an ad instead of reporting the ad unavailable.
- A mode that revives could not leave `AwaitingRevive`: `LevelSession.ReviveAsync` and `LevelSession.DeclineRevive`
  let the mode's own revive popup resume the attempt or settle the loss and show its result.
- A win paid nothing when the player paused and retried or returned to the menu during the win delay: the flow now
  pays as soon as the win is saved. Tests cover each path of the level flow (`GameplayLevelModeTests.Paths`).
