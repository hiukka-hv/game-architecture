# Gameplay

The level base of `template/level-base`. It owns the gameplay route: it loads a level prefab, runs the rules of a
mode on it, saves progress per mode, and shows the result. The sample mode lives in its own feature,
[Mission](Examples/Mission/README.md); a game adds its modes in its own folder.

## Layout

The gameplay scene's feature, split by function ([Naming](../../../../Documentation/Naming.md#folder-layout)).

| Folder | Holds |
| --- | --- |
| `GameFeatures` | `GameplayFeatureSet`: installers prefab, scene, route, play route, text and input |
| `Configs` | Route, scene, popup catalog, input actions and text: structure, a game does not edit them |
| `Configs/Settings` | `GameplayConfig` and `LevelModeCatalog`: values a game sets |
| `Scenes` | `Gameplay.unity` |
| `Runtime`, `Prefabs` | **The flow every game uses and never edits**, scene-wide parts: installer, config, scene context, analytics, the gameplay screen; `GameplayFeatures` (installers) and `GameplayScreen`. The assembly `UnityArchitect.Game.LevelBase` sits at `Gameplay`'s root and covers every function folder |
| `Level` | Campaign, route content, level flow, modes, the level frame, the next-level label; `LevelTransitionFade` |
| `Result` | Result popup base, the default level result popup and its prefab; `Runtime/Win`: win rewards, win double and the win interstitial |
| `Pause` | The default pause popup and its prefab: Resume, Return to Menu (Home) and Retry |
| `Tutorial` | The level start signal for tutorials |
| `Debug` | The Level section of the Debug popup |
| `Examples/` | **Examples a game copies** (*Copy Example To Game*); the package ships them as Package Manager samples (`Samples~`), not as package content |
| `Examples/Mission` | The sample mode, with its own feature set (Layer `Example`), assembly, tests, `MissionGameplayConfig` and `MissionLevelModeCatalog` (they replace the template's while no game is loaded) and `MissionAddressablesManifest` (marked Examples) |
| `../Editor` | Level tools (`Level`) with their assembly, and the flow's Addressables manifest |
| `../Tests` | Tests of the flow (`Editor`) and what the examples' tests also use (`Support`), each with its own assembly |

## Flow

1. **Enter gameplay.** The route resolves the selected mode from `GameplayConfig > Mode Catalog` and creates its
   campaign. The first match wins: the mode's own `CreateCampaign`, then the editor's Play This Level override,
   then the mode's `LevelCatalog`, then the config's single `Level Address`.
2. **Load.** The Addressable level prefab is instantiated. A world-space mode (`UsesWorldSpace`) is placed in the
   gameplay scene; a UI mode is placed under the level root. Every `ILevelSessionReceiver` in the prefab is bound,
   then the mode runs `PrepareAsync` and `Begin`; the playing level's prefab stays loaded (so a retry does not load
   it again) and the next level is preloaded. The tutorial start signal
   (`GameplayConfig > Tutorial Level Start Signal`, argument the level number) is raised once the route transition
   ends and the mode's opening is over (`LevelMode.IsOpening`, false by default: override it while pieces still
   arrive after `Begin`), so a tutorial never shows over the loading screen or a board still moving; it is dropped
   if the level ends first. A mode does not raise it itself.
3. **Play.** The mode reports the outcome through `LevelSession.ReportWinAsync` or `ReportLose`. A win is saved
   under `gameplay.campaign.<modeId>`; a save that fails is tried twice more, one second apart, before
   `ReportWinAsync` throws. The player can then retry the level.
4. **Result.** After the mode's `Win Delay` or `Lose Delay` (game time, so it stops while paused),
   `IGameplayLevels.OutcomeSettled` is raised and the result popup opens.
5. **Next.** `NextAsync`, `RetryAsync`, `SkipAsync` (a loss counts as passed when the catalog allows it) and
   `PlayLevelAsync(n)` replace the current level. Leaving the route releases the level, the kept prefab and the
   preload.

### The gameplay screen

`Gameplay.unity` holds only the scene services, `GameplayCanvas` and `PopupRoot`. `GameplayCanvas/GameplayScreen`
is a `GameplayScreenMount`: when the scene starts it mounts the prefab that `GameplayScreenConfig` names
(`Configs/GameplayScreenConfig.asset` names `Prefabs/GameplayScreen.prefab`) and runs its view roots with the
scene. A game shows its own screen by adding its own `GameplayScreenConfig` to its feature set's configs. The prefab
keeps a `UnityUIScope` on its root, a `GameplayView`, a `GameplaySceneContext` and the presenter binder, and no
installer.

