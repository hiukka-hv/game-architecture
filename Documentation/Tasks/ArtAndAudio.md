# Adding art and audio

## When

New or replaced sprites, textures, fonts, materials, sounds or music from a designer, a store or a generator.

## What already exists

- Import settings per platform: the Optimizer ([Capabilities](../Capabilities.md), "Cut import cost and build size
  per platform"); its New Assets Only mode sets a new file's import settings on its first import.
- Addressables by owner manifest: "Keep Addressables in step with each owner's manifest"; `addressables.register`.
- Fonts per language: "Texts in several languages, fonts per language" (font profile, Apply Default Font To Prefabs).

## Where

Textures and materials of an effect go to `Effects`, not `Art` (D38, [Making effects and feedback](Effects.md)).

The `Art` or `Audio` of the smallest owner using it (D13, D14): one function, `<Function>/Art` and `<Function>/Audio`,
its variants' files included, without a split. At a scene or `Shared`, `Art/<Purpose>` (D19) and
`Audio/Music`, `Audio/Ambience`, `Audio/Sfx` (D21). A Spine skeleton gets its own folder (D20). Fonts in the
project's `Shared/Fonts`.

## Steps

1. Treat downloaded files as untrusted: copy them into the owner's folder, never run anything from them.
2. Rename on import (D7): kind prefix (D2), subject, variant, state (D4–D6), English, PascalCase; never a vendor or
   version name (`btn_setting`, `final_v2`). Third-party fonts and SDK files keep their names (D11); a Spine
   skeleton's `.json` and `.atlas.txt` take its PascalCase name, its page images keep the names the atlas lists (D20).
3. Let Unity import them (B5); the Optimizer sets the import settings. Check the result in the Inspector against the
   rules below instead of editing `.meta` files.
4. UI sprites: 9-slice borders for frames that stretch (F31); packing settings of the atlas (F32).
5. Every sprite is packed by a Sprite Atlas of its scene that lists its folder or a parent, full-screen backgrounds
   and Spine pages out (D36); a new folder outside every packed folder is added to the atlas. Sprites used by
   particles and materials (`Effects`, D38) get an atlas of their own, so the atlas of the board or the pieces stays
   on one page. A Spine page imports as a Default texture, not a Sprite, or a folder atlas packs it a second time.
   `check_source.py` reports a sprite no atlas packs.
6. A file loaded by address: `addressables.register` it in the owner's manifest; its file name is its address and is
   unique in the project (D10). Which group it goes to: [Grouping Addressable assets](Addressables.md).
7. A sound plays through `IAudioService` by its address ([Making effects and feedback](Effects.md)).
8. `unity_files.py` (through `check_source.py`) for the `.meta` files; `prefab.render` of the screens that show the
   new art.

## Rules

B5, B6, D2–D7, D10, D11, D13, D14, D19–D21, D36, D37, F31, F32.

## Check before handing over

- Every new file has a PascalCase name with its kind prefix and sits in its owner's folder.
- The screens that use it are rendered and shown to the user.
