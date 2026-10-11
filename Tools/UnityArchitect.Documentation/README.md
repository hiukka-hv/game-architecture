# Unity Architect Documentation Exporter

This deterministic tool exports the verified Unity Architect documentation
workspace from repository-owned evidence. It does not infer behavioral proof
from API presence or compiled-reference candidates.

## Inputs

- `Library/UnityArchitect/Architecture/manifest.json`
- `.agents/unity-architecture.json`
- `.agents/knowledge/foundation-public-api-inventory.json`
- `.agents/knowledge/foundation-public-api-evidence-candidates.json`
- `.agents/knowledge/module-public-api-coverage-ledger.md`
- module and tool READMEs, package specifications, and project-authored source

The architecture manifest must be fresh before export. Regenerate the public
API inventory and evidence-candidate map after the Unity import boundary.

## Export

```powershell
python Tools/UnityArchitect.Documentation/export_documentation.py `
  --project-root .
```

## Drift check

```powershell
python Tools/UnityArchitect.Documentation/export_documentation.py `
  --project-root . --check
```

`--check` compares every expected file byte-for-byte and validates metadata,
relative links, module-owner coverage, assembly coverage, and exact public API
identifier coverage.

## Tests

```powershell
python -m unittest discover `
  -s Tools/UnityArchitect.Documentation/tests `
  -p "test_*.py" -v
```


## Source-only CI gate

`python Tools/UnityArchitect.Documentation/export_documentation.py --check-inputs`
compares authored input and generated Markdown hashes with `Documentation/UnityArchitect/source-inputs.json`.
The regular source-check command and PR workflow run this gate without Unity or
`Library`. Added, removed or edited inputs fail until documentation is regenerated.
This detects input drift; it does not prove compilation or reproduce the full
export. Full `--check` still requires fresh Unity manifest and reconciled API
snapshots. Do not hand-edit the source stamp to bypass regeneration.

Regeneration order: finish source edits, use the owning Unity Editor to export a
fresh architecture manifest, run the PublicApi generator, run this exporter, then
run full `--check`. The exporter writes the source stamp only after document
validation succeeds. Module READMEs remain canonical operational guides; generated
API pages preserve evidence limits and do not assign behavioral verification.
