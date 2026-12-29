# Making animation

## When

Something moves, scales, fades or plays a skeleton: a Spine character, an Animator state, or a move code drives (a
piece flying to a slot, a counter rolling). When it plays is the feature's logic; this guide covers how it is made.

## What already exists

- Screen and popup transitions: [Capabilities](../Capabilities.md), "Move between Menu, gameplay and other routes",
  the shared popup transition ([UINavigation](../../Assets/UnityArchitect/Modules/UINavigation/README.md)).
- Button press motion: `ActionButtonMotionConfig` ("Buttons and controls"); rewards flying: "A coin counter, and
  rewards flying into it".
- Moves written in code as examples: `InAppNotificationMotion` (Shell `ApplicationUi`).
- The core has no tween library: a move is a small motion class of its feature.

## Where

Skeleton files in the `Art/<Skeleton>` of the function that shows it, and its prefab in that function's `Prefabs`
(D20); an Animator controller and its clips next to the prefab they drive; a motion class in the feature's
`Runtime` (with `Runtime/Presentation` when it has several parts).

## Choose the kind

| The motion | Make |
| --- | --- |
| A character or prop an artist animated | Spine: `SkeletonAnimation` in the world, `SkeletonGraphic` on a canvas (D20) |
| A few fixed states a designer edits (idle, pressed, open) | An Animator with its clips |
| A move whose target is known only at run time (fly to a slot, roll a number) | A motion class in code |

## Steps

1. Reuse a transition, the button motion or the reward flight before making one.
2. Spine: import the `.json`, `.atlas.txt` and pages into `Art/<Skeleton>` and let spine-unity generate its assets
   (D20); animation names come from the skeleton, so the code reads them from a serialized field, not a literal.
3. A motion in code: durations, distances and curves in the feature's config ([Adding a config](Config.md)); it
   follows elapsed time and sets its exact end value (L4), and runs only while it moves (L1). A move someone waits
   for returns a task, takes a cancellation token and ends in its final state when cancelled
   ([MVP](../../Assets/UnityArchitect/Modules/MVP/README.md), L13).
4. Move, scale or fade the part's `Visual`, never its root (K8): the root's place belongs to the holder, and the
   saved scale stays 1 (F34).
5. Objects that animate often under UI text get their own child `Canvas` (F35).
6. `prefab.check`; the tests from `find_tests.py`; `check_source.py`. Its poses are checked with `play.run`
   screenshots at the moments that matter; how it moves is checked by hand.

## Rules

B5, C8, D20, E1, F34, F35, H1, H11, K8, K16, L1–L4, L13.

## Check before handing over

- No duration or distance is written in code; each lives in a config.
- Cancelling the move (closing the screen) leaves the object in its final state.
- The `play.run` screenshots are shown; the motion check by hand is named as not automated.
