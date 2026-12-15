# UI Layout

How to build a screen from a design mockup so it matches the mockup and fits every phone and tablet. Read it
before building or reskinning a screen, popup or HUD.

## 1. Canvas

- The scene's canvas has `UGuiAdaptiveCanvasScaler` next to its `CanvasScaler`: **Scale With Screen Size**,
  **Expand**, reference `1080 x 1920` on a portrait screen and `1920 x 1080` on a landscape one. Keep the
  reference of the game's orientation equal to the mockup size.
- Then one canvas unit is one mockup pixel: positions and sizes are read straight off the mockup, with no
  conversion factor.
- Expand keeps the whole reference area visible: a taller phone gets extra height, a tablet extra width. Never
  place anything assuming the canvas is exactly the reference size.

## 2. Layers of a screen

| Layer | Holds | Anchors | Safe area |
| --- | --- | --- | --- |
| Background | full-screen art, scene dressing | stretch, with `AspectRatioFitter` **Envelope Parent** at the art's ratio | no: it bleeds to the screen edges |
| Header | currencies, avatar, settings, close | children anchored to the top edge or corner they sit on | yes |
| Content | the main call to action, panels | children anchored to the edge or center they sit on | yes |
| Overlay | badges, notices over the rest | as Content | yes |

- Put `UGuiSafeAreaFitter` on every layer that holds something the player reads or taps, so a notch,
  punch-hole or home indicator never covers it. Only background art stays outside the safe area.
- On a prefab variant, an inherited object cannot move to another parent: give its current parent the fitter.

## 3. Anchor groups

Inside each layer, elements that share an anchor live in one group, so a whole corner or edge moves by editing
one rect.

```
Header (safe area)
├── TopLeft
├── TopCenter
└── TopRight
Content (safe area)
├── Center
└── BottomCenter
```

- Group names are fixed: `TopLeft`, `TopCenter`, `TopRight`, `Left`, `Center`, `Right`, `BottomLeft`,
  `BottomCenter`, `BottomRight`. Create only the groups a screen uses.
- A group fills its layer (anchors 0 to 1, offsets 0); give it margins to move all its children at once.
- An element goes in the group of the edge or corner it is anchored to. The shell's MenuScreen already has these
  groups; a prefab variant uses them, because it cannot move an inherited object to another parent.

## 4. Anchor each element to where it sits

Pick the anchor from the mockup, then set the position as the element's **center offset from that anchor**,
in mockup pixels, with a centered pivot.

| Where it sits in the mockup | Anchor | Example |
| --- | --- | --- |
| A corner | that corner | avatar top-left, settings top-right |
| The top or bottom, around the middle | top-center or bottom-center, x offset from the center | currency counters, the Play button |
| The middle of the screen | center | a dialog panel |
| Spans the width | stretch horizontally, with left and right margins | a top bar, a progress strip |

- Offsets from the left use `x` from 0; from the center use `x - width / 2`; from the right use
  `x - width`. Vertically, top anchors use a negative `y`, bottom anchors a positive one.
