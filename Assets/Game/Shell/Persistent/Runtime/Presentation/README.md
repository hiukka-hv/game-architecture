# Shell UI Sensory Feedback

Checked against the code: 2026-12-22, commit 3bddc550.

## Purpose
Plays a sound and a haptic when a UI control asks for a feedback cue (tap, toggle, ...). It implements the core
Presentation contract `IUiSensoryFeedbackService` with the Audio and Haptics services, and keeps the sounds loaded
for the Persistent scene's lifetime. It does not decide which control plays which cue; the control does
(`UGuiButtonSensoryFeedback` in [Presentation](../../../../../UnityArchitect/Modules/Presentation/README.md)).
Layer: Shell.

## When to use
- Give buttons a sound and a vibration: add `UGuiButtonSensoryFeedback` to the control and map its cue here.
- A gameplay sound or haptic: call Audio or Haptics directly.

## Setup and use
- `UiSensoryFeedbackServiceInstaller` in the Persistent scene, after `AudioServiceInstaller`, with a
  `UiSensoryFeedbackProfile` asset.
- The profile has one binding per cue: an Addressable audio address (a file name), whether to play a haptic, and
  the haptic pattern.

## Flow
1. At startup, while the loading screen shows, `UiSensoryFeedbackAudioPreloader` loads every address of the profile;
   a sound that fails is logged and still plays later through the normal load (`UiSensoryFeedbackAudioPreloader.cs`).
2. A control calls `IUiSensoryFeedbackService.PlayAsync(cue)`; `GameUiSensoryFeedbackService` resolves the binding,
   plays the haptic when Haptics is installed, then the sound (`GameUiSensoryFeedbackService.cs`).
3. Haptics and volumes follow the player's settings through their own synchronizers ([Settings](../Settings/README.md)).

## Extending
- Configure: the bindings of `UiSensoryFeedbackProfile`.
- Replace: register another `IUiSensoryFeedbackService` from a game installer.

## Must not break
- Serialized field `uiSensoryFeedbackProfile` (was `uiFeedbackConfig`) and the type's `MovedFrom` from
  `PresentationServiceInstaller`: existing scenes keep their reference. No test.
- A cue without a binding plays nothing. `GameUiSensoryFeedbackServiceTests`.
- Preload failure never fails startup. `UiSensoryFeedbackAudioPreloaderTests`.

## Used by
- Core: `UGuiButtonSensoryFeedback` (Presentation UGUI).
- Shell, template and games through their controls. Search for `IUiSensoryFeedbackService` and `UiSensoryFeedbackCue`.

## Decisions
- Sounds stay resident so a tap never waits for a load.

## Tests
`GameUiSensoryFeedbackServiceTests`, `UiSensoryFeedbackAudioPreloaderTests`, `UiSensoryFeedbackProfileTests` in
`UnityArchitect.Game.Tests` (`Assets/Game/Shell/Tests/Editor/Persistent/Presentation`). Run them with
[Automation](../../../../../../Tools/UnityArchitect.Automation/README.md). No test: the installer wiring.

## Editor and device
Haptics only play on a device. Check there that a tap vibrates when vibration is on and stays still when it is off.
