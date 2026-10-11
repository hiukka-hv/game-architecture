# Source checks

Run from a clean checkout with Python 3.12 or newer:

```sh
python -B Tools/UnityArchitect.Validation/check_source.py
```

The same command runs in `.github/workflows/source-checks.yml` on pull requests
and manual workflow dispatch. It needs no Unity installation, Library directory,
license, third-party Python dependency, or credential. Failures return nonzero;
individual checks continue so the report contains all observed failures.

The gate checks:

- Project layout and the architecture profile; source declarations for assemblies
  named `UnityArchitect.*`, resolved GUID references, owned named references,
  complete profile coverage, and dependency order. External named references
  require Unity/package resolution and are not established by this source gate.
- Missing metadata for files and folders in project-owned asset roots, using the
  authoring validator's ownership policy (`Assets/Game`, `Assets/UnityArchitect`).
  All metadata under Assets is included for valid GUIDs, orphan detection and
  collisions, including vendor metadata. Hidden files are excluded. Embedded
  package asset metadata is not covered by this Assets metadata check.
- Documentation source/output fingerprint drift without requiring a Unity
  Library. A changed input or manually changed generated page requires a fresh
  export; full evidence-dependent `--check` remains a separate local gate.
- The package catalog, governance, and the Python architecture, automation,
  packaging, documentation and validation suites.

Assembly parsing and graph rules belong to `architecture_doctor.py`. Both this
command and Doctor use that owner. Doctor still requires a fresh compiled
manifest; passing source checks neither generates one nor bypasses that gate.
The metadata implementation remains owned by `validate_authoring.py`.

This does not compile C#, run Unity tests, run the .NET 9 PublicApi scanner,
verify real provider/device behavior, or establish API completeness and absence
of hardcoded product policy. Those need their own focused evidence and review.
The new tests inject failures only in temporary fixtures.

A successful local run does not prove a hosted Actions run or required-check
configuration. After the workflow is committed and pushed, verify a real pull
request run before selecting its `Source checks` job in GitHub repository rules.
No path filters are used, so a required check is not skipped by path selection.
Official actions are pinned to full commit SHAs; verify upstream tag provenance
and review changes when updating them. The workflow has read-only contents
permission and does not persist checkout credentials.
