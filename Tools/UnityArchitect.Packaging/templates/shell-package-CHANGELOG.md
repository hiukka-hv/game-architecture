# Changelog

## [{{VERSION}}]

- Debug: the Debug popup's new **Overlays** section shows or hides the shortcut buttons (Back / Next), the FPS
  launcher and the on-screen logs, kept across launches, and opens Diagnostics while the FPS launcher is hidden.
  `DebugOverlaySettings` holds the choice; `UnityRuntimeDebugHost.Open()` opens the panel from code.

- Reward fly icons are the `RewardFlyIcon` prefab set in `RewardsConfig > Presentation > Fly > Icon Prefab`; its own
  Canvas draws them above popups. `iconSize` was removed: the prefab sets the size.
- `SoundSettingsView` and `SoundSettingsPresenterBinder` show music, sound and vibration as on/off switches
  for any popup, saved through the settings persistence.

## 0.1.0-beta.12

- MenuScreen groups its controls by anchor (`Header/TopLeft`, `TopCenter`, `TopRight`, `Content/Center`,
  `BottomCenter`) and keeps Header, Content and Overlay inside the safe area.

## 0.1.0-beta.10

- `WalletBalanceView` can shorten large amounts (`Compact From`): 12.5K, 1.2M, 3B.

## 0.1.0-beta.8

- `WalletBalanceView` shows a currency's balance and follows the wallet; `[CurrencyId]` picks the currency from
  the Rewards config the project runs with.

## 0.1.0-beta.7

- A feature set replaces the startup configs (`SplashConfig`, `LoadingConfig`, `TransitionConfig`). The
  startup background color lives in `TransitionConfig`, not the Bootstrap scene, and Startup Settings edits the
  configs the project runs with, copying a package's into the game first.

## 0.1.0-beta.5

- A game's Play Route, Initial Route, Splash and Loading scenes replace a template's; one per layer.

## 0.1.0-beta.4

- Depends on scene 0.1.0-beta.8: a game on packages starts with Play, and scene tools no longer open the
  shell's read-only scenes.

## 0.1.0-beta.3

- Feature set Layer: a game's config replaces a template's of the same type. A feature set from a package must be
  marked `Template`.

## 0.1.0-beta.2

- Pins the current version of every Unity Architect dependency.

## 0.1.0-beta.1

- First package release of the application shell.
