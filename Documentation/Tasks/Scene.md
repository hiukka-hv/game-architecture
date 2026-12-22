# Adding or changing a scene

## When

A new scene, a game's own Splash or Loading scene, or a change to what a scene holds.

## What already exists

- The shell's scenes and startup: [Startup flow](../../Assets/Game/Shell/README.md#startup-flow), Capabilities
  "Load scenes additively, with scene-scoped services".
- The Scene Authoring wizard and **Repair Scene Registration...**: one step for the scene file, its Addressables
  entry, its `GameScene` config and its Scene Catalog entry ([Scene](../../Assets/UnityArchitect/Modules/Scene/README.md#authoring-workflow)).
- A game's scenes, routes and Splash or Loading replacements: its feature set
  ([Templates](../Templates.md), "What a template adds").
- Playing any catalog scene through Bootstrap: the **Scenes** menu.

## Where

`<Scene>/Scenes/<Scene>.unity` and `<Scene>/Configs/<Scene>Scene.asset` in the project that owns it (D13).

## Steps

1. Reuse a shell or template scene, or replace it through the feature set (Splash Scene, Startup Loading Scene,
   Navigation Loading Scene), before adding one.
2. Create or repair it with the Scene Authoring wizard (B5), never by registering its four records by hand.
3. Keep the scene thin (C5): a scene root, its installer and its screens; behavior lives in features.
4. List the `GameScene` in the feature set's **Scenes**, and its route in **Routes** when it is a destination.
5. Play it through Bootstrap from the **Scenes** menu; the tests from `find_tests.py`; `check_source.py`.

## Rules

B5, C1–C6, C10, D13, D10.

## Check before handing over

- Architecture Dashboard > Validation reports nothing for the scene.
- The scene opens from Bootstrap by its route.
