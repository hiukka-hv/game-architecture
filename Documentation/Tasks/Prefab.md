# Making a prefab or widget

## When

A new prefab (a UI widget, a gameplay piece, a level), a Prefab Variant, or a change to a prefab that other prefabs
hold. How it is split, reused and configured is in [Prefabs](../Prefabs.md); read it first. Popups follow
[Making a popup](Popup.md); screen layout follows [UI Layout](../UILayout.md).

## What already exists

- Controls: [Capabilities](../Capabilities.md#screens-popups-and-ui-parts), "Buttons and controls" (`ActionButton`,
  `IconButton`, `Slider`, `Toggle`, `Switch`, `Dropdown` in `Shell/Shared/Prefabs/Controls`), "A long scrolling
  list", "Texts in several languages" (`LocalizedText`).
- Shell and template content moved into the game (*Import And Move*) and examples copied into it
  (*Copy Example To Game*): [Templates](../Templates.md).
- Commands: `prefab.check`, `prefab.render`. `find_references.py` lists the prefabs and scenes that hold a prefab.

## Where

The smallest owner that holds every user ([Naming](../Naming.md#folder-layout) D13): one function,
`<Scene>/<Function>/Prefabs/<Purpose>.prefab`, its variants' prefabs included (function named by D37); several
functions of a scene, `<Scene>/Prefabs/<Role>/`; several
scenes, `Shared/<Function>/Prefabs/` or `Shared/Prefabs/<Role>/` (D22). Levels are
`<Scene>/Levels/Prefabs/Level<Number>.prefab`.

## Choose the kind

| The need | Make |
| --- | --- |
| A part used more than once (a counter, a booster button) | Its own prefab; screens hold instances (F29) |
| A part made at run time, one per item (a booster button, a list row) | Its own prefab in a serialized field of the part that spawns it; pooled when there are many (Pooling) |
| One object with a different look or extra objects (levels, color versions) | Prefab Variants of one base prefab |
| One object with different tuning | The same prefab with another config asset (K11) |
| A different look for a package or template prefab | A Prefab Variant in the game; never edit the package prefab (C12) |
| A part with its own behavior or its own config (a banner, a notice, a counter), even when used once | Its own script and prefab in its function's folder; the screen holds an instance (K1, K3) |
| Objects that only draw (a frame, a background, a label) and are used once | Child objects of the prefab they belong to |

## Steps

1. List the parts of the prefab (K1-K4). For each, look for an existing one (What already exists, K15) and choose how
   the new use covers its difference (K11); say where each of its values is set (K16).
2. When changing a prefab others hold, list them: `find_references.py --path <prefab> --also <template or game>` (A3).
3. Make it with `prefab.apply` (B5, C8): `create` for a new prefab, `variantOf` for a Variant, `instance` to nest
   one. Its scripts take references through serialized fields, set with a `set` operation and a `reference`. Only
   what no operation does is done by hand in the Editor, with the exact steps given to the user.
4. Shape each part as K8-K10 say: the root for placing, `Visual` for look and motion, art in its proportions, each text
   of its kind. Name each object by role in PascalCase (D29, F38); keep scale 1 (F34); a button keeps its art's size
   (F30).
5. `prefab.check`; for UI, `prefab.render` of a screen that holds it, at the three sizes.
6. Run `prefab.check` on each user from step 2, then the tests from `find_tests.py` and `check_source.py`.

## Rules

A3, B5, B6, C8, C12, D13–D15, D22, D29, D37, F10, F29–F38, H1, H8, K1–K16.

## Check before handing over

- `prefab.check` reports nothing on the prefab and on each user.
- No user lost a reference: each opens without a missing script or prefab.
- Each part opened alone shows a real case (K6), and `unity_files.py` lists no `stretchedArt` for it.
