# Naming

These rules bind every new or renamed folder, asset and config the repository owns, and where it is placed: the core
(`Assets/UnityArchitect`), the shell (`Assets/Game`), every `template/*` branch and every game project built from
them. An existing name or place that breaks them is changed when its content is replaced or reworked, as its own
change (see [Renaming](#renaming)); it is never copied as a pattern for new files.

## Common rules

- **D1** Use `PascalCase` with no spaces for project-owned technical folders and asset filenames. Letters and digits
  only: no spaces, `_`, `-`, `.` or `()` in the base name, and no lowercase first letter.
- **D2** Audio and UI art start with their kind prefix (table below), so a name read alone, in code, a picker or an
  Addressables address, says what the asset is. An image and a sound of one subject then never share an address:
  Sync Addressables takes the file name without its extension as the address and stops on a repeat.

  | Kind | Prefix | Example |
  | --- | --- | --- |
  | Sound effect | `Sfx` | `Audio/Sfx/SfxButtonTap.wav` |
  | Music | `Music` | `Audio/Music/MusicMenu.ogg` |
  | Ambience loop | `Ambience` | `Audio/Ambience/AmbienceMenuLoop.wav` |
  | Voice | `Voice` | `Audio/Voice/VoiceWelcome.wav` |
  | Background | `Background` | `Art/Background/BackgroundMenu.png` |
  | Icon | `Icon` | `Art/Hud/IconCoin.png` |
  | UI frame, button, panel | `Ui` | `Art/Hud/UiButtonGreen.png` |
  | Effect | `Fx` | `Art/Effects/FxSparkle.png` |
  | Gameplay sprite (board piece, item, character) | none | `Art/Board/Slot.png`, `Art/Items/Star.png` |

- **D3** Any other type prefix is not used: no `SO_`, `PF_`, `MAT_`, `SCN_`, `SPR_`, `TEX_`, `SFX_`, `sfx_`, `btn_`,
  `icon_` or `fx_`.
- **D4** After the prefix, name by what the asset is in the game, subject first, then an optional variant, then an
  optional state: `Slot.png`, `SlotLocked.png`, `PieceRoundLarge.png`, `UiButtonGreen.png`, `SfxPieceDrop.wav`.
- **D5** Do not repeat the folder word in the file name: `Art/Items/Star.png`, not `Art/Items/ItemStar.png`;
  `Prefabs/Hud/Hud.prefab` is fine because the file is the folder's root object, and a kind prefix
  (`Audio/Sfx/SfxPieceDrop.wav`) is fine because it is the prefix.
- **D6** Number repeated pieces with two digits starting at `01`: `PieceShard01.png`. A digit that is the meaning
  itself stays one digit: `ComboDigit0.png` to `ComboDigit9.png`.
- **D7** Rename incoming source files (designer exports, store assets, AI output) on import. Never keep names such as
  `Layer 30 copy 3.png`, `btn_setting.png` or `final_v2.png`; never keep version or date suffixes in a name.
- **D8** End script-backed assets with their role: `Config`, `Catalog`, `Defaults`, `Provider`, `GameFlowStep`,
  `GameFlowCondition`, `GameFlowPhaseScope`, `Presenter`, or `View` when applicable.
- **D9** Preserve official product spelling such as `TMP` and `MAX`.
- **D10** Addressables addresses are asset file names (see the Resource module README), so an Addressable file name
  must be unique in the project, and renaming it changes its address: update its references in the same change.
  Each owner lists its Addressable assets in `<Owner>/Editor/<Owner>AddressablesManifest.asset`;
  *Tools > Unity Architect > Sync Addressables* registers them and stops on a repeated file name.
- **D11** Third-party files keep their vendor names (fonts such as `NotoSans-VariableFont.ttf`, SDK assets); they live
  in their own folder and are not models for project names.

## Folder layout

- **D12** A core module uses `Runtime`, `Editor`, `Tests` and, when it wraps an SDK, `Providers/<Provider>`, each with
  the same children again; a module keeps its `README.md` at its root.
- **D13** Under `Assets/Game`, a file lives in the smallest owner that holds every user of it: used by one function,
  in that function; by several functions of one scene, in the scene's asset-kind folders; by several scenes, in
  `Shared`. The layout:

  ```text
  Assets/Game/<Project>/
  ├── <Scene>/                  Bootstrap, Splash, Persistent, Loading, Menu, Gameplay
  │   ├── Scenes/               the scene file
  │   ├── Configs/              what the whole scene reads: its scene asset, its UINavigationCatalog
  │   ├── Runtime/              the scene's installer and scene-wide code
  │   ├── Prefabs/ Art/ Audio/  what several functions of the scene use (its root screen, its background)
  │   └── <Function>/           Board, Hud, Result, Shop, Settings, DailyGift
  │       ├── Runtime/          with Runtime/<Part>/ for a part of several files (Features)
  │       ├── Configs/ Prefabs/ Art/ Audio/
  │       └── <Variant>/        a variant with more than one file (Features)
  ├── Shared/                   what several scenes use, laid out like a scene: Fonts/, Configs/, Art/, Audio/,
  │                             Prefabs/ and <Function>/ (Shop, RemoveAds)
  ├── GameFeatures/             one per feature set
  ├── Editor/<Function>/
  ├── Tests/Editor/<Function>/  (D18)
  └── Documentation/
  ```

  - **Project:** one folder per project, never shared: `Shell` for the application shell on `main`, the template's
    name on a template branch (`LevelBase`), the game's name in a game repository (`<Game>`). A project keeps
    everything it owns under its folder (fonts, art, configs, scenes, code) and never adds a file to another
    project's folder.
  - **Asset kind:** the leaves are only `Runtime`, `Editor`, `Tests`, `Design`, `Configs`, `Prefabs`, `Art`,
    `Audio`, `Scenes`, `GameFeatures`, `Documentation`, created when they get content. Inside a function they are
    not split further; at a scene or `Shared` they split by purpose: `Art` (D19), `Audio` (D21), `Prefabs` (D22).
  - **Popups:** a popup belongs to a function, never to a `Popups` folder at any level. A popup that serves one
    function lives in it (an offer for one function in it, win and lose in `Result`); a popup that is a feature of
    its own gets its own function folder (`Settings`, `Pause`, `Shop`, `RemoveAds`, `DailyGift`) in the scene that
    opens it, or in `Shared` when several scenes do. Popup chrome every popup reuses (frame, inset, close button)
    stays in `Shared/Art/Hud`; code several popups share stays in the function that owns it.
  - **Deciding:** name the project, then who uses the file (one function, several functions of one scene, several
    scenes), then its asset kind, then at a scene or `Shared` its purpose folder, then its name (Asset names by
    kind): `Menu/DailyGift/Prefabs/DailyGiftPopup.prefab`, `Shared/Shop/Prefabs/ShopPopup.prefab`,
    `Gameplay/Levels/Prefabs/Level21.prefab`, `Gameplay/Boosters/Art/IconHammer.png`,
    `Menu/Prefabs/MenuScreen.prefab`, `Shared/Prefabs/Controls/ActionButton.prefab`.
- **D14** An asset used by only one function stays in that function's folder: its scripts, configs, prefabs, art,
  audio and scenes.
- **D15** Content moves to the project's `Shared` folder only when several scenes use it.
- **D16** No catch-all folders: no `Common`, `Misc`, `Managers`, `Helpers`, `Custom` or `Overrides`. A replacement
  lives under its real owner (`<Game>/Loading/Runtime`).
- **D17** No empty placeholder folders: a subfolder is added when its owner has content for it.
- **D18** Tests mirror the runtime responsibility below their test mode (`Tests/Editor/Bootstrap`); folders without
  tests are not mirrored.
- **D19** Split an `Art` folder that holds several purposes by gameplay purpose (inside a function folder it needs no
  split), one folder per group, never a catch-all such as `Kit`, `Sprites`, `Textures`, `Images` or `New`:
  - `Art/Background` for backgrounds and scene dressing;
  - `Art/Board` for play-field pieces (slots, pieces, containers);
  - `Art/Items` (or the genre's item name) for one sprite per item;
  - `Art/Hud` for in-level HUD and shared UI pieces;
  - `Art/Result` for win and lose popups;
  - `Art/Effects` for particles, flashes and shards.
  A function's own art stays in its function folder (D14). Add a new purpose folder only when none of these fits,
  and name it the same way.
- **D20** A Spine skeleton gets its own folder inside the `Art` of the function that shows it (`Art/Hero`), because
  spine-unity writes its `_Atlas`, `_SkeletonData` and materials next to the `.json`. The `.json` and `.atlas.txt`
  take the skeleton's PascalCase name; the atlas page `.png` files keep the names the `.atlas.txt` lists. Never copy
  the generated `.asset` and `.mat` files from another project: import the `.json`, `.atlas.txt` and pages and let
  spine-unity generate them. A UI skeleton is a `SkeletonGraphic` prefab in that function's `Prefabs`.
- **D21** Split `Audio` by use: `Audio/Music`, `Audio/Ambience`, `Audio/Sfx`.
- **D22** A scene's or `Shared`'s `Prefabs` splits by role (`Prefabs/Controls`, `Prefabs/Text`); a function's
  `Prefabs` does not split. Popups live in the folder of their function (D13), never in a `Popups` folder.

## Configs

- **D23** A config holds the values of the part that reads them and lives in the `Configs` folder of that scene or
  function, in its own project folder. A value only another part reads moves to that part's config.
- **D24** Configs several scenes read stay in `Shell/Shared/Configs`: `GameRuntimeConfig`, the scene catalog, the
  transition, and the application flow under `Configs/Flow` with `Conditions`, `Scopes` and `Steps`.
- **D25** Project service configuration stays under `Shell/Persistent/Configs/Services/<Module>`, even when a module
  has one asset. A game edits these values in place, so the paths are part of the adoption contract.
- **D26** Editor-only configuration stays under the owning `Editor` folder, never in a runtime configuration folder.
- **D27** A template's tuning values a game replaces with its own (`GameplayConfig`, mode catalogs) go in
  `Configs/Settings`; its other configs (routes, scenes, catalogs, input, text) are structure. See
  [Templates](Templates.md#what-a-game-may-change).
- **D28** Group `Configs` children by the system that reads them (`Configs/Rewards`); a config used alone stays at the
  `Configs` root.

## Asset names by kind

| Kind | Pattern | Example |
| --- | --- | --- |
| Sprite or texture | `<Prefix><Subject><Variant><State>.png` | `Art/Board/SlotLocked.png`, `Art/Hud/IconCoin.png` |
| Item sprite | `<Item>.png`, item name in English | `Art/Items/Star.png` |
| Sound effect | `Sfx<Event>.wav` | `Audio/Sfx/SfxLevelComplete.wav` |
| Ambience or music | `Ambience<Subject>Loop.wav` / `Music<Subject>.ogg` | `Audio/Music/MusicMenu.ogg` |
| Prefab | `<Purpose>.prefab` | `Prefabs/ItemPiece.prefab` |
| Level prefab | `Level<Number>.prefab`, no padding | `Levels/Prefabs/Level21.prefab` |
| ScriptableObject | `<Purpose><Role>.asset` | `Configs/ItemCatalog.asset` |
| Scene | `<Purpose>.unity` | `Scenes/Gameplay.unity` |
| Material or shader | `<Purpose>.mat` / `<Purpose>.shader` | `Board.mat` |

## Names that are not file names

- **D29** Use `PascalCase` for GameObject names inside prefabs and scenes (`Header`, `Badge`, `PauseButton`), matching
  what the component code calls them.
- **D30** Keep runtime ids independent of file names and never derive one from the other: item ids are lowercase
  snake case (`star_gold`); a sprite rename does not rename the id, and an id rename needs its own level data
  migration.
- **D31** Remote config keys are lowercase snake case grouped by a leading topic (`inter_first_level`).
- **D32** Localization keys are lowercase dotted (`ui.cloud.load`), physical Save keys use lowercase letters, digits,
  `-` and `_`, and analytics events are lowercase snake case.

## Renaming

- **D33** Move or rename every Unity asset together with its `.meta` file so its GUID stays the same; references keep
  working without edits.
- **D34** A rename is its own commit, never mixed with a behavior change.
- **D35** After a rename batch, refresh Unity once, then check imports, compiler diagnostics, focused tests, `.meta`
  pairs, GUID uniqueness, stale paths in code, tests and documentation, and that the architecture manifest is
  current.