- Size elements at the sprite's pixel size (`Image` native size) unless the mockup scales them.
- Art that code or data sets (an offer's picture, a title image, an item icon) sits on a `UGuiImageSlot`: the
  view calls `slot.Set(sprite)` and the slot gives the image the sprite's native size, shrunk into its **Box**
  (the largest size the mockup allows) with the sprite's proportions. Keep a **demo sprite** on the image in the
  prefab (one real case from the data), so the prefab shows a real layout while editing; the view replaces it.
- Parts inside a widget (a counter's icon, amount and plus button) anchor to the widget, not to the screen.

## 5. Text

Every text must stay readable and inside its frame whatever it holds: a longer translation, a bigger number,
a larger font.

- Use the shared localized text prefab so the game's font profile applies.
- Give the text a rect that is exactly the free space of its frame: between the icon and the plus button of a
  counter, inside the face of a button (not its rim).
- One-line labels (buttons, counters, titles): no wrapping, **Auto Size** on with a minimum that is still
  readable (about 60% of the maximum) and the mockup size as the maximum, **Ellipsis** overflow as the last resort.
- Multi-line text (descriptions, messages): wrapping on, Auto Size between a readable minimum and the mockup
  size, and a frame tall enough for the longest language; check the longest translation.
- Amounts: `WalletBalanceView` **Compact From** (for example 100000) shortens large values to `100K` or
  `1.2M` before the text has to shrink.
- An outline or glow from the mockup is a TMP **material preset** per color, made from each font the game
  localizes to and kept next to the font (`<Font>Outline<Color>.mat`). A `UGuiTextStyle` asset
  (`Shared/Configs/Outline<Color>TextStyle.asset`) lists the preset of every font, and the text gets a
  `UGuiTextStyleBinding` to it: a localized font swap then picks the same look for the new font, and texts that
  share a style share materials. Never edit a text's own material instance.
- The mockup's text size and color live in the same `UGuiTextStyle` (**Set Color**, **Font Size**, **Font Size
  Min** for auto size), not on each text: every text gets a style binding, even one without an outline.
- Text that code fills (amounts, "Level {0}") gets its view component; never bake the value into the prefab.
- A button that shows only an icon uses the shell's `IconButton` (`Shell/Shared/Prefabs/Controls`), not an
  `ActionButton` with its label hidden: the action button shows its label again when it stops being busy. Give
  `IconButton` its sprite on the root Image.
- Text in a game's prefabs uses its font profile's default font, so the Editor shows what play shows: run
  **Apply Default Font To Prefabs** on the profile after creating prefabs or changing that font.

## 6. Building blocks

| Rule | Why |
| --- | --- |
| A widget used more than once is its own prefab (`CurrencyCounter.prefab`); screens hold instances. | One fix reaches every copy. |
| Anything tappable is at least about 100 x 100 canvas units; a smaller icon gets a transparent hit area. | Small buttons are missed on phones. |
| A frame that can stretch (pill, panel) is a 9-slice sprite (Sprite Editor borders) on an `Image` of type **Sliced**. | Stretching a simple sprite bends its rounded ends. |
| A screen's UI sprites share a Sprite Atlas (`Art/Hud.spriteatlasv2`) with **Tight Packing** and **Rotation** off; full-screen backgrounds stay out. | Fewer draw calls; UI images draw the whole sprite rect, so tight packing shows neighbors. |
| Decorative images and texts have **Raycast Target** off. | They must not swallow taps meant for a button. |
| A RectTransform's scale stays 1; size comes from its rect. Scale is for animation only. | Scale breaks hit areas, auto size and safe area. |
| Text that changes often (timers, rolling amounts) sits under its own child `Canvas`. | A change redraws only that canvas. |
| A list of a varying number of items uses a Layout Group or a virtualized list, never hand-placed items. | Items come and go without manual edits. |
| Shared colors (text brown, outline navy) live in one place: a text style or a palette config. | One color, one source. |
| Objects are named by role (`CoinCounter`, `StartButton`), groups by anchor. | Code and tests find objects by name. |

## 7. Check before handing over

Render the screen at least at:

- the mockup size (`1080 x 1920`): it must overlay the mockup;
- the longest values: a big amount, the longest translation, a three- or four-digit level;
- a tall phone with a notch (`1080 x 2340`, safe area 60 px top and 100 px bottom): controls move inside the
  safe area, the background still fills;
- a tablet (`1536 x 2048`): nothing stretches or leaves the screen; edge-anchored parts stay at their edges.

Compare each render with the mockup and fix the offsets until the mockup-size render matches it. In the Editor,
**Tools > Unity Architect > UI > Mockup Overlay** lays the mockup over the prefab open in Prefab Mode (opacity,
red tint); it is never saved into the prefab. Use the Device Simulator for the other sizes.

A game's content tests call `UGuiLayoutChecks` on each screen and popup prefab: `StretchedImages` (art not in its
sprite's proportions), `SlotsWithoutDemo` (art set by code without a slot or demo sprite) and `UnstyledTexts`
(text without a style binding). Each returns the paths that break the rule.
