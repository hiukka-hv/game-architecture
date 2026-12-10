# Game Debug

The game's Debug popup: QA actions that change the game (play a level, win now, give rewards). Diagnostics
stays the low-level layer that inspects the infrastructure; this popup belongs to the shell and is extended by
every template and game.

- Shown only when `GameRuntimeOptions.IsDebugEnabled` (Sandbox builds): the launcher button hides itself
  otherwise.
- `Presentation/Prefabs/Popups/Debug/DebugPopup.prefab`, Addressable `DebugPopup`, route `debug`.
  `MenuScreen` carries the launcher (`DebugButton` plus `DebugLauncher` under `MvpScope`).
- Content is a list of `IGameDebugSection`, each returning a Core `DebugPage` (title, values, buttons,
  toggles, text fields). The view builds rows from the inactive templates under `Scroll/Viewport/Content`.
  Text is plain QA text, not localized.
- The presenter runs one action at a time, reports `Done: …` or the error in the status line, logs failures,
  and reads every value again afterwards.

## Adding debug to a template or game

1. Implement `IGameDebugSection` next to the feature it drives and register it with
   `services.AddSingletonToCollection<IGameDebugSection>(…)`: in a Persistent installer for app-wide
   actions, in the scene's installer for scene actions. The popup lists both.
2. For another scene (a gameplay scene), add route `debug` → `DebugPopup` to that scene's navigation catalog
   and put a launcher (an ActionButton plus `GameDebugLauncherBinder`, added to the screen's `ViewRoot`
   binders) on its HUD.
3. Hide controls that do not apply with `DebugPageBuilder.When`, and tag rewards with `RewardSource.Debug`.

The shell registers `RewardsDebugSection` (balances, grant and spend any reward kind).
