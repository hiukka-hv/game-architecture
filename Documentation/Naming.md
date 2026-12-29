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
  | Effect | `Fx` | `Effects/FxSparkle.png` |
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
  *Tools > Unity Architect > Sync Addressables* registers them and stops on a repeated file name. The
  exception is an entry nobody loads by address, there only so that bundles share it: it has the label
  `manual-address` and keeps its project path ([Grouping Addressable assets](Tasks/Addressables.md)).
- **D11** Third-party files keep their vendor names (fonts such as `NotoSans-VariableFont.ttf`, SDK assets); they live
  in their own folder and are not models for project names.

## Folder layout

- **D12** A core module uses `Runtime`, `Editor`, `Tests` and, when it wraps an SDK, `Providers/<Provider>`, each with
  the same children again; a module keeps its `README.md` at its root.
- **D13** Under `Assets/Game`, a file lives in the smallest owner that holds every user of it: used by one function,
  in that function's kind folders; by several functions of one scene, in the scene's kind folders; by several
  scenes, in `Shared`. The users of an asset are the prefabs, scenes, configs and code that reference it
  (`find_references.py`). The layout:

  ```text
  Assets/Game/<Project>/
  ├── <Scene>/                  Bootstrap, Splash, Persistent, Loading, Menu, Gameplay
  │   ├── Scenes/               the scene file
  │   ├── Configs/              what the whole scene reads: its scene asset, its UINavigationCatalog
  │   ├── Runtime/              the scene's installer and scene-wide code
  │   ├── Prefabs/ Art/ Effects/ Audio/   what several functions of the scene use (root screen, background)
  │   └── <Function>/           Board, Hud, Result, Shop, Settings, DailyGift
  │       └── Runtime/ Configs/ Prefabs/ Art/ Effects/ Audio/ Events/   all of it, variants included
  ├── Shared/                   what several scenes use, laid out like a scene: Fonts/, Configs/, Art/, Effects/,
  │                             Audio/, Prefabs/ and <Function>/ (Shop, RemoveAds)
  ├── GameFeatures/             one per feature set (a template's sits in its scene's folder)
  ├── Editor/<Function>/
  ├── Tests/Editor/<Function>/  (D18)
  └── Documentation/
  ```

  - **Project:** one folder per project, never shared: `Shell` for the application shell on `main`, the template's
    name on a template branch (`LevelBase`), the game's name in a game repository (`<Game>`). A project keeps
    everything it owns under its folder (fonts, art, configs, scenes, code) and never adds a file to another
    project's folder.
  - **Asset kind:** the leaves are only `Runtime`, `Editor`, `Tests`, `Design`, `Configs`, `Prefabs`, `Art`,
    `Effects` (D38), `Audio`, `Events`, `Scenes`, `GameFeatures`, `Documentation`, created when they get content.
    `Events` holds event channel assets; their classes are code and stay in `Runtime`. A function always
    splits its files by these kinds. Inside a function they are not split further; at a scene or `Shared` they split
    by purpose: `Art` (D19), `Audio` (D21), `Prefabs` (D22).
  - **Variants:** the kinds of one function (each booster, each enemy type, each reward kind: a class or an asset
    behind one contract, H2) never get a folder of their own; their class, config, prefab, art and sound go in the function's
    kind folders next to the others (`Boosters/Runtime/HammerBooster.cs`, `Boosters/Art/IconHammer.png`). A thing
    of the game with its own behavior and its own assets (`Player`, `Enemies`, `Boosters`) is a function, not a
    variant.
  - **Popups:** a popup belongs to a function, never to a `Popups` folder at any level. A popup that serves one
    function lives in it (an offer for one function in it, win and lose in `Result`); a popup that is a feature of
    its own gets its own function folder (`Settings`, `Pause`, `Shop`, `RemoveAds`, `DailyGift`) in the scene that
    opens it, or in `Shared` when several scenes do. Popup chrome every popup reuses (frame, inset, close button)
    stays in `Shared/Art/Hud`; code several popups share stays in the function that owns it.
  - **Deciding:** name the project, then who uses the file (one function, several functions of one scene, several
    scenes), then its asset kind, then at a scene or `Shared` its purpose folder, then its name (Asset names by
    kind): `Menu/DailyGift/Prefabs/DailyGiftPopup.prefab`, `Shared/Shop/Prefabs/ShopPopup.prefab`,
    `Gameplay/Levels/Prefabs/Level21.prefab`, `Gameplay/Boosters/Art/IconHammer.png`,
    `Gameplay/Boosters/Audio/SfxHammerHit.wav`, `Menu/Prefabs/MenuScreen.prefab`,
    `Shared/Prefabs/Controls/ActionButton.prefab`.
  - **Exception:** the systems already in the Shell's `Persistent` keep the kind before the function
    (`Persistent/Runtime/<System>`, `Persistent/Prefabs/<System>`), and service configs stay in
    `Persistent/Configs/Services/<Module>` (D25): a game's files from the Shell sample sit at the same paths, so they
    are not moved. A new function of `Persistent`, in the Shell or in a game, follows the layout above, as
    `Persistent/Debug` does.
  - **Moving:** when a new user appears in another function or scene, the asset moves up to the smallest owner
    holding every user, with `asset.move`; when its last user outside one function goes, it moves back down.
