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

The architecture manifest must pass the exporter's existing evidence checks.
Reuse usable evidence when only prose changes; do not refresh Unity solely to
edit a guide. When technical inputs change, reconcile the affected manifest and
API evidence and regenerate it through its owning tools as needed. The checks
are bounded (including C# timestamps and API-map consistency), not proof of all
runtime behavior or every possible source/configuration freshness condition.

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
`Library`. Schema 2 separates provenance into four input groups and an output
fingerprint. Added, removed or edited tracked inputs still fail the gate; the
group changes the recovery guidance, never whether drift is accepted.

| Changed group | Next action |
| --- | --- |
| Documentation: authored Markdown, including AGENTS and architecture | Review the prose and export with usable evidence |
| Technical: assets, assemblies, configuration and package definitions | Reconcile affected technical evidence, then export |
| Evidence: API inventory, candidates and coverage ledger | Reconcile consistency and rerun the validated exporter |
| Tooling: tracked tool Python/C# sources | Run affected tests and rerun the validated exporter |
| Generated pages | Restore or regenerate; do not approve manual edits by restamping |

Multiple changed groups produce multiple diagnostics. Markdown classification
does not mean the prose is semantically harmless, nor does an unchanged stamp
prove compilation or runtime correctness. The coverage ledger is evidence, not
ordinary prose. Unknown tracked input types remain technical. This change keeps
the existing discovery roots/extensions; it does not claim whole-repository coverage.

Missing, legacy or unknown-schema stamps fail and require a validated export.
There is no stamp-only update or skip-evidence mode. Full `--check` still loads
evidence, rebuilds expected pages and checks exact content, links and API coverage.
Do not hand-edit the source stamp to bypass regeneration.

Regeneration order: finish edits, reconcile affected evidence, run this exporter,
then run full `--check`. If technical evidence needs rebuilding, use the owning
Unity manifest export and PublicApi generator before documentation export under
their normal permissions. Otherwise reuse the existing evidence. The exporter
writes only changed pages and writes the source stamp after document validation;
it never refreshes Unity itself. Module READMEs remain canonical operational
guides; generated API pages do not assign behavioral verification.
