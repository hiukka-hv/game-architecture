# Source checks

Run from a clean checkout with Python 3 (tested with Python 3.12.10):

```sh
python -B Tools/UnityArchitect.Validation/check_source.py
```

The command needs no Unity installation, Library directory, license, third-party
Python dependency, or credential. It runs every check even when an earlier one
fails, prints the combined result as JSON, and returns nonzero if anything failed.

It runs:

- The package catalog validation (`Tools/UnityArchitect.Packaging/validate_package_catalog.py`):
  package definitions, source directories, internal dependency versions and cycles.
- The code and documentation rules (`source_rules.py`), against `source-rules-baseline.json`:

  | Rule | Result |
  | --- | --- |
  | A C# line over 140 characters (a long string literal excepted), a file over 800 lines | Fails when new or more than the baseline |
  | A broken relative link or anchor in `AGENTS.md`, `Documentation`, `Assets` or `Tools` Markdown | Fails when not in the baseline |
  | A module, or a Shell part with a README, whose folder is not cited in `Documentation/Capabilities.md` (short `Modules/X` or full `Assets/...` path) | Fails (no baseline) |
  | `new GameObject` or `AddComponent` (C8) or `Resources.Load` (C7) in `Assets/Game` code outside `Editor` and `Tests` | Fails when new or more than the baseline |
  | A comment, `//` or `///`, outside a method of a type that is no interface, abstract class or class with virtual members, and a comment of several lines inside any method (B4, `comment_rules.py`) | Fails when new or more than the baseline |
  | A partial file named after a job, such as `Mode.Payment.cs` (H1); generated files excepted | Fails when new |
  | Lines of 121 to 140, files of 501 to 800 lines, methods over 60 lines or nested over 4 levels, module READMEs not in the shape of `Documentation/ModuleReadme.md` | Counted as warnings |
  | A class over 500 lines with all its partial files (H7), a class holding more than 7 services in `_` fields (H7), an `Assets/Game` interface with one implementation (B2), a serialized `string` field named `...Id`, `...Key`, `...Route` or `...Address` with no picker attribute (E1) | Counted as warnings; `--details` lists the classes and interfaces |
  | Lines of a component, view or presenter in `Assets/Game` that hold a time, size or offset as a number, or a text format, instead of a field (H11, K16, `fixed_values.py`) | Counted as a warning by file; `--details` lists them |
  | A game class named for a neighbor function, such as `BoardPots` in `Board` while `Pots` exists (H5) | Counted as a warning; `--details` lists the files |

  The method and nesting counts follow braces, so they are close, not exact. The design warnings match text: a
  class is keyed by the type named like its file (or the file's first type), a service is any `_` field that is not
  a value, a collection or a task, and an id field named like an id may hold an id the asset defines itself, which
  E1 allows. They point at what to look at, not at defects. Not checked by any tool: whether
  a class does one job (H1), whether a config holds only its reader's values (D23), and whether a one-line comment in
  a method says something the code cannot (B4); those are read by hand and reported so. The `switch` on a variant's kind (H2) is not checked: the
  text does not tell it from an event dispatch. After fixing a part, run
  `python -B Tools/UnityArchitect.Validation/source_rules.py --update-baseline`: it rewrites the baseline and
  refuses when that would add a defect, so the baseline only shrinks. A repository without a baseline (a new
  template or game) creates its first one with the same command. Each repository keeps its own baseline; on a merge
  from `main`, keep the receiving branch's file and run the command again.
- The Unity files check (`unity_files.py`): under `Assets`, a file or folder without its `.meta`, a `.meta` without
  its asset, and a GUID in two `.meta` files fail (B6, C18, D33, D35). Names Unity hides (starting with `.`, ending
  with `~` or `.tmp`) are skipped, and so is the inside of a folder Unity imports as one asset (its `.meta` has no
  `folderAsset: yes`, such as an `.androidlib`). A sprite (`textureType: 8`) in an `Art` or `Effects` folder under
  `Assets/Game` that no `.spriteatlas` or `.spriteatlasv2` packs, by its own GUID or a parent folder's, is listed in
  `unpackedSprite` (D36); `Art/Background` and Spine pages (a folder with an `.atlas.txt`) are skipped.
  `asset_places.py` adds two lists: `effectOutsideEffects`, an effect in `Art` or `Prefabs` (a prefab whose root plays
  particles, an `Fx` name, or an image or material only effects use; D38), and `misplacedAsset`, an image, sound,
  animation, material or shader whose only users are in another function or scene (D13, D14); `Art/Background` is left
  out (D19). It follows GUID references: a sound played by its address has none and is not checked. `asset_names.py`
  adds `misnamedAsset`, a sound without `Sfx`, `Music`, `Ambience` or `Voice`, or an image in `Art/Hud` without `Icon`
  or `Ui` (D2; other art is read by hand), and `misplacedFolder`, a kind folder directly in the project or inside
  another kind, a `Popups` folder, or a kind folder of a scene split by a function that has its own folder there (D13;
  the scene `Persistent` is left out of the last one). `asset_links.py` adds `brokenReference`, a game asset that
  points at a GUID neither `Assets` nor a package holds. `asset_proportions.py` adds `stretchedArt`, a picture whose
  size and scale saved in a prefab are more than 3% off the proportions of its file (K9); art that is 9-sliced, tiled
  or anchored to stretch is left out, and a size set at run time or by a Variant is not seen. The `brokenReference`
  list needs `Library/PackageCache`, which Unity writes: without it, as on GitHub, the result names it in
  `notChecked`. These seven lists may have a baseline, `unity-files-baseline.json`, which `unity_files.py
  --update-baseline` writes and only shrinks.
- The Python test suites of `Tools/UnityArchitect.Automation`, `Packaging`,
  `PublicApi` (its tests build the .NET 9 tool, so the .NET 9 SDK is required for
  that suite), `Templates` and `Validation`.

It does not compile C#, run Unity tests, check PublicApi snapshot drift
(`dotnet run --project Tools/UnityArchitect.PublicApi -- --check`), verify real
provider or device behavior, or review design. Those need their own evidence.

`.github/workflows/checks.yml` runs this command and the
[template checks](../UnityArchitect.Templates/README.md) on GitHub. Make a job a
required check only after a real run of it has passed.

## Game names in the core or a template

```sh
python -B Tools/UnityArchitect.Validation/game_names.py --game ../<game>
```

Lists the tracked files and lines that name a game (A2). The names are the project folders under `Assets/Game` of
each `--game` repository, in any case, with the words together or apart. Run it before a release; `check_source.py`
does not, because it needs the game checked out. A game's own terms, such as a mechanic, are not found: read for them.

## Unity tests

```sh
python -B Tools/UnityArchitect.Validation/run_unity_tests.py                 # quick: skips the Integration category
python -B Tools/UnityArchitect.Validation/run_unity_tests.py --profile full  # everything except LiveSandbox
python -B Tools/UnityArchitect.Validation/run_unity_tests.py --assembly UnityArchitect.Game.Tests
python -B Tools/UnityArchitect.Validation/run_unity_tests.py --filter ContentLoadingRulesTests
```

It needs the Editor version in `ProjectSettings/ProjectVersion.txt` under the Unity Hub folder and the project closed
in Unity. Results and the Unity log go to `Build/UnityArchitect/TestRuns`, and it prints a JSON summary with the
failed tests. Run **full** before merging into `main`.

The `Integration` category marks Play Mode tests that boot the whole application (10 to 30 seconds each). Mark a
new test class that does the same with `[Category("Integration")]`. A full run also dirties font atlases under
`Assets/Game/Shell/Shared/Fonts`; discard those changes.
