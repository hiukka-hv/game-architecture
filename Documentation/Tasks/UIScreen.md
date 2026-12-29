# Making a screen or HUD

## When

A new screen, HUD or full-screen panel, or a change to one's layout. A popup follows [Making a popup](Popup.md) first;
its layout follows the steps below. A widget inside a screen follows [Making a prefab or widget](Prefab.md).

## What already exists

- Screens to copy or extend: [Capabilities](../Capabilities.md#screens-popups-and-ui-parts) ("A home screen with a
  Play button": `MenuScreen.prefab`; "UI that lives above every route": `ApplicationUi.prefab`).
- Layout parts: `UGuiAdaptiveCanvasScaler`, `UGuiSafeAreaFitter`, `UGuiImageSlot`, `UGuiTextStyle`, `LocalizedText`,
  the controls of "Buttons and controls"; the rules and their reasons are [UI Layout](../UILayout.md).
- Commands: `prefab.check`, `prefab.render` (with `mockup` for an overlay).

## Where

The screen's function folder, or the scene's `Prefabs` when it is the scene's root screen holding several functions
([Naming](../Naming.md#folder-layout) D13); its art in the same owner's `Art` (D19).

## Steps

1. Read the mockup's size; it is the reference resolution (F1–F3).
2. Lay out the layers: Background, Header, Content, Overlay, Full-screen effect (F4–F8); put `UGuiSafeAreaFitter`
   on each layer the player reads or taps (F9).
3. In each layer, the anchor groups `TopLeft` ... `BottomRight` (F11–F13); each element in the group of the edge it
   sits on, positioned from the mockup (F14–F18).
4. Widgets: split the screen into parts ([Prefabs](../Prefabs.md), K1-K7); reuse the controls and shared prefabs; a
   part used twice is its own prefab (F27, F29); a button keeps its art's size (F30); stretchable frames 9-sliced
   (F31); decorations without Raycast Target (F33); scale 1 (F34).
5. Text: `LocalizedText`, its rect the free space of its frame, Auto Size, a `UGuiTextStyle` per mockup style, a view
   component for values code fills (F19–F28); `font.apply` with the prefab and `apply` (F28).
6. `prefab.check`, then `prefab.render` with the mockup at the three sizes; fix offsets until the mockup-size render
   overlays the mockup and the notch and tablet renders keep everything inside (F40).
7. The game's content tests call `UGuiLayoutChecks` on the prefab (F41); then `find_tests.py` and `check_source.py`.

A render shows the saved prefab: children saved active (a notice, a counter) show, parts spawned at run time (one
button per item) do not, and texts show their placeholders.

Steps 2 to 5 are `prefab.apply` operations (B5): `add` and `instance` for the layers, groups and widgets, `rect`
for anchors and offsets, `component` and `set` for the parts and their fields. One call may hold all of them; a
failed operation saves nothing. Only what no operation sets is done by hand in the Editor, with the exact objects
and values given to the user, and the missing operation goes to the Backlog.

## Rules

B5, C8, D13, D19, D29, F1–F38, F40–F42, H1–H11, K1–K16, L1–L13.

## Check before handing over

- `prefab.check` reports nothing.
- The three renders are shown to the user next to the mockup, the mockup-size one as an overlay.
