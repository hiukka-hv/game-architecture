# Unity Architect Public API Inventory

This deterministic local tool inventories the project-authored public surface
used by the Foundation verification campaigns. It records public members and
intentional protected extension points by assembly, fully qualified declaring
type, stable signature, owner, campaign, source identity, and SHA-256 surface
fingerprint.

The inventory is not behavioral evidence. The companion evidence-candidate map
uses compiled metadata to identify exact test and Game-consumer references, but
those references remain navigation candidates. Evidence classes, owning
contracts, not-applicable decisions, and verified paths remain curated in the
module public API coverage ledger.

## Generate

```powershell
dotnet run --project Tools/UnityArchitect.PublicApi -- `
  --project-root . `
  --scope Tools/UnityArchitect.PublicApi/PublicApiInventoryScope.json `
  --output .agents/knowledge/foundation-public-api-inventory.json `
  --evidence-output .agents/knowledge/foundation-public-api-evidence-candidates.json
```

The tool reads imported assemblies from `Library/ScriptAssemblies`. An optional
assembly disabled by an explicit asmdef define constraint uses a Roslyn source
declaration fallback and remains visibly classified as `source-fallback`.
Missing required assemblies fail closed.

The evidence map discovers compiled Unity test assemblies and the Game-owned
consumer assemblies in the same approved scope. It matches declaring assembly,
fully qualified type, member name, generic arity, and parameter types. Property
and event references resolve through their accessor methods. Missing or stale
evidence assemblies, passive-member review, optional source fallback, and
provider boundaries stay explicit. The tool never assigns a semantic
`verified` or `not-applicable` decision.

To regenerate only the evidence map while requiring the existing inventory to
be current, use:

```powershell
dotnet run --project Tools/UnityArchitect.PublicApi -- --evidence-only
```

The architecture manifest must be newer than every selected source file. This
prevents an inventory from being generated against known stale Unity import
state without controlling the Unity Editor.

## Check Drift

```powershell
dotnet run --project Tools/UnityArchitect.PublicApi -- --check
```

Exit code `0` means both committed snapshots match their current inventory,
source, evidence-source, and candidate-map fingerprints. Exit code `3` means
either snapshot is missing or stale. Input, scope, manifest, ambiguous member
identity, or required-assembly failures return exit code `2`.

## Tests

```powershell
python -m unittest discover `
  -s Tools/UnityArchitect.PublicApi/tests `
  -p "test_*.py" -v
```
