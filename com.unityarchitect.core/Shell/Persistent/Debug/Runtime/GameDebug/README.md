# Game Debug

The game's Debug popup: QA actions that change the game (play a level, win now, give rewards). Diagnostics
stays the low-level layer that inspects the infrastructure; this popup belongs to the shell and is extended by
every template and game.

- Lives in the Persistent scene, so it opens over every scene. Any finger dragging down from the top edge pulls
  it down and it follows the finger; past 30% or on a quick flick it stays open, otherwise it slides back. Dragging
  up from its top or bottom strip closes it; the close button still works.
- Only when `GameRuntimeOptions.IsDebugEnabled` (Sandbox builds): `GameDebugInstaller` binds the gesture then.
- `Presentation/Prefabs/Popups/Debug/DebugPopup.prefab`, Addressable `DebugPopup`, route `debug` in
  `Configs/Presentation/PersistentUINavigationCatalog.asset`. Persistent's `DebugCanvas` holds `GameDebugPullDown`,
  an empty resident screen `DebugLayer` and `PopupRoot`; `Services/GameDebugService` holds the navigation installer
  and `GameDebugInstaller`. The popup uses `UnityUISlideNavigationTransition`, which follows the gesture as its
  `IUINavigationTransitionDriver`.
- Content is a list of `IGameDebugSection`, each returning a Core `DebugPage`. The view builds rows from the
  inactive templates under `Scroll/Viewport/Content`; text is plain QA text, not localized. Layout, all in one
  vertical list:
  - Each section is a title: tap it to open or fold the section. Only the first starts open; the popup remembers
    the rest for the session.
  - Values or toggles that follow each other sit two per line (balances, one toggle per ad format).
  - A `DebugActionRow` puts its buttons side by side (presets, Grant and Spend, Win and Lose).
  - A `DebugChoice` shows its selection; tapping it lists the options under it, with a search field from seven
    options on.
- Floating shortcuts: a `GameDebugShortcut` is a small button at the bottom-left of the screen, under the popup,
  for actions QA repeats while playing (next or previous level). `GameDebugShortcutBar` builds the buttons in code
  under `DebugCanvas`, one action at a time, and logs failures. A shortcut shows only while its condition holds.
- **Overlays** section (last): switches for the shortcut buttons, the Diagnostics FPS launcher and the on-screen
  logs, through the application's `DebugOverlaySettings`, kept across launches; **Open Diagnostics** opens the
  panel while its launcher is hidden. Rows for an overlay the build lacks are left out.
- The presenter runs one action at a time, reports `Done: …` or the error in the status line, logs failures,
  and reads every value again afterwards.

## Adding debug to a template or game

1. Implement `IGameDebugSection` next to the feature it drives.
   - App-wide actions: register it in a Persistent installer with
     `services.AddSingletonToCollection<IGameDebugSection>(…)`.
   - Scene actions (a level): register it in the scene's installer with `services.AddGameDebugSection(…)`. The
     scene hands it to the popup while it is open and takes it back when it closes.
2. For a floating button, create a `GameDebugShortcut` the same way: `AddSingletonToCollection<GameDebugShortcut>`
   for app-wide ones, `services.AddGameDebugShortcut(…)` in a scene installer.
3. Nothing else: no route, button or catalog entry per scene.
4. Hide controls that do not apply with `DebugPageBuilder.When`, and tag rewards with `RewardSource.Debug`.

The shell registers `RewardsDebugSection` (balances, grant and spend any reward kind) and `AdsDebugSection`
(a "Remove" toggle per ad format in the catalog, plus the formats a purchase removed; not saved).
