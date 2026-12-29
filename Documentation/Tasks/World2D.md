# Making world objects

## When

A sprite, piece, board or other object drawn in the game world (not on a canvas), its draw order, its collider or its
physics settings. What the object does in play is the feature's logic ([Features](../Features.md)); this guide covers
how it is set up in Unity.

## What already exists

- Pools: [Capabilities](../Capabilities.md), "Reuse objects instead of creating them" (`IUnityGameObjectPoolService`,
  `IObjectPool<T>`).
- Input: "Input maps and actions without Unity types in game code" (`IInputService`).
- Commands: `prefab.check`; `find_references.py` for the prefabs holding a piece.

## Where

The prefab and its art in the function that shows it (`Gameplay/Board/Prefabs`, `Gameplay/Board/Art`; D13, D14,
D37); its sprites packed by the scene's Sprite Atlas (D36);
sorting layers, physics layers and the collision matrix in `ProjectSettings` (TagManager, Physics2DSettings).

## Steps

1. Make the object a prefab (see [Making a prefab or widget](Prefab.md)) in the shape of a world part
   ([Prefabs](../Prefabs.md#shape-of-a-part)) with a `SpriteRenderer` at the sprite's size; scale stays 1 unless the
   mockup scales it, and then by one factor for x and y (K9).
2. Draw order: put each renderer in the sorting layer of its role and order it inside the layer (C19); group the
   parts that draw as one under a `SortingGroup`. A missing layer is added in Project Settings > Tags and Layers,
   and its name goes in the change's description.
3. Taps and contacts: a collider sized to the visible part; give the kind of object its own physics layer and turn
   off the collision pairs that never touch in Physics 2D settings.
4. Many copies made and removed during play come from a pool (C21); the prefab is rented inactive, set up, then
   activated.
5. Values someone tunes (speeds, sizes, spacing) live in a config ([Adding a config](Config.md)).
6. `prefab.check`; the tests from `find_tests.py`; `check_source.py`. Draw order is checked with `play.run`
   screenshots; motion is checked by hand.

## Rules

B5, C8, C19, C21, D13, D14, D29, D36, D37, E1, K1–K16, L1–L13.

## Check before handing over

- Each renderer's sorting layer matches its role; no overlap is fixed by moving an object to another layer.
- The `play.run` screenshots are shown; the motion check by hand is named as not automated.
