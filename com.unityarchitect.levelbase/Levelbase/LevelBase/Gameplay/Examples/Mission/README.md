# Mission

The sample mode of `template/level-base`, and the reference for a mode feature: the player collects energy orbs
before the timer runs out. It is a function of the gameplay scene, so it lives in `Gameplay/Mission`. It depends on
[Gameplay](../../README.md); Gameplay does not know it.

## Layout

| Folder | Holds |
| --- | --- |
| `Prefabs/MissionFeatures.prefab` | `MissionFeatureInstaller`, listed by `Resources/GameFeatures/MissionFeatureSet.asset` |
| `Configs` | `MissionModeConfig` (Addressable `MissionModeConfig`), the mode definition, localization and the win/lose UI catalog |
| `Prefabs` | `Levels`, `World` (player, orb), `Controls` (joystick), `Hud` and `Popups/Result` (win/lose) |
| `Runtime` | Mode, session, content loader, HUD and save sections (assembly `UnityArchitect.Game.LevelBase.Mission`) |
| `Tests/Editor` | Tests, compiled into `UnityArchitect.Game.Template.Tests` through an `.asmref` |

## Lifetime

- **Boot:** `MissionFeatureInstaller` registers only what the save needs before it loads (progress definitions and
  the legacy importer) and the `MissionContentLoader`.
- **Gameplay route:** `MissionContentLoader` loads `MissionModeConfig`, checks it and its input, and builds the
  `MissionSessionFactory`. It is released after the gameplay scene unloads.
- **Attempt:** `MissionMode` spawns the player, starts a session, and drives the level's `MissionHudView`, the
  notifications and the win/lose popups. Everything is released with the attempt.

Save-backed services (`MissionResultRepository`, rewarded ad claims) are created from the scene's player progress
through the loader, because progress lives in the persistent scope, not the application root.

## Making another mode feature

1. Add `Gameplay/<Mode>` (next to `Mission`) with a runtime assembly that references `UnityArchitect.Game.LevelBase`.
2. Put the mode's settings in an Addressable asset and derive a loader from `GameplayRouteContentLoader<T>`.
3. Register the loader (and anything the save needs at boot) in a `GameFeatureInstaller` that installs after
   `GameplayFeatureInstaller`, and list its prefab in a `GameFeatureSet` under `Resources/GameFeatures`.
4. Put the mode's HUD and controls in its level prefab, its popups in its own UI catalog added to the Gameplay
   scene's `UnityUINavigationInstaller`, and its texts in its own localization config.
5. Add the mode definition to `LevelModeCatalog`.
