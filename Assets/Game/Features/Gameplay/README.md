# Gameplay

The level base of `template/level-base`. It owns the gameplay route: it loads a level prefab, runs the rules of a
mode on it, saves progress per mode, and shows the result. Mission is only the sample mode; a game adds its own
modes next to it.

## Flow

1. **Enter gameplay.** The route resolves the selected mode from `GameplayConfig > Mode Catalog` and creates its
   campaign. The first match wins: the mode's own `CreateCampaign`, then the editor's Play This Level override,
   then the mode's `LevelCatalog`, then the config's single `Level Address`.
2. **Load.** The Addressable level prefab is instantiated. A world-space mode (`UsesWorldSpace`) is placed in the
   gameplay scene; a UI mode is placed under the level root. Every `ILevelSessionReceiver` in the prefab is bound,
   then the mode runs `PrepareAsync` and `Begin`, and the next level is preloaded.
3. **Play.** The mode reports the outcome through `LevelSession.ReportWinAsync` or `ReportLose`. A win is saved
   under `gameplay.campaign.<modeId>`.
4. **Result.** After the mode's `Win Delay` or `Lose Delay` (game time, so it stops while paused),
   `IGameplayLevels.OutcomeSettled` is raised and the result popup opens.
5. **Next.** `NextAsync`, `RetryAsync`, `SkipAsync` (a loss counts as passed when the catalog allows it) and
   `PlayLevelAsync(n)` replace the current level. Leaving the route releases the level and the preload.

## Route content

Data that only gameplay reads is not loaded at boot. `GameplayContent` (address `gameplay/content`, set in
`GameplayConfig > Content Address`) holds it and is loaded by `GameplayContentLoader` before the gameplay scene, then
released after the scene unloads (see the route flow in [Game README](../../README.md#application-routing)).

| Where | What | Example |
| --- | --- | --- |
| `GameplayConfig` (boot) | Routes, mode catalog, popup routes: what the menu and the save need | Mode ids, unlock rules |
| `GameplayContent` (route) | Settings only gameplay uses | `MissionModeConfig` and the configs it references |
| `GameplayContentLoader` | Checks the content and builds services that depend on it | `MissionSessionFactory` |
| `GameplaySceneServiceInstaller` | Registers route content for the scene | `Require<MissionModeConfig>()` |

Mission is the reference. To give a mode its own settings:

1. Add a field for its config to `GameplayContent` and check it in `Validate`.
2. If the mode needs a service built from that config, create it in `GameplayContentLoader.Build` and add it to the
   returned list; nothing is created at boot.
3. In `GameplaySceneServiceInstaller`, register what scene code needs with
   `services.AddSingleton(sp => sp.GetRequiredService<IGameplayContent>().Require<T>())`.
4. In the mode, read it with `session.GetService<T>()`. Outside gameplay, `IGameplayContent.Require<T>()` throws.

Never register route content in a feature installer: that loads it at boot and keeps it for the whole session.

## Add a mode

1. Derive from `LevelMode`. Override only what the mode needs:

   | Member | Default | Override when |
   | --- | --- | --- |
   | `UsesWorldSpace` | false | The level is made of world objects seen by the main camera |
   | `UsesOwnHud` | false | The level draws its own HUD; the gameplay screen hides its controls |
   | `ShowsResultPopup` | true | The mode presents its own results |
   | `CreateCampaign` | null | Levels come from somewhere other than a `LevelCatalog` |
   | `PrepareAsync`, `Begin`, `ReleaseAsync` | nothing | Wire, start and undo the level |
   | `CanRevive`, `TryReviveAsync` | no revive | A lost attempt can continue |
   | `RequiredLevelComponents` | none | Level prefabs must contain components the mode requires |

   Per-attempt state lives in `[NonSerialized]` fields reset in `PrepareAsync`. Get scene and app services with
   `session.GetService<T>()` and level components with `session.Require<T>()`.
2. Create **Game > Gameplay > Level Mode**, set its id, pick the class under *Mode* and add it
   to the mode catalog.
3. The mode inspector lists authoring mistakes: blank, repeated or non-Addressable level addresses, a loop start
   past the last level and level prefabs without the mode's required components. A test fails on the same issues.
4. Optional settings on the definition: `Unlock At Level` and `Unlock By Mode Id`, the win and lose delays, and popup
   routes that replace the shared ones for this mode.

## Add levels

1. Make each level a prefab (variants of one base prefab work well) and mark it Addressable.
2. Create **Game > Gameplay > Level Catalog**, list the addresses in play order and assign it to the mode definition.
3. Catalog options:
   - `Loop From`: the 1-based level the loop restarts from after the last one; 0 ends the campaign.
   - `Loop Order`: `InOrder` or `Shuffle`. A shuffle is seeded by `Shuffle Seed` and the round, so it is the same
     on every device.
   - `Next Level When Lose`: offers Skip after a loss.
   - `Remote Variant Key`: a remote config key whose string value is appended to every address, for A/B level sets.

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

## Level tools

Open **Window > Game > Levels**, or select a level prefab (or open it in Prefab Mode): the Inspector then shows a
level panel with the same commands.

- **Levels window**: pick a mode and edit its catalog. Drag level prefabs into the list (a prefab that is not
  Addressable yet joins the group of the catalog's first level under the same address folder), reorder or remove
  rows, and see the mode's authoring issues. Each row opens or plays its level.
- **Play** enters Play Mode from Bootstrap and opens gameplay on that level without saving progress (also
  **Assets > Play This Level** on a prefab).
- **Export JSON** writes the level data; **Import JSON** opens the prefab in Prefab Mode and applies the file
  there without saving, so it can be inspected, then saved or undone.
  These need components that implement `ILevelDataParticipant`.
- A Level Catalog asset shows its levels as prefabs too, and a Level Mode asset has an **Open Levels Window** button.

Integration tests that run the real app use `GameplayPlayModeHarness` (assembly
`UnityArchitect.Game.Gameplay.TestSupport`); its summary explains the Play Mode reload and frame rules.
