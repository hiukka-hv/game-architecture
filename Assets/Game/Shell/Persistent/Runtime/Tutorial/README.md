# Tutorial

The game side of the [Tutorial module](../../../../../UnityArchitect/Modules/Tutorial/README.md). `TutorialService` in the
Persistent scene (`TutorialServiceInstaller`, after `PlayerProgressInstaller`) adds:

- `ITutorialService`, with finished tutorials saved in player progress (`tutorial.progress`, optional section).
- Analytics: `tutorial_step` (`tutorial_id`, `step`) when a step shows, `tutorial_complete` (`tutorial_id`).
- The overlay from `Configs/Services/Tutorial/TutorialConfig`, created below the installer and bound to the game clock.

## Use

1. Create tutorials (`Create > Unity Architect > Tutorial > Tutorial`) and add them to
   `Configs/Services/Tutorial/TutorialCatalog`.
2. Raise signals where things happen: resolve `ITutorialService` and call
   `Raise(new TutorialSignal("level.start", "1"))`.
3. Point at UI or fixed objects with a `TutorialTarget` component; for things known only at run time, add an
   `ITutorialTargetResolver` to `TutorialOverlayHost.Overlay` and remove it when the screen closes.
4. Change the look with a prefab variant of `Presentation/Prefabs/Tutorial/TutorialOverlay` set in `TutorialConfig`.
   The neutral prefab has two styles: `info` (shade, bubble beside the target, tap to continue) and `action` (no
   shade, bubble anchored, mascot and hand on the target).

The text key `ui.tutorial.continue` is in the localization config.
