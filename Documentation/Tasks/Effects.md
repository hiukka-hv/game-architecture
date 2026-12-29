# Making effects and feedback

## When

A particle, flash, sound, vibration or other feedback. When the feedback plays is the feature's logic; this guide
covers how it is made and wired in Unity.

## What already exists

- Sounds and music: "Music and sounds through one service" (`IAudioService`, Audio Manager); UI taps: "UI sounds and
  haptics on taps" (`UGuiButtonSensoryFeedback`); vibration: "Vibration by meaning, rate limited"
  (`IHapticsService`, `HapticPattern`); see [Capabilities](../Capabilities.md).
- Rewards flying into a counter: "A coin counter, and rewards flying into it".
- A full-screen flash or dim on a screen: the Full-screen effect layer ([UI Layout](../UILayout.md) F8).
- Pools: "Reuse objects instead of creating them".

## Where

The effect's prefab, materials and textures together in the `Effects` of the function that plays it, its sounds in
that function's `Audio` (D13, D14, D38), up in the scene's `Effects` and `Audio/Sfx` only when several functions play
it or share the material or texture; never in `Art` or `Prefabs`. Names `Fx...` for effect art
and `Sfx...` for sounds (Naming, asset kinds).

## Steps

1. Reuse first: a sound through `IAudioService`, a vibration through `IHapticsService`, a tap feedback through
   `UGuiButtonSensoryFeedback`, a reward flight through the Rewards presentation.
2. A world particle: a prefab with its `ParticleSystem` renderer in the `Effects` sorting layer (C19, C20), played
   from a pool when it repeats (C21), every value a former use changed set again (L10). It plays at an `EffectPoint`
   of the part that shows it ([Prefabs](../Prefabs.md#shape-of-a-part)).
3. An effect over UI: a UI particle inside that canvas, or the screen's Full-screen effect layer (C20, F8).
4. A sound: import it in the folder of Where with an `Sfx` name, `addressables.register` it in its owner's manifest
   ([which group](Addressables.md)), and play it by its address.
5. What plays (the prefab, the sound's address, the vibration pattern), durations, strengths and colors go in the
   part's config ([Adding a config](Config.md), H11), so another effect is chosen without code.
6. `prefab.check` on the effect prefab; the tests from `find_tests.py`; `check_source.py`. How it looks is checked
   with `play.run` and a screenshot where it plays; how it sounds and moves is checked by hand.

## Rules

B5, C19–C21, D13, D14, D21, D38, E1, F8, H9, H11, K16, L10.

## Check before handing over

- `unity_files.py` lists nothing of the effect in `effectOutsideEffects`.
- No sound or vibration is played outside `IAudioService` and `IHapticsService`.
- The `play.run` screenshots are shown; the checks by hand (sound, motion) are named as not automated.
