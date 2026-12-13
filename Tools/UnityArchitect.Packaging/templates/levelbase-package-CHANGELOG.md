# Changelog

## [{{VERSION}}]

- A mode's Pause Popup Route now opens on pause; empty, the gameplay config's route is used.

## 0.1.0-beta.13

- The pause popup has a Retry button that restarts the current level; a game's pause variant can add the shell's
  `SoundSettingsView` switches.
- Depends on shell 0.1.0-beta.13: the `SoundSettings` on/off switches.

## 0.1.0-beta.11

- Depends on shell 0.1.0-beta.12: MenuScreen anchor groups and safe area, text styles with material presets.

## 0.1.0-beta.10

- Depends on shell 0.1.0-beta.10: text outlines that survive font changes and shortened wallet amounts.

## 0.1.0-beta.9

- `ILevelContinuation.NextLevelNumber` reads the level Play opens next outside gameplay, and
  `NextLevelLabelView` shows it on a Menu, e.g. "Level 10" on the Play button.

## 0.1.0-beta.7

- Depends on shell 0.1.0-beta.7: a game replaces the startup configs, including the startup background color.

## 0.1.0-beta.6

- Depends on shell 0.1.0-beta.5: a game can replace the template's Gameplay route (Play Route) with its own.

## 0.1.0-beta.5

- Depends on shell 0.1.0-beta.4: a game on this template starts with Play, and scene tools no longer open
  the template's read-only scenes.

## 0.1.0-beta.4

- Depends on applovin-max 0.1.0-beta.20: MAX consent synchronization uses a game's own advertising configuration
  over the template's.

## 0.1.0-beta.3

- The feature sets are marked Layer `Template`, so a game's own ad, analytics and remote config replace the
  template's.

## 0.1.0-beta.2

- Pins the current version of every Unity Architect dependency, so the registry resolves them all.

## 0.1.0-beta.1

- First package of the LevelBase template. It supplies the AppLovin MAX advertising configuration, the Firebase
  analytics provider and a remote config with the Firebase source through its feature set.
