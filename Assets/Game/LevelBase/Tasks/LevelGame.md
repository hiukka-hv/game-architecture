# Making a level game from the template

## When

A new game built on `template/level-base`, or a new mode, level set, HUD or result screen in such a game.

## What already exists

- The gameplay route, modes, campaigns, level loading, progress per mode, results, win rewards, win double, pause,
  level tools and level tracking: [Gameplay](../Gameplay/README.md).
- A sample mode to start from: [Mission](../Gameplay/Examples/Mission/README.md), *Sample Game* in Game Setup.
- Creating the game with the shell's, the template's and the sample's content: **Create Game** in
  **Tools > Unity Architect > Game Setup** ([Game Setup](../../Shell/README.md#game-setup)).
- Ads, analytics and remote config already supplied by the template's feature set
  ([Ads, analytics and remote config](../Gameplay/README.md#ads-analytics-and-remote-config)).
- Everything from boot to the Menu: the shell and the core ([Capabilities](../../../../Documentation/Capabilities.md)).

## Where

The game's own folder, `Assets/Game/<Game>` (C2, J5): a mode is a function of the gameplay scene,
`Assets/Game/<Game>/Gameplay/<Mode>/` with its kind folders (D13); its levels in `<Mode>/Levels/Prefabs`; the game's
tuning values (`GameplayConfig`, mode catalog) in `Gameplay/Configs/Settings` (D27); its feature set in
`Assets/Game/<Game>/GameFeatures` (C7). Never edit a file of `Assets/Game/LevelBase` or the shell (C9, C12).

## Steps

1. For a new game, follow [A game](../../../../Documentation/Templates.md#a-game) up to **Create Game**: an empty Unity
   project with the core and the template as packages, never a copy of this branch.
2. Choose *Sample Game* there to start from Mission, in `Gameplay/Mission`, or *Empty game* to add the first mode
   yourself. The configs to tune and `GameFeatures/<Game>FeatureSet` are in the game's folder afterwards.
3. Add each mode: derive `LevelMode` and override only what it needs, create its definition with **Game > Gameplay >
   Level Mode** and add it to the game's mode catalog ([Add a mode](../Gameplay/README.md#add-a-mode)). Route-only
   data goes behind a `GameplayRouteContentLoader<T>` ([Route content](../Gameplay/README.md#route-content)).
4. Make levels as Addressable prefabs and list them in a **Level Catalog**, or use **Address Format** and **Level
   Count** for many ([Add levels](../Gameplay/README.md#add-levels), [Level tools](../Gameplay/README.md#level-tools)).
   Register the first one in a group `Levels`; the Levels window puts the next ones beside it. The sprites, atlases and
   materials levels share with the HUD or a popup go to `Shared`
   ([Grouping Addressable assets](../../../../Documentation/Tasks/Addressables.md)).
5. Build the mode's HUD as a prefab created in `EnterAsync` under `route.Scene.ModeHudRoot`; pause and home buttons
   use `GameplayControlButtons` ([Making a screen or HUD](../../../../Documentation/Tasks/UIScreen.md)).
6. Results: restyle the shared `LevelResultPopup` through a Prefab Variant, or give the mode its own popups through
   the win and lose routes of its definition ([Results](../Gameplay/README.md#results),
   [Making a popup](../../../../Documentation/Tasks/Popup.md)).
7. Fill the per-game values in the game's configs: win and lose delays, win rewards, interstitial pacing, win double
   placement, tracking placements, the Adjust tokens, and the remote config keys
   ([Set up a new game](../Gameplay/README.md#set-up-a-new-game)). A rule the configs cannot express is a replacement
   service in the game's installer ([Replace the template's logic](../Gameplay/README.md#replace-the-templates-logic)).
8. Play a level from the Levels window or **Assets > Play This Level**, then the full flow from Bootstrap: Menu,
   level, win, next level, lose, retry, home.
9. Run the tests `find_tests.py` lists for the change and its users, then `check_source.py`
   ([Running, debugging and measuring](../../../../Documentation/Tasks/RunAndDebug.md)).

## Rules

A2, C2, C7, C9–C13, D13, D27, H1–H7 (splitting a mode into parts), J5.

## Check before handing over

- The mode inspector lists no authoring issue, and every level of the catalog opens.
- Win, lose, retry, next and home each reach the right screen, with the interstitial and rewards the configs set.
- Addressables Analyze lists no font, atlas, config or material in two bundles.
- No file outside `Assets/Game/<Game>` changed, other than the game's own Addressables groups.
