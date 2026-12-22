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
  | Lines of 121 to 140, files of 501 to 800 lines, methods over 60 lines or nested over 4 levels, module READMEs not in the shape of `Documentation/ModuleReadme.md` | Counted as warnings |

  The method and nesting counts follow braces, so they are close, not exact. After fixing a part, run
  `python -B Tools/UnityArchitect.Validation/source_rules.py --update-baseline`: it rewrites the baseline and
  refuses when that would add a defect, so the baseline only shrinks. A repository without a baseline (a new
  template or game) creates its first one with the same command. Each repository keeps its own baseline; on a merge
  from `main`, keep the receiving branch's file and run the command again.
- The Python test suites of `Tools/UnityArchitect.Automation`, `Packaging`,
  `PublicApi` (its tests build the .NET 9 tool, so the .NET 9 SDK is required for
  that suite), `Templates` and `Validation`.

It does not compile C#, run Unity tests, check PublicApi snapshot drift
(`dotnet run --project Tools/UnityArchitect.PublicApi -- --check`), verify real
provider or device behavior, or review design. Those need their own evidence.

`.github/workflows/checks.yml` runs this command and the
[template checks](../UnityArchitect.Templates/README.md) on GitHub. Make a job a
required check only after a real run of it has passed.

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
