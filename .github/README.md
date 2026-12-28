# Level Base template

> This is the landing page of the `template/level-base` branch. The `README.md` at the root belongs to the core and
> describes the architecture this template is built on.

A starting point for level-based mobile games: the player picks a mode, plays numbered levels, wins or loses, and
moves on. The template adds one feature folder to the core and the application shell; everything from boot to the
Menu comes from `main`.

Target engine: **Unity 6000.3.10f1**. Open the project and play `Assets/Game/Shell/Bootstrap/Scenes/Bootstrap.unity`.

## What the template adds

| Folder | Purpose |
| --- | --- |
| [LevelBase/Gameplay](../Assets/Game/LevelBase/Gameplay/README.md) | The gameplay route: modes, campaigns, level loading, progress per mode, results, level tools |
| [LevelBase/Gameplay/Examples/Mission](../Assets/Game/LevelBase/Gameplay/Examples/Mission/README.md) | A sample mode and the reference for writing your own |

## Make a game from it

The full steps, the rules they follow and the checks are in
[Making a level game](../Assets/Game/LevelBase/Tasks/LevelGame.md).

1. Create an empty Unity project and install the core and this template as packages
   ([A game](../Documentation/Templates.md#a-game)); a game is never a copy of this branch.
2. Press **Create Game** in **Tools > Unity Architect > Game Setup**: *Sample Game* starts from Mission, *Empty game*
   without a mode ([Game Setup](../Assets/Game/Shell/README.md#game-setup)).
3. Add each mode as a function of the game's gameplay scene, `Assets/Game/<Game>/Gameplay/<Mode>`: derive
   `LevelMode`, give it a `LevelCatalog` of level prefabs and register it in the mode catalog
   ([Add a mode](../Assets/Game/LevelBase/Gameplay/README.md#add-a-mode)).
4. Author levels with the level tools ([Add levels](../Assets/Game/LevelBase/Gameplay/README.md#add-levels),
   [Level tools](../Assets/Game/LevelBase/Gameplay/README.md#level-tools)).
5. Keep the game in its own repository, with its own `README.md`.

Core changes (modules, startup flow, shell) are made in the core and arrive here by merge; this branch only adds
files ([Templates and branches](../Documentation/Templates.md)).

## Verify

```sh
python -B Tools/UnityArchitect.Validation/check_source.py
python -B Tools/UnityArchitect.Templates/check_templates.py --branch template/level-base
```

Unity tests for the template run in the `UnityArchitect.Game.Template.Tests` assembly. Known issues are listed in
[Gameplay](../Assets/Game/LevelBase/Gameplay/README.md#known-issues).
