# Mission

The sample mode of `template/level-base`, and the reference for a mode feature: the player collects energy orbs
before the timer runs out. It is a function of the gameplay scene, so it lives in `Gameplay/Examples/Mission`. It
depends on [Gameplay](../../README.md); Gameplay does not know it.

## Layout

| Folder | Holds |
| --- | --- |
| `Prefabs/MissionFeatures.prefab` | `MissionFeatureInstaller`, listed by `GameFeatures/MissionFeatureSet.asset` |
| `GameFeatures` | `MissionFeatureSet.asset` (Layer `Example`) |
| `Configs` | `MissionModeConfig` (Addressable `MissionModeConfig`), `MissionConfig`, the mode definition `MissionMode`, `MissionLevelCatalog` (its two levels), `MissionGameplayConfig` and `MissionLevelModeCatalog` (they replace the template's while no game is loaded), localization, the win/lose UI catalog and `MissionAddressablesManifest` |
| `Events` | `MissionSnapshotEventChannel.asset`, the snapshot channel the session raises (its class is in `Runtime`) |
| `Runtime` | Mode, session, content loader, notifications and save sections; the assembly `UnityArchitect.Game.LevelBase.Mission` sits at the folder's root and covers every function folder |
| `Hud` | `Runtime`: `MissionHud`, `MissionHudView`; `Prefabs`: `MissionHud.prefab` |
| `Result` | The win popup (Next while the campaign has a level left, reward, Menu) and the lose popup (Retry, Menu): `Runtime` (presenters, views, navigation target) and `Prefabs` |
| `Player` | `Runtime`: `GameplayPlayerMotor`; `Prefabs`: `PlayerCharacter.prefab` |
| `Orbs` | `Runtime`: `MissionOrbField` (spawns, collects, respawns) and `EnergyOrbView`; `Prefabs`: `EnergyOrb.prefab` |
| `Input` | `Runtime`: `GameplayInputReader`; `Prefabs`: `MovementJoystick.prefab` |
| `Rewards` | `Runtime`: Mission rewards and the rewarded ad claim |
| `Levels/Prefabs` | `MissionLevel1` and its Variant `MissionLevel2` |
| `Tests/Editor` | Tests, compiled into `UnityArchitect.Game.Template.Tests` through an `.asmref` |

## Lifetime

- **Boot:** `MissionFeatureInstaller` registers only what the save needs before it loads (progress definitions and
  the legacy importer) and the `MissionContentLoader`.
- **Gameplay route:** `MissionContentLoader` loads `MissionModeConfig`, checks it and its input, and builds the
  `MissionSessionFactory`. It is released after the gameplay scene unloads.
- **Attempt:** `MissionMode` spawns the player, starts a session, and drives the level's `MissionHudView`, the
  notifications and the win/lose popups. Everything is released with the attempt. The notifications live as long as
  the route, so `MissionMode` calls `BeginAttempt` on them before each attempt: a retry and the next level get their
  own warning and result popup.
- **Next level:** the win popup shows Next once the win is saved (`IGameplayLevels.OutcomeSettled`) and a level is
  left in `MissionLevelCatalog`; another level is a prefab listed in that catalog and in
  `MissionAddressablesManifest`.

Save-backed services (`MissionResultRepository`, rewarded ad claims) are created from the scene's player progress
through the loader, because progress lives in the persistent scope, not the application root.

## Making another mode feature

1. Add the mode as a function of the game's gameplay scene, `Assets/Game/<Game>/Gameplay/<Mode>`, with a runtime
   assembly that references `UnityArchitect.Game.LevelBase`.
2. Put the mode's settings in an Addressable asset and derive a loader from `GameplayRouteContentLoader<T>`.
3. Register the loader (and anything the save needs at boot) in a `GameFeatureInstaller` that installs after
   `GameplayFeatureInstaller`, and list its prefab in a `GameFeatureSet` under `GameFeatures`.
4. Put the mode's HUD and controls in its level prefab, its popups in its own UI catalog added to the Gameplay
   scene's `UnityUINavigationInstaller`, and its texts in its own localization config.
5. Add the mode definition to `LevelModeCatalog`.
