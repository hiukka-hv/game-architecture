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
- The Python test suites of `Tools/UnityArchitect.Automation`, `Packaging`,
  `PublicApi` (its tests build the .NET 9 tool, so the .NET 9 SDK is required for
  that suite), `Templates` and `Validation`.

It does not compile C#, run Unity tests, check PublicApi snapshot drift
(`dotnet run --project Tools/UnityArchitect.PublicApi -- --check`), verify real
provider or device behavior, or review design. Those need their own evidence.

`.github/workflows/checks.yml` runs this command and the
[template checks](../UnityArchitect.Templates/README.md) on GitHub. Make a job a
required check only after a real run of it has passed.
