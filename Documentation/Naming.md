# Naming

These rules bind every new or renamed folder and asset the repository owns: the
core (`Assets/UnityArchitect`), the shell (`Assets/Game`), every `template/*`
branch and every game project built from them. An existing name that breaks them is renamed when its content is
replaced or reworked, as its own change (see [Renaming](#renaming)); it
is never copied as a pattern for new files.

## Common rules

- **D1** Use `PascalCase` with no spaces for project-owned technical folders and asset
  filenames. Letters and digits only: no spaces, `_`, `-`, `.` or `()` in the
  base name, and no lowercase first letter.
- **D2** Audio and UI art start with their kind prefix (table below), so a name read alone, in code, a picker or an
  Addressables address, says what the asset is. An image and a sound of one subject then never share an address:
  Sync Addressables takes the file name without its extension as the address and stops on a repeat.

  | Kind | Prefix | Example |
  | --- | --- | --- |
  | Sound effect | `Sfx` | `Audio/Sfx/SfxPlateDrop.wav` |
  | Music | `Music` | `Audio/Music/MusicMenu.ogg` |
  | Ambience loop | `Ambience` | `Audio/Ambience/AmbienceKitchenLoop.wav` |
  | Voice | `Voice` | `Audio/Voice/VoiceWelcome.wav` |
  | Background | `Background` | `Art/Background/BackgroundMenu.png` |
  | Icon | `Icon` | `Art/Hud/IconCoin.png` |
  | UI frame, button, panel | `Ui` | `Art/Hud/UiButtonGreen.png` |
  | Effect | `Fx` | `Art/Effects/FxSparkle.png` |
  | Gameplay sprite (board piece, item, character) | none | `Art/Board/Slot.png`, `Art/Items/Star.png` |

- **D3** Any other type prefix is not used: no `SO_`, `PF_`, `MAT_`, `SCN_`, `SPR_`, `TEX_`, `SFX_`, `sfx_`, `btn_`,
  `icon_` or `fx_`.
- **D4** After the prefix, name by what the asset is in the game, subject first, then an optional variant, then an
  optional state: `Slot.png`, `SlotLocked.png`, `TileRoundLarge.png`, `UiButtonGreen.png`, `SfxTileDrop.wav`.
- **D5** Do not repeat the folder word in the file name: `Art/Items/Star.png`, not
  `Art/Items/ItemStar.png`; `Prefabs/Hud/Hud.prefab` is fine because the
  file is the folder's root object, and a kind prefix (`Audio/Sfx/SfxTileDrop.wav`) is fine because it is the
  prefix.
- **D6** Number repeated pieces with two digits starting at `01`:
  `TileShard01.png`. A digit that is the meaning itself stays one digit:
  `ComboDigit0.png` to `ComboDigit9.png`.
- **D7** Rename incoming source files (designer exports, store assets, AI output) on
  import. Never keep names such as `Layer 30 copy 3.png`, `btn_setting.png` or
  `final_v2.png`; never keep version or date suffixes in a name.
- **D8** End script-backed assets with their role: `Config`, `Catalog`, `Defaults`,
  `Provider`, `GameFlowStep`, `GameFlowCondition`, `GameFlowPhaseScope`,
  `Presenter`, or `View` when applicable.
- **D9** Preserve official product spelling such as `TMP` and `MAX`.
- **D10** Addressables addresses are asset file names (see the Resource module
  README), so an Addressable file name must be unique in the project, and
  renaming it changes its address: update its references in the same change.
  Each owner lists its Addressable assets in `<Owner>/Editor/<Owner>AddressablesManifest.asset`;
  *Tools > Unity Architect > Sync Addressables* registers them and stops on a repeated file name.
- **D11** Third-party files keep their vendor names (fonts such as
  `NotoSans-VariableFont.ttf`, SDK assets); they live in their own folder and
  are not models for project names.

## Folder layout

- **D12** A core module uses `Runtime`, `Editor`, `Tests` and, when it wraps an SDK,
  `Providers/<Provider>`, each with the same children again; a module keeps
  its `README.md` at its root.

- **D13** Under `Assets/Game`, folders go project, then scene, then function, then asset kind:
  - **Project:** one folder per project, never shared: `Shell` for the application shell on `main`, the
    template's name on a template branch (`LevelBase`), the game's name in a game repository (`<Game>`). A
    project keeps everything it owns under its folder: fonts, art, configs, scenes, code.
  - **Scene:** inside a project folder, one folder per scene it owns or replaces (`Bootstrap`, `Splash`,
    `Persistent`, `Loading`, `Menu`, `Gameplay`), plus `Shared` for what several scenes use (fonts, common art,
    routing, base controls).
  - **Function:** inside a scene folder, one folder per function (`Board`, `Boosters`, `Hud`, `Result`,
    `Tutorial`). A small scene keeps its asset-kind folders directly.
  - **Variant:** inside a function, a variant with more than one file (its own class, config, prefab, art or
    audio) gets one folder holding all of them (`<Function>/<Variant>`), so removing it deletes that folder; see
    [Features](Features.md#folders). A variant with a single file stays in the function's `Runtime` or `Configs`.
  - **Popups:** a popup belongs to a function, never to a `Popups` folder or an `Art/Popups` split. A popup that
    serves one function lives in that function (the booster offer in `Boosters`, win and lose in `Result`); a popup
    that is a feature of its own gets its own function folder (`Settings`, `Pause`, `Shop`, `RemoveAds`,
    `DailyGift`). Put that folder in the scene that opens it, or in `Shared` when several scenes do. Popup chrome
    every popup reuses (frame, inset, close button) stays in `Shared/Art/Hud`; code several popups share stays in
    the function that owns it and the others reference it.
  - **Asset kind:** the leaves are only `Runtime`, `Editor`, `Tests`, `Design`, `Configs`, `Prefabs`, `Art`,
    `Audio`, `Scenes`, `GameFeatures`, `Documentation`, created when they get content. `Editor`,
    `Tests` and `Documentation` stay at the owner root, next to one `GameFeatures` per feature set.
- **D14** A template's tuning values a game replaces with its own (`GameplayConfig`, mode catalogs) go in
  `Configs/Settings`; its other configs (routes, scenes, catalogs, input, text) are structure. See
  [Templates](Templates.md#what-a-game-may-change).
- **D15** Split an `Art` folder that holds several purposes by gameplay purpose (inside a function folder it needs no
  split), one folder per group, never a catch-all such as `Kit`, `Sprites`, `Textures`, `Images` or `New`:
  - `Art/Background` for backgrounds and scene dressing;
  - `Art/Board` for play-field pieces (slots, tiles, containers);
  - `Art/Items` (or the genre's item name) for one sprite per item;
  - `Art/Boosters` for booster buttons and icons;
  - `Art/Hud` for in-level HUD and shared UI pieces;
  - `Art/Result` for win and lose popups;
  - `Art/Effects` for particles, flashes and shards.
  Add a new purpose folder only when none of these fits, and name it the same
  way.
- **D16** A Spine skeleton gets its own folder inside the `Art` of the function that shows it (`Art/King`), because
  spine-unity writes its `_Atlas`, `_SkeletonData` and materials next to the `.json`. The `.json` and `.atlas.txt`
  take the skeleton's PascalCase name; the atlas page `.png` files keep the names the `.atlas.txt` lists. Never copy
  the generated `.asset` and `.mat` files from another project: import the `.json`, `.atlas.txt` and pages and let
  spine-unity generate them. A UI skeleton is a `SkeletonGraphic` prefab in that function's `Prefabs`.
- **D17** Split `Audio` by use: `Audio/Music`, `Audio/Ambience`, `Audio/Sfx`.
- **D18** Split `Prefabs` by role: `Prefabs/Hud`, `Prefabs/Levels`, and the board pieces at the `Prefabs` root. Popups
  live in the folder of their function (see Popups above), never in `Prefabs/Popups`.
- **D19** Group `Configs` children by the system that reads them
  (`Configs/Boosters`); a config used alone stays at the `Configs` root.

## Asset names by kind

| Kind | Pattern | Example |
| --- | --- | --- |
| Sprite or texture | `<Prefix><Subject><Variant><State>.png` | `Art/Board/SlotLocked.png`, `Art/Hud/IconCoin.png` |
| Item sprite | `<Item>.png`, item name in English | `Art/Items/Star.png` |
| Sound effect | `Sfx<Event>.wav` | `Audio/Sfx/SfxLevelComplete.wav` |
| Ambience or music | `Ambience<Subject>Loop.wav` / `Music<Subject>.ogg` | `Audio/Music/MusicMenu.ogg` |
| Prefab | `<Purpose>.prefab` | `Prefabs/ItemTile.prefab` |
| Level prefab | `Level<Number>.prefab`, no padding | `Prefabs/Levels/Level21.prefab` |
| ScriptableObject | `<Purpose><Role>.asset` | `Configs/ItemCatalog.asset` |
| Scene | `<Purpose>.unity` | `Scenes/Gameplay.unity` |
| Material or shader | `<Purpose>.mat` / `<Purpose>.shader` | `Board.mat` |

## Names that are not file names

- **D20** Use `PascalCase` for GameObject names inside prefabs and scenes (`Lid`,
  `Bubble`, `PauseButton`), matching what the component code calls them.
- **D21** Keep runtime ids independent of file names and never derive one from the
  other: item ids are lowercase snake case (`star_gold`); a sprite rename does
  not rename the id, and an id rename needs its own level data migration.
- **D22** Remote config keys are lowercase snake case grouped by a leading topic
  (`inter_first_level`).
- **D23** Localization keys are lowercase dotted (`ui.cloud.load`), physical
  Save keys use lowercase letters, digits, `-` and `_`, and analytics events are
  lowercase snake case.

## Renaming

- **D24** Move or rename every Unity asset together with its `.meta` file so its GUID
  stays the same; references keep working without edits.
- **D25** A rename is its own commit, never mixed with a behavior change.
- **D26** After a rename batch, refresh Unity once, then check imports, compiler
  diagnostics, focused tests, `.meta` pairs, GUID uniqueness, stale paths
  in code, tests and documentation, and that the architecture manifest is current.
