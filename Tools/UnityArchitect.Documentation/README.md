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

