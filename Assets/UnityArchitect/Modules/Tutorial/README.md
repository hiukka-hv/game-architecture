# Tutorial

Data-driven tutorials. The Systems assembly runs them: what starts a tutorial, its steps in order, what finishes each
step, which taps reach the game, and which tutorials are done. The Unity adapter authors tutorials as assets and shows
steps through a prefab overlay. Nothing in the module knows a game: targets, styles and signals are names the game
chooses.

## Composition

Add `TutorialModule`, or register `TutorialService` yourself. Supply an `ITutorialProgressStore` to remember finished
tutorials (the Core game stores them in player progress); without one, `TransientTutorialProgressStore` forgets them
on restart. Register tutorials with `TutorialCatalog.RegisterAll(service)` at start.

Put one `TutorialOverlay` prefab instance above the game UI and call `Bind(service, gameClock)`. The overlay ticks the
service every frame, so step delays and timed steps need a bound overlay.

## Authoring a tutorial

Create `Unity Architect/Tutorial/Tutorial` and add it to a `Unity Architect/Tutorial/Catalog`.

| Field | Meaning |
| --- | --- |
| `id` | Saved once done; a new id shows the tutorial again to players who finished the old one |
| `start` | Condition met by a signal, usually `SignalCondition` (`level.start` with argument `1`) |
| `keptPopups` | Routes of popups the tutorial is about; step gates that close popups leave them open |
| step `textKey` | Localization key of the bubble text |
| step `targetId` | What the step points at; empty for none |
| step `style` | Name of a `TutorialStyle` on the overlay prefab; empty for the first |
| step `input` | `None` every tap reaches the game; `TargetOnly` only taps on the target; `BlockAll` none |
| step `pausesGame` | Holds game time through `IGameClock` while the step shows |
| step `delaySeconds` | Real seconds before the step shows, so the previous move can finish |
| step `completion` | `TapTargetCondition`, `TapAnywhereCondition`, `SignalCondition`, `DelayCondition`, or your own |

The game raises signals with `service.Raise(new TutorialSignal(name, argument))`. The overlay raises
`tutorial.tap-target` and `tutorial.tap-anywhere`.

## Targets

A target id is found by, in order: resolvers added with `overlay.AddResolver` (for things that exist only at run
time, such as the item a player should tap), then an enabled `TutorialTarget` component with that id (UI elements and
fixed scene objects, no code).

## Highlight

A style's `highlight` picks what the shade leaves lit:

- `Rect` (default): a rectangle around the target, `spacing` included, from four shade images.
- `Shape`: only the target's own outline. A resolver that also implements `ITutorialHighlightSource` lists the
  target's renderers (`TryGetRenderers`); a scene `TutorialTarget` lists its own. Each frame `TutorialShapeMask` draws
  their silhouettes, as the main camera sees them, into a half-size texture, and the prefab's `ShapeShade` image
  darkens everything else, HUD included. `shapeSpread` grows the lit outline in screen pixels and `shapeSoftness`
  fades its edge. Without renderers (UI targets) or without the prefab's `ShapeShade` and shaders, the step uses
  `Rect`.

Bubble, hand and taps use the target's rectangle in both modes. The renderers are only read, never changed.

## Input

The overlay blocks taps by the step's `input`; taps inside the target's hole pass through. Gameplay that reads the
pointer directly must skip taps over UI (`EventSystem.IsPointerOverGameObject`) to be blocked, and should ask
`service.Allows(targetId)` before acting on a tap when several things share the hole.

A `TargetOnly` step whose target is not found for `missingTargetSeconds` (1 on the overlay) lets every tap through and
logs one warning with the tutorial and target id, so a wrong id never locks the screen; it blocks again when the target
shows up. A `BlockAll` step always blocks. Another view of the service reports this with `service.SetTargetMissing`.

## Look

The overlay prefab owns every part: blocker, four shade images, bubble with frame and text, mascot, hand and continue
line. A game makes a prefab variant with its art. Each `TutorialStyle` names a look: shade darkness, bubble near the
target or anchored, and which parts show. Steps pick a style by name.

`Bubble Min Height` above zero shrinks the bubble to fit its text, down to that height, with the text's inset in the
prefab as padding; the prefab height is the most. Give the frame a sliced sprite so its corners and tail keep their
shape. The text keeps its place on the frame's body when the frame flips below a target.

`Mascot Offset` places the mascot against the bubble centre. Without a target it applies as set, so the tail can
point at the mascot as it talks. With a target its vertical part points away from the target, wherever the bubble
is placed: the mascot sits above the bubble when the target is below it and below the bubble when the target is
above, so it never covers what the hand points at.

`Mascot Beside Tail` keeps the mascot on the tail's side instead: the offset applies as set, its vertical part
mirrored when the bubble flips below its target. Set the offset to the side of the tail (for example to the right
of a tail near the bubble's right edge, overlapping the bubble's corner) so the mascot does not cover the target.

`Bubble Tail` (optional) is a tail of its own, a child of the bubble drawn pointing down with its pivot at the middle
of its top. It slides along the bubble's edge to the target (`Tail Margin` keeps it off the round corners), so it also
points at targets near the screen's sides, and turns over when the bubble sits below its target; the frame then never
flips and needs a sprite without a tail. `Tail Inset Bottom` / `Tail Inset Top` hide its top inside the bubble's edge.
With it, `Tail X` 0.5 centres the bubble on the target, and the mascot moves to the bubble's other side when it would
cover the tail or the target or leave the screen. Without a target the tail points to the mascot. When the
style shows the hand, the bubble stays above the target where there is room, clear of the hand. Empty keeps the tail
drawn in the frame, placed by `Tail X`.

## Extending

| Need | Add |
| --- | --- |
| A tutorial | A `TutorialDefinitionAsset` in the catalog |
| A UI or scene target | A `TutorialTarget` component |
| A run-time target | An `ITutorialTargetResolver` |
| A new way to start or finish | A `[Serializable]` `ITutorialCondition` class; the Inspector lists it |
| A new look | A `TutorialStyle` entry or a prefab variant |
| Light only the target's outline | A style with `highlight: Shape` and an `ITutorialHighlightSource` on the resolver |
| Something a step must wait for or clear away | An `ITutorialStepGate` added with `service.AddStepGate` |
| Another save location | An `ITutorialProgressStore` |