- **D14** An asset used by only one function stays in that function's folder: its scripts, configs, prefabs, art,
  effects, audio and event channels. `unity_files.py` reports an image, sound, animation or material of one function
  that only another one uses; a level or a scene screen puts functions together and does not count as another one.
- **D15** Content moves to the project's `Shared` folder only when several scenes use it.
- **D16** No catch-all folders: no `Common`, `Misc`, `Managers`, `Helpers`, `Custom` or `Overrides`. A replacement
  lives under its real owner (`<Game>/Loading/Runtime`).
- **D17** No empty placeholder folders: a subfolder is added when its owner has content for it.
- **D18** Tests mirror the runtime responsibility below their test mode (`Tests/Editor/Bootstrap`); folders without
  tests are not mirrored.
- **D19** A scene's or `Shared`'s `Art` holds only art several functions use, split by purpose (inside a function it
  needs no split), one folder per group, never a catch-all such as `Kit`, `Sprites`, `Textures`, `Images`
  or `New`:
  - `Art/Background` for backgrounds and scene dressing;
  - `Art/Hud` for HUD and UI pieces several functions show.

  Effects are not art: they have a folder of their own (D38).
  Art of one function stays in it (D14): board pieces in `Board/Art`, items in the items' function,
  win and lose art in `Result/Art`. Add a new purpose folder only when none of these fits, and name it the same way.
- **D20** A Spine skeleton gets its own folder inside the `Art` of the function that shows it (`Art/Hero`),
  because spine-unity writes its `_Atlas`, `_SkeletonData` and materials next to the `.json`. The `.json` and
  `.atlas.txt` take the skeleton's PascalCase name; the atlas page `.png` files keep the names the `.atlas.txt`
  lists. Never copy the generated `.asset` and `.mat` files from another project: import the `.json`, `.atlas.txt`
  and pages and let spine-unity generate them. A UI skeleton is a `SkeletonGraphic` prefab in the `Prefabs` of the
  same function.
- **D21** A scene's or `Shared`'s `Audio` splits by use: `Audio/Music`, `Audio/Ambience`, `Audio/Sfx`; a function's
  `Audio` does not split.
- **D22** A scene's or `Shared`'s `Prefabs` splits by role (`Prefabs/Controls`, `Prefabs/Text`); a function's
  `Prefabs` does not split. Popups live in the folder of their function (D13), never in a `Popups` folder.
- **D38** An effect (a particle, trail, flash, shard burst or full-screen wash) lives in `Effects`, a kind folder next
  to `Art` and `Prefabs`: its prefab, materials, textures and shader together, so an effect is found, replaced or
  deleted in one place. The effect of one function sits in that function's `Effects`; one several functions play, or a
  texture or material several effects share, in the scene's or `Shared`'s `Effects`. A prefab that only holds an
  effect among its children (a piece with a trail) stays in `Prefabs`. A Spine skeleton stays in `Art` (D20), a sound
  in `Audio`. `unity_files.py` reports an effect found in `Art` or `Prefabs`.
- **D36** Every sprite in an `Art` or `Effects` folder under `Assets/Game` is packed by a Sprite Atlas of its
  scene or `Shared`, which lists its folder or a parent folder; packing a function folder (`Gameplay/Boosters`)
  packs every variant added later. Full-screen backgrounds (`Art/Background`) and Spine atlas pages (a folder with an `.atlas.txt`)
  stay out. `Tools/UnityArchitect.Validation/unity_files.py` reports a sprite no atlas packs.
- **D37** A function folder takes the name of what it is in the game, in PascalCase: plural for a set of variants
  (`Boosters`, `Enemies`, `Levels`), singular for one thing (`Player`, `Hud`, `Shop`). A variant's files carry the
  variant's name as their subject (D4): `HammerBooster.cs`, `HammerBooster.asset`, `IconHammer.png`,
  `SfxHammerHit.wav`, so a search for the name finds all of them. Never a role word that says nothing about the
  game (`Base`, `Core`, `Common`, `Logic`, `Data`, `Parts`, D16).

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
  pairs, GUID uniqueness, and stale paths in code, tests and documentation.
