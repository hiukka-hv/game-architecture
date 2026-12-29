# Prefabs

How a prefab is split into parts, how a part is reused, and where each of its values is set. It binds UI and world
prefabs of the core, every template and every game. The steps to make one are in
[Making a prefab or widget](Tasks/Prefab.md); the layout of a screen is in [UI Layout](UILayout.md); how the code
behind the parts is split is in [Features](Features.md).

## Goal

- A designer finds a part by its name, opens its prefab alone and sees it as it looks in play.
- Changing a part's look, text or numbers is done in the Inspector, without code.
- A part is placed in a second screen, or deleted, without editing the part.

## Splitting a big prefab

- **K1** A part is a prefab with one root script. The script holds serialized references to objects of its own prefab;
  nothing outside reaches past the root script into the part's children.
- **K2** A big prefab (a screen, a HUD, a popup, a level) puts parts together. Its root script holds serialized
  references to the root scripts of its parts, places them and passes them their data. It does none of their work:
  no part's timer, animation, text or picture.
- **K3** An object becomes a part of its own when one of these holds: it has its own behavior or config; it is used
  twice; it is made at run time; it is shown and hidden on its own; someone else edits it. An object that only draws
  and changes with its holder stays a child. A single image never becomes a part; a text is always an instance of the
  shared text prefab (F19).
- **K4** Look at the split again when a prefab has more than about 30 objects of its own, nested instances not counted,
  or when its root script has more than one job (H1).

```text
Hud.prefab                    HudView: references to the parts, no part's work
├── Header (safe area)        a layer and its anchor groups (F4-F13)
│   ├── CoinCounter           instance of a shared part
│   └── LevelFrame            instance of a part of this function
├── Overlay (safe area)
│   └── Notice                instance: own script, own config
└── WarningFlash              instance: own script, own config
```

## A part stands alone

- **K5** A part does not know who holds it or what sits beside it: no `GameObject.Find`, no lookup of a parent's or
  sibling's class, no path or child index. It is given what it shows (`Show(data)`) and tells what happened with a C#
  event. Two lookups are allowed: a framework object above it (its `Canvas`), and a hit collider's own view after a
  tap.
- **K6** A part opened alone in Prefab Mode shows a real case: a demo picture, a text of real length, a real amount
  (F17). It logs nothing when it is placed and nobody has filled it yet.
- **K7** A reference the part cannot work without is checked once when it is bound, with an error that names the object
  and the field. An optional reference says "optional" in its `Tooltip`, and the part works without it.

## Shape of a part

| | UI part | World part |
| --- | --- | --- |
| Root | `RectTransform` at the size of its art, the script, a `CanvasGroup` when it fades | the script, the collider, a `SortingGroup` when it has several renderers (C19) |
| Look | child `Visual`: frame (9-slice), icon, texts | child `Visual`: sprites, a skeleton |
| Set by code | `UGuiImageSlot` for pictures, a view component for texts (F17, F26) | the script gives the sprite its size from its config |
| Points | - | empty children named for their use (`EffectPoint`, `HoldPoint`) |
| Effects | instance from `Effects` (C20, D38) | instance from `Effects`, from a pool when frequent (C21) |

- **K8** The root belongs to whoever places the part: position, size and order. An animation of the part moves, scales
  or fades its `Visual`, never the root, so placing it and animating it do not fight.
- **K9** Art keeps its proportions, in the UI and in the world:

  | The art | How it is sized |
  | --- | --- |
  | Fixed picture | its native size (F16); smaller or larger with one factor for width and height |
  | Picture set by code or data | UI: `UGuiImageSlot` (F17); world: one width or height from the config, the other from the sprite |
  | Frame, pill or panel that stretches | a 9-slice sprite with borders, **Sliced** (F31); world: `SpriteRenderer.size`, scale 1 |
  | Pattern that repeats (belt, floor) | **Tiled**; its length changes, its thickness does not |
  | Full-screen background | `AspectRatioFitter` **Envelope Parent** (F4) |

  A parent with a different x and y scale stretches everything under it, so no object that holds art has one. On a
  `SpriteRenderer` set `drawMode` before the sprite: setting it after the sprite makes Unity rescale the object.
  `unity_files.py` reports art out of proportion as `stretchedArt`.
- **K10** Text in a part is one of three kinds:

  | Text | How |
  | --- | --- |
  | Fixed words | `LocalizedText` with its key in the Inspector (F19) |
  | Words with a value | a key whose translation holds the placeholders; code passes the values |
  | A number alone | a format field (`x{0}`, `{0}/{1}`) with its placeholders in the `Tooltip`, written with `SetText(format, value)` |

  Code never joins pieces of a sentence: the word order changes with the language. Style, size and overflow follow
  F20-F28; a text that changes many times a second follows F42.

## Reusing a part

- **K11** Choose the smallest way that covers the difference:

  | The new use differs in | Use |
  | --- | --- |
  | Its data (another icon, amount, name) | the same prefab; the holder calls `Show(data)` |
  | A setting of this one copy | an override of a field on the instance's root script |
  | Its tuning (times, sizes, sounds) | the same prefab with another config asset |
  | Its look or its extra objects | a Prefab Variant |
  | A step of its flow | a subclass of the part's base class (H10), in a prefab of its own that nests the shared look |
  | Everything but the name | another part; do not force them together |

- **K12** An instance overrides only its place, its size and fields of its root script. A change deeper inside goes in
  the part itself, in a Variant, or in a new field of the root script: an overridden value no longer follows the
  part when the part is changed.
- **K13** A part sits with its only user and moves up when it gets a second one: function, then scene, then `Shared`
  (D13, D22), then the core or the template ([Reusable Parts](ReusableParts.md), G2). Write it from the start so that
  this move is only a move: no name, text, picture or class of its holder inside it.
- **K14** Kinds that share a flow share a base class, and kinds that share a look share a nested prefab or a base
  prefab; the two are chosen separately. Do not inherit only to reuse a picture, and do not copy a prefab to change a
  number.
- **K15** Before making a part, look for one ([Capabilities](Capabilities.md), then the scene's and `Shared`'s
  `Prefabs`). A part that almost fits gets an optional field whose default keeps its present look (G1).

## Where a value is set

- **K16** Every value has one place, chosen by who changes it:

  | The value | Where |
  | --- | --- |
  | A reference to an object of the same prefab | `[SerializeField]` on the root script |
  | The shape of this prefab: spacing, width of a slot, offsets of its points | `[SerializeField]` with a `Tooltip` on the root script |
  | Tuning of the behavior: times, curves, amounts, sounds, formats several copies share | the part's config asset (H11, D23), referenced by the root script |
  | One copy differs from the others | a field of the root script, overridden on the instance |
  | What happens in this run: amount, item, state | passed in with `Show(data)`, never serialized |
  | An id, key, route or address | a field with its picker (E1) |

  A value is never both a serialized field and a config value. A field that no copy will ever set is a constant.

## Check

Before handing over a prefab, answer with evidence: which parts does it hold, and which prefab is each? Does each open
alone and look right? Placing one in another screen edits which files? Changing its time, text format, picture or
color needs code? An answer that names code or another part is a split to fix.
