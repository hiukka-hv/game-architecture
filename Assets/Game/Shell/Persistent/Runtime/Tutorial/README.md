# Tutorial

The game side of the [Tutorial module](../../../../../UnityArchitect/Modules/Tutorial/README.md). `TutorialService` in the
Persistent scene (`TutorialServiceInstaller`, after `PlayerProgressInstaller`) adds:

- `ITutorialService`, with finished tutorials saved in player progress (`tutorial.progress`, optional section).
- Analytics: `tutorial_step` (`tutorial_id`, `step`) when a step shows, `tutorial_complete` (`tutorial_id`).
- The overlay from `Configs/Services/Tutorial/TutorialConfig`, created below the installer and bound to the game clock.

## Use

1. Create tutorials (`Create > Unity Architect > Tutorial > Tutorial`) and add them to
   `Persistent/Configs/Services/Tutorial/TutorialCatalog`.
2. Raise signals where things happen: resolve `ITutorialService` and call
   `Raise(new TutorialSignal("level.start", "1"))`.
3. Point at UI or fixed objects with a `TutorialTarget` component; for things known only at run time, add an
   `ITutorialTargetResolver` to `TutorialOverlayHost.Overlay` and remove it when the screen closes.
4. Change the look with a prefab variant of `Persistent/Prefabs/Tutorial/TutorialOverlay` set in `TutorialConfig`.
   The neutral prefab has three styles: `info` (shade, bubble beside the target, tap to continue), `action` (no
   shade, bubble anchored, mascot and hand on the target) and `spotlight` (shade with only the target's outline lit,
   hand on it). `spotlight` needs a resolver that lists the target's renderers; see the module's Highlight section.

## Popups

`TutorialPopupInstaller` on a scene's UI navigation object closes the scene's open and queued popups before a step
shows; the step waits until they are gone. Add it to every scene with popups (the shell's Menu has it). A tutorial about
a popup lists its route in **Kept Popups**, and that popup stays. A popup that is buying or showing an ad is waited for;
one opened after the step shows is left alone. The game still ignores taps that would open a popup while a tutorial is
due, or the player sees the popup open and close.

The text key `ui.tutorial.continue` is in the localization config.
