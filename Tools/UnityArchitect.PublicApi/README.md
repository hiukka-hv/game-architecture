# Unity Architect Public API Inventory

The tool targets .NET 9 and uses a pinned Roslyn package. Building requires a
compatible .NET SDK and NuGet package restore; it does not require a repository-
wide SDK selection. A .NET 9 runtime is needed to run the tool.

The previous `.agents` inventory, evidence map and coverage ledger were removed.
Building the tool or passing its tests does not restore that evidence. Default
snapshots are generated under the ignored `Build/UnityArchitect/PublicApi/`
directory. Choose explicit output paths when persistent snapshots are needed.

This deterministic local tool inventories the project-authored public surface
used by the Foundation verification campaigns. It records public members and
intentional protected extension points by assembly, fully qualified declaring
type, stable signature, owner, campaign, source identity, and SHA-256 surface
fingerprint.

The inventory is not behavioral evidence. The companion evidence-candidate map
uses compiled metadata to identify exact test and Game-consumer references, but
those references remain navigation candidates. Evidence classes, owning
contracts, not-applicable decisions, and verified paths require separate review.

## Generate

```powershell
dotnet run --project Tools/UnityArchitect.PublicApi -- `
  --project-root . `
  --scope Tools/UnityArchitect.PublicApi/PublicApiInventoryScope.json
```

The tool reads imported assemblies from `Library/ScriptAssemblies`. An optional
assembly disabled by an explicit asmdef define constraint uses a Roslyn source
declaration fallback and remains visibly classified as `source-fallback`.
Missing required assemblies fail closed. Generation also requires a current
Unity architecture manifest at `Library/UnityArchitect/Architecture/manifest.json`.
Refresh it with the Editor closed through Unity's
`-batchmode -quit -executeMethod Game.Editor.ArchitectureManifestExporter.ExportForAutomation`.
Run the command above once before `--check`: without a snapshot it reports
`snapshot-missing`.
Override the default files using `--output` and `--evidence-output`.

The evidence map discovers compiled Unity test assemblies and the Game-owned
consumer assemblies in the same approved scope. It matches declaring assembly,
fully qualified type, member name, generic arity, and parameter types. Property
and event references resolve through their accessor methods. Missing or stale
evidence assemblies, passive-member review, optional source fallback, and
provider boundaries stay explicit. The tool never assigns a semantic
`verified` or `not-applicable` decision.

## Query Existing Snapshots

Use query mode to inspect the existing inventory and evidence map without
regenerating or rewriting either snapshot:

```powershell
dotnet run --project Tools/UnityArchitect.PublicApi -- --query --owner Audio
dotnet run --project Tools/UnityArchitect.PublicApi -- `
  --query --type AudioService --member Initialize --limit 10
dotnet run --project Tools/UnityArchitect.PublicApi -- `
  --query --readiness missing --limit 25
```

Available selectors are `--id`, `--owner`, `--assembly`, `--type`, `--member`,
and `--readiness`. Exact matching is used for identifiers, owners, assemblies,
and readiness; type and member selectors use case-insensitive substring
matching. Selectors compose with AND semantics. The default limit is 25 and the
hard maximum is 100.

The JSON response includes inventory and evidence fingerprints, the total and
returned match counts, and a compact member/evidence projection. Per-member
reference lists are capped and report whether they were truncated. Query mode
fails closed when the inventory and evidence fingerprints disagree. It cannot
be combined with generation, `--evidence-only`, or `--check`.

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

Exit code `0` means both selected snapshots match their current inventory,
source, evidence-source, and candidate-map fingerprints. Exit code `3` means
either snapshot is missing or stale. Input, scope, manifest, ambiguous member
identity, or required-assembly failures return exit code `2`.

## Tests

```powershell
python -m unittest discover `
  -s Tools/UnityArchitect.PublicApi/tests `
  -p "test_*.py" -v
```
