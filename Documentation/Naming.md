# Naming

These rules bind every new or renamed folder and asset the repository owns: the
core (`Assets/UnityArchitect`), the shell (`Assets/Game`), every `template/*`
branch and every game project built from them. An existing name that breaks them is renamed when its content is
replaced or reworked, as its own change (see [Renaming](#renaming)); it
is never copied as a pattern for new files.

## Common rules

- Use `PascalCase` with no spaces for project-owned technical folders and asset
  filenames. Letters and digits only: no spaces, `_`, `-`, `.` or `()` in the
  base name, and no lowercase first letter.
- Do not use asset-type prefixes such as `SO_`, `PF_`, `MAT_`, `SCN_`, `SPR_`,
  `TEX_`, `SFX_`, `sfx_`, `btn_`, `icon_` or `fx_`. The folder and the file
  extension already say what the asset is.
- Name by what the asset is in the game, subject first, then an optional
  variant, then an optional state: `Grill.png`, `GrillOff.png`,
  `PlateRoundLarge.png`, `ButtonGreen.png`, `PotSplash.wav`.
- Do not repeat the folder word in the file name: `Art/Food/Salmon.png`, not
  `Art/Food/FoodSalmon.png`; `Prefabs/Hud/Hud.prefab` is fine because the
  file is the folder's root object.
- Number repeated pieces with two digits starting at `01`:
  `PlateShard01.png`. A digit that is the meaning itself stays one digit:
  `ComboDigit0.png` to `ComboDigit9.png`.
- Rename incoming source files (designer exports, store assets, AI output) on
  import. Never keep names such as `Layer 30 copy 3.png`, `btn_setting.png` or
  `final_v2.png`; never keep version or date suffixes in a name.
- End script-backed assets with their role: `Config`, `Catalog`, `Defaults`,
  `Provider`, `GameFlowStep`, `GameFlowCondition`, `GameFlowPhaseScope`,
  `Presenter`, or `View` when applicable.
- Preserve official product spelling such as `TMP` and `MAX`.
- Addressables addresses are asset file names (see the Resource module
  README), so an Addressable file name must be unique in the project, and
  renaming it changes its address: update its references in the same change.
- Third-party files keep their vendor names (fonts such as
  `NotoSans-VariableFont.ttf`, SDK assets); they live in their own folder and
  are not models for project names.

## Folder layout

- A core module uses `Runtime`, `Editor`, `Tests` and, when it wraps an SDK,
  `Providers/<Provider>`, each with the same children again; a module keeps
  its `README.md` at its root.

- A game feature (`Assets/Game/Features/<Feature>`) uses only these top-level folders, created when they get content:
  `Runtime`, `Editor`, `Tests`, `Design`, `Configs`, `Prefabs`, `Art`,
  `Audio`, `Scenes`, `Resources/GameFeatures`, `Documentation`.
- Split `Art` by gameplay purpose, one folder per group, never a catch-all
  such as `Kit`, `Sprites`, `Textures`, `Images` or `New`:
  - `Art/Background` for backgrounds and table or scene dressing;
  - `Art/Board` for play-field pieces (grills, pots, plates, tray slots);
  - `Art/Food` (or the genre's item name) for one sprite per item;
  - `Art/Boosters` for booster buttons and icons;
  - `Art/Hud` for in-level HUD and shared UI pieces;
  - `Art/Result` for win and lose popups;
  - `Art/Effects` for particles, flashes and shards.
  Add a new purpose folder only when none of these fits, and name it the same
  way.
- Split `Audio` by use: `Audio/Music`, `Audio/Ambience`, `Audio/Sfx`.
- Split `Prefabs` by role: `Prefabs/Hud`, `Prefabs/Popups`, `Prefabs/Levels`,
  and the board pieces at the `Prefabs` root.
- Group `Configs` children by the system that reads them
  (`Configs/Boosters`); a config used alone stays at the `Configs` root.

## Asset names by kind

| Kind | Pattern | Example |
| --- | --- | --- |
| Sprite or texture | `<Subject><Variant><State>.png` | `Art/Board/GrillOff.png` |
| Item sprite | `<Item>.png`, item name in English | `Art/Food/BeefBelly.png` |
| Sound effect | `<Event>.wav` | `Audio/Sfx/OrderComplete.wav` |
| Loop or music | `<Subject>Loop.wav` / `<Subject>.ogg` | `Audio/Ambience/GrillLoop.wav` |
| Prefab | `<Purpose>.prefab` | `Prefabs/FoodPlate.prefab` |
| Level prefab | `Level<Number>.prefab`, no padding | `Prefabs/Levels/Level21.prefab` |
| ScriptableObject | `<Purpose><Role>.asset` | `Configs/FoodCatalog.asset` |
| Scene | `<Purpose>.unity` | `Scenes/Gameplay.unity` |
| Material or shader | `<Purpose>.mat` / `<Purpose>.shader` | `Board.mat` |

## Names that are not file names

- Use `PascalCase` for GameObject names inside prefabs and scenes (`Lid`,
  `Bubble`, `PauseButton`), matching what the component code calls them.
- Keep runtime ids independent of file names and never derive one from the
  other: item ids are lowercase snake case (`beef_belly`); a sprite rename does
  not rename the id, and an id rename needs its own level data migration.
- Remote config keys are lowercase snake case grouped by a leading topic
  (`inter_first_level`).
- Localization keys are lowercase dotted (`ui.cloud.load`), physical
  Save keys use lowercase letters, digits, `-` and `_`, and analytics events are
  lowercase snake case.

## Renaming

- Move or rename every Unity asset together with its `.meta` file so its GUID
  stays the same; references keep working without edits.
- A rename is its own commit, never mixed with a behavior change.
- After a rename batch, refresh Unity once, then check imports, compiler
  diagnostics, focused tests, `.meta` pairs, GUID uniqueness and stale paths
  in code, tests and documentation.