## Route content

Data that only a mode reads is not loaded at boot. Each mode feature derives a loader from
`GameplayRouteContentLoader<TContent>` and registers it as an `IApplicationRouteContentLoader`: the navigator loads
it before the gameplay scene and releases it after the scene unloads (see the route flow in
[Shell README](../../Shell/README.md#application-routing)). Gameplay itself knows no mode.

| Where | What | Example |
| --- | --- | --- |
| `GameplayConfig` (boot) | Routes, mode catalog, pause and result popups: what the menu and the save need | Mode ids, unlock rules |
| Mode content asset (route) | Settings only that mode uses, Addressable | `MissionModeConfig` at `MissionModeConfig` |
| Mode content loader | Checks the asset in `Build` and returns what it serves | `MissionContentLoader` |

Use [Mission](Examples/Mission/README.md) as the reference for a new mode feature. In the mode, resolve the loader with
`session.GetService<TLoader>()` and read content with `Require<T>()`, which throws outside gameplay. Never register
route content itself in a feature installer: that loads it at boot and keeps it for the whole session.

## Add a mode

1. Derive from `LevelMode`. Override only what the mode needs:

   | Member | Default | Override when |
   | --- | --- | --- |
   | `UsesWorldSpace` | false | The level is made of world objects seen by the main camera |
   | `EnterAsync`, `ExitAsync` | nothing | Create and release what lives for the whole route, such as the HUD |
   | `ShowsResultPopup` | true | The mode presents its own results |
   | `CreateCampaign` | null | Levels come from somewhere other than a `LevelCatalog` |
   | `PrepareAsync`, `Begin`, `ReleaseAsync` | nothing | Wire, start and undo the level |
   | `CanRevive`, `TryReviveAsync` | no revive | A lost attempt can continue |
   | `RequiredLevelComponents` | none | Level prefabs must contain components the mode requires |

   Revive is opt-in, and the template has no revive screen. A mode whose `CanRevive` returns true leaves a lost
   attempt waiting (`AwaitingRevive`: no result popup, Retry refused) until the mode's own revive popup calls
   `LevelSession.ReviveAsync` to resume (through `TryReviveAsync`) or `LevelSession.DeclineRevive` to settle the
   loss and show its result popup. Keep `CanRevive` false until that popup
   exists.

   The gameplay screen has no controls of its own. A mode that wants pause or return-to-menu puts the buttons in
   its HUD (created in `EnterAsync` under `route.Scene.ModeHudRoot`) with a `GameplayControlButtons` component and
   binds it to `route.FindService<IGameplayControls>()`; Mission does this.

   Popup routes have one default and one override each: `GameplayConfig` holds the pause and level result routes
   every mode uses, and a mode's entry in the mode catalog may set its own Win, Lose and Pause routes; an empty
   entry uses the default.

   Return-to-menu, the pause popup and the result popups go to `GameplayConfig.ReturnRoute`. It is empty in the
   template, so they go to the application's first route: the shell Menu, or a game's own Menu when its feature set
   replaces the first route. Assign it only to send players somewhere else, such as a level map.

   Per-attempt state lives in `[NonSerialized]` fields reset in `PrepareAsync`. Get scene and app services with
   `session.GetService<T>()` and level components with `session.Require<T>()`.

   A world-space level that must play the same on every screen puts a `LevelScreenFrame` on its root and
   authors everything played inside its design frame (1080x1920 portrait by default; the Scene view shows the
   frame, what a 19.5:9 phone and a 4:3 tablet see, and in Play Mode the camera's view). The camera grows so the
   whole frame fits the safe area; listen to `Fitted` and use `View` to stretch background art to the screen.
   HUD parts sit on the screen edges by default; one that must stay on the play area instead gets a
   `LevelFrameEdgeFollower` and the mode calls `Follow(frame)` with the level's `LevelScreenFrame`.
2. Create **Game > Gameplay > Level Mode**, set its id, pick the class under *Mode* and add it
   to the mode catalog.
3. The mode inspector lists authoring mistakes: blank, repeated or non-Addressable level addresses, a loop start
   past the last level and level prefabs without the mode's required components. A test fails on the same issues.
4. Optional settings on the definition: `Unlock At Level` and `Unlock By Mode Id`, the win and lose delays, and popup
   routes that replace the shared ones for this mode.

## Add levels

1. Make each level a prefab (variants of one base prefab work well) and mark it Addressable, a game's in
   the group `Levels` ([which group](../../../../Documentation/Tasks/Addressables.md)).
2. Create **Game > Gameplay > Level Catalog**, list the addresses in play order (or, for many
   levels, set an **Address Format** and **Level Count**; see [Level tools](#level-tools)) and assign it to the mode
   definition.
3. Catalog options:
   - `Loop From`: the 1-based level the loop restarts from after the last one; 0 ends the campaign.
   - `Loop Order`: `InOrder` or `Shuffle`. For a shuffle press **Generate Loop Order**: it stores `Loop Round Count`
     shuffled rounds of levels `Loop From`..last in the catalog (from `Shuffle Seed`, so the same settings give the
     same rounds; a round never starts with the level the previous one ended on). Players meet the rounds in order
     and then from round 1 again, on every device. The order only changes when you generate it again, so adding
     levels does not move players already in the loop; the inspector warns when the settings no longer match.
   - `Next Level When Lose`: offers Skip after a loss.
   - `Remote Variant Key`: a remote config key whose string value is appended to every address, for A/B level
     sets. Pick it from the keys declared in the Remote Config Manager (a String key).

Objects that should be saved to a level JSON implement `ILevelDataParticipant` or derive `LevelDataBehaviour<T>`; see
the [Level Flow module](../../../UnityArchitect/Modules/LevelFlow/README.md#level-data). The [level tools](#level-tools)
export and import it.

## Results

`LevelResultPopup` (route `gameplay.level-result`) is shared by every mode. It shows the title and level number and
offers Next, Retry, Skip and Menu according to the outcome. To change it:

- Restyle the prefab, or derive from `LevelResultPopupView` for extra controls.
- Give one mode its own popup through the win or lose route on its definition. The popup receives a `LevelOutcome`.
- Return `false` from `ShowsResultPopup` and listen to `IGameplayLevels.OutcomeSettled` to present results yourself.
  Mission does this.

`GameplayConfig > Level Transition` is a prefab (`Level/Prefabs/LevelTransitionFade`: a full-screen black cover
on its own Canvas) that hides a retry: the cover fades in, the level is replaced, and it fades out. Restyle the
prefab or point the field at a copy for another look; its fade times are on the prefab. Empty retries without it.

`GameplayConfig > Return Home From Level` sends players back to the return route instead of the next level: from
that level on, Next on a won level shows the interstitial as usual and then leaves for the menu. The win is already
saved, so the menu's Play opens the next level. 0 (the default) always opens the next level.

Back home on the result popup of a won level works like Next: the coins fly into their counter, the popup closes,
the interstitial starts when it is due (`ILevelWinInterstitial`) and the game leaves for the return route at once.
Neither way waits for the ad to close: the next level or the menu loads behind it, so an ad whose close callback
never arrives (on Android, the app left and reopened from its icon while the ad showed) cannot keep the player on
the finished level. A lost level goes home with no interstitial. While one button runs, every button of the popup
is locked. They are only locked, never turned into a busy spinner, for every button alike:
the coins flying or the ad playing shows the wait.

## Next level on the Menu

`ILevelContinuation.NextLevelNumber` (application scope) is the level Play opens next: the selected mode's campaign
read from the saved progress, so it works on the Menu before any gameplay scene exists. It is 0 before the player's
progress is open.

To show it, put a `NextLevelLabelView` on the Play button's text (label key `ui.gameplay.level.summary`, "Level {0}",
or a key of your own), add a `NextLevelLabelPresenterBinder` that points at it and list the binder in the screen's
`ViewRoot` binders. The label is written when the screen opens and when the language changes.

## Level tools

Open **Window > Game > Levels**, or select a level prefab (or open it in Prefab Mode): the Inspector then shows a
level panel with the same commands.

- **Levels window**: pick a mode and edit its catalog. Drag level prefabs into the list (a prefab that is not
  Addressable yet joins the group of the catalog's first level under the same address folder), reorder or remove
  rows, and see the mode's authoring issues. Each row opens or plays its level.
- **Many levels**: name level prefabs `Level1`, `Level2`, ... (no zero padding, so level 1000 needs no
  renaming) and use the file name as the Addressable address. **Add Level Folder...** makes a folder's prefabs
  Addressable that way (prefabs that already have an address keep it) and fills **Address Format** (`Level{0}`)
  and **Level Count** from those names. **Overrides** give single levels another prefab. Press **Refresh** to
  check which levels are missing (the result stays until the next Refresh, and a warning shows when it is out of
  date); **Find Level** shows the catalog level and prefab any player level plays, with Ping, Open and Play.
- **Level packs**: keep each pack in its own folder and Addressables group (for example `Levels/Pack01` with
  levels 1-50 in group `Levels_Pack01`), with assets the levels share in the group `Shared`. File names must be
  unique across the project; the validator reports an address that more than one asset uses.
- **Play** enters Play Mode from Bootstrap and opens gameplay on that level without saving progress (also
  **Assets > Play This Level** on a prefab).
- **Export JSON** writes the level data; **Import JSON** opens the prefab in Prefab Mode and applies the file
  there without saving, so it can be inspected, then saved or undone.
  These need components that implement `ILevelDataParticipant`.
- `LevelPackActions` exports every level of a catalog to one pack JSON (each level's data by address) and imports
  a pack back into the level prefabs at those addresses, saving them directly (no undo). Game level editors call it.
- A Level Catalog asset shows its levels as prefabs too, and a Level Mode asset has an **Open Levels Window** button.

Integration tests that run the real app use `GameplayPlayModeHarness` (assembly
`UnityArchitect.Game.LevelBase.TestSupport`); its summary explains the Play Mode reload and frame rules.

## Win rewards

A mode pays a won level through the Rewards module: list them under **Win Rewards** on its `LevelModeDefinition`
(a kind the Rewards handlers name, such as `coin`, and an amount).

- `LevelWinRewards` grants them with the id `level_win_<mode>_<level>_<run>` (`<run>` is the attempt's run id), so
  every won attempt pays, replays included, while a re-settled win of the same attempt pays nothing more. Without a
  Rewards service, or when paying fails (logged), the result still shows.
- The flow pays as soon as the win is saved (`GameplayLevelFlow.PayOutcome`), before the win delay, so a player who
  pauses and retries or leaves during the delay keeps the reward.
- The settled `LevelOutcome.Rewards` holds what this win paid; `IGameplayLevels.OutcomeSettled` and the result popup
  see it.
- `LevelResultPopupView` shows the first reward's amount when its optional `rewardRoot` and `rewardAmountText` are
  set, such as a coin icon and amount on the next button. Its optional `noRewardRoot` (the plain label) shows
  instead when the win paid nothing.
- With Rewards' **Reward Presentation**, the popup reserves the paid reward when it opens, so a coin counter on the
  popup keeps the old number; on Next or Home the reward flies from `rewardRoot` into that counter, then the popup
  closes and the interstitial and the next level follow. Put a `WalletBalanceView` and its binder on the popup
  (listed in its `ViewRoot`) for the coins to land there; without one they land in the menu's counter later.
- The template's `LevelResultPopup` is the example: `View/VisualRoot/Reward` (icon and `+amount`) is its
  `rewardRoot`, and `View/VisualRoot/Header` (safe area) holds `CoinCounter`, a `WalletBalanceView` whose
  `rewardTarget` is its `Icon`, bound by `MvpScope/Presenter/CoinBalancePresenter`. The icons only fly once the coin
  currency has an icon in `RewardsConfig`; without one the counter still counts up as the reward lands.

### Win double

A won level can offer a rewarded ad that pays the win's rewards once more, so the player ends with twice the win.

- `GameplayConfig` > **Advertising**: `Level Win Double Placement Id` (a rewarded placement; empty offers nothing),
  `Level Win Double Tracking Placement` (the placement its ad events and `resource_earn` report), `Level Win Double
  First Level` and `Level Win Double First Level Key` (an Integer remote config key replacing the first level).
- `LevelResultPopupView`'s optional `doubleRewardButton` shows on a win that paid from the first level on, until the
  double of that attempt is paid. Without the button nothing changes. Its optional `doubleRewardAmountText` shows
  what the ad ends with, twice the win (300 for a 150 coin win), while `rewardAmountText` keeps the win's amount.
- On click the ad plays through `RewardClaims`; once watched, the win's rewards are paid again as a `rewarded_ad`
  grant (`resource_earn` reason from the TrackingConfig, such as `watch_ads`) with the id
  `level_win_<mode>_<level>_<run>_double`, they fly from `rewardRoot`, the amount shows doubled and the button hides.
  A skipped or missing ad pays nothing and keeps the button. Other buttons wait while the ad runs.
- `ILevelWinDouble` decides and pays; a game replaces it from its own installer for its own rule.
- The template's `LevelResultPopup` has `DoubleRewardButton` (label `ui.gameplay.level.double`) in the slot Skip
  uses on a loss; `GameplayConfig` uses the `reward` placement and `LevelBaseRemoteConfig` declares
  `win_x2_first_level` (1).

## Debug

In Sandbox builds the Debug popup (pull down from the top edge) has a **Level** section,
`Debug/Runtime/LevelDebugSection.cs`, registered by `GameplayFeatureInstaller`:

- Mode, level number and flow state.
- Back, Replay and Next open the previous, same or next level of the current mode from any state, and save it as
  the next level to play, also when it is lower than the progress, so the game reopens there
  (`GameplayLevelFlow.PlayLevelAsCurrentAsync`, through the campaign's `ILevelCampaignCurrent`; a game's own
  campaign without it only opens the level). The result popup's Retry and Skip need a loss: try them with Lose now.
- Win now and Lose now, only while a level is playing. They call `LevelSession.ReportWinAsync` and
  `ReportLose("debug")`, so saves, analytics, result popups and ads run as in play.
- Play level N of the current mode, saved the same way.

The same section adds two floating buttons, `< Back` and `Next >`, at the bottom-left of the screen while a level
is open (`GameDebugShortcut`, shown by the Debug canvas in Sandbox builds only).

A game adds its own level actions (spawn items, fill a goal…) as another `IGameDebugSection`.

## Ads, analytics and remote config

The shell ships without providers. The template supplies them through `GameplayFeatureSet` Configs, from
`Configs/Settings/Services`: the AppLovin MAX `AdvertisingConfiguration` (with its catalog, rewarded placement and
ad removal policy), the composite `AnalyticsProvider` (Firebase and Adjust), and `LevelBaseRemoteConfig`, a copy of
the shell's remote config defaults whose source is Firebase, plus the interstitial pacing keys. Both LevelBase
feature sets are marked Layer `Template`, so a game replaces any of them by supplying its own config of the same type
in its own feature set. When the shell adds a remote config entry, add it to `LevelBaseRemoteConfig` too.

### Set up a new game

- **Adjust:** `Services/Adjust/AdjustConfig` ships with empty app tokens, so Adjust logs one warning and stays off.
  Fill the Android and iOS app tokens, switch Environment to Production before a store build, and set the purchase
  event token if purchases go to Adjust. The provider runs on its own (ad revenue and attribution included); add the
  Adjust Services installer to the Persistent scene, with the same config, when purchase reports need the Adjust id.
- **Interstitial pacing:** `LevelBaseRemoteConfig` declares `inter_first_level`, `inter_level_interval` and
  `inter_cooldown_seconds` (Integer) with the `GameplayConfig` values. Firebase only fetches declared keys, so keep
  them in the game's own remote config and create the same keys in the Firebase console to change the pacing.

`LevelAnalytics` sends `level_start` and `level_end` per attempt (`level`, `play_type` `home` / `restart` /
`win_continue`, `play_index`, `lose_index`; the end adds `result` `win` / `lose` / `quit` / `replay`, `lose_by` and
`play_duration` in milliseconds), and `level_exit` each time the app goes to the background mid-level: the end's
parameters with `result` `exit`, since the player may close the app and never end the attempt. A full-screen ad over
the level sends none. A retry during play
(`GameplayLevelFlow.ReplayAsync`) ends the attempt as `replay`. The user property `current_level_n` is the level the
campaign opens next. `ILevelAnalyticsContributor` fills all three. Milestones such as
"reached level N" are left to each game, from `level_start` or `level_end`.

## Replace the template's logic

A game changes a template rule by replacing its service from the game's own installer, in `ReplaceServices` (see the
shell README, "Replacing core or template logic"). The template lets a game replace:

| Service | Template behaviour | Replace it to |
| --- | --- | --- |
| `IGameplayModeSelector` | Plays the mode the Menu selected, else the catalog's default | Pick the mode another way |
| `ILevelWinInterstitial` | Interstitial every few won levels from a first level, with a cooldown (GameplayConfig, remote config) | Use another rule, e.g. by play time or purchases |
| `ILevelWinRewards` | Pays the mode's win rewards through the Rewards service, once per attempt | Pay differently |
| `ILevelAnalytics` | Tracks `level_start`, `level_end` and `level_exit` | Track other events; to only add parameters, register an `ILevelAnalyticsContributor` |

The level flow itself (`GameplayRouteContributor`) is not replaceable: a game changes it through its modes, its
config and the services above.

## Known issues

- `MissionEntryPlayModeTests` is flaky when the whole class runs: each run one test fails because the
  EventSystem raycast misses a button (Pause, Resume, Start). Run alone it passes, and it also failed
  before level tracking existed (2026-12-10).
- `level_start` and `level_end` count `play_index` and `lose_index` per app session only. Saving them in
  progress must not collide with the campaign's win commit.
