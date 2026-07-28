---
name: unity-architecture
description: Query verified Unity architecture facts, build bounded feature context packs, generate evidence-gated draft plans, produce read-only source review packets, and validate mutation proposals without applying them. Use when planning, reviewing, diagnosing, or implementing features in this Unity project; locating the smallest relevant source and asset set; identifying candidate ownership, layers, risks, decision gates, validation work, or exact line evidence; reconciling concepts missing from the manifest with source; checking proposal paths, hashes, assembly direction, Unity meta/GUID pairs, or approval readiness; inspecting modules, assemblies, Scene Catalog entries, scene service scopes, GameFlow phases or steps, validation findings, or type-to-source mappings; and whenever an agent would otherwise rescan broad Unity architecture folders.
---

# Unity Architecture

Use the generated manifest as the first architecture evidence source. Query a
small result before reading source files.

## Workflow

1. Read the repository `AGENTS.md` and obey its change protocol.
2. Locate the Unity project root containing `Assets` and `ProjectSettings`.
3. Load `.agents/unity-architecture.json`; keep its ordered assembly layers
   aligned with the repository architecture.
4. Run `doctor`, resolve every reported error, then run `summary` before
   inspecting feature-specific data.
5. Treat exit code `3` or `"stale": true` as stale evidence. Export a fresh
   manifest, then repeat the query.
6. For feature planning, run `plan` once. Use `context` instead when only
   evidence navigation is needed.
7. After the draft scope is accepted, run `review` to collect bounded,
   line-numbered source evidence and reconcile unmatched concepts.
8. Review decision gates and source hashes before narrower queries.
9. Open only paths returned by `filePlan.inspectFirst`,
   `candidateContext.readFirst`, or a focused query.
10. Treat `verifiedFacts` as manifest evidence and `candidateContext` only as a
   navigation recommendation.
11. Check remaining unmatched terms after source reconciliation; neither
    manifest absence nor a lexical source match proves full behavior.
12. Use `scaffold-proposal` when an agent needs an empty operation template.
    Use `design-proposal` for a deterministic Editor-focused operation design
    with exact paths, paired Unity meta operations, content requirements, and
    embedded proposal validation.
13. Treat negative scope such as `no Runtime Debug page` as a hard exclusion.
    Confirm `intent.excludedAreas` before accepting the proposed scope.
14. Keep `mutationAuthorized: false` until source review produces an exact
    change list and the user approves it.
15. Validate that exact list with `validate-proposal`; treat
    `readyForUserReview` as eligibility to discuss, never as approval.
16. Present the validated operation list to the user and wait for explicit
    approval before editing.
17. Distinguish source evidence from conclusions inferred from snippets.
18. Validate changes through the repository workflow; neither the manifest nor
    the review packet substitutes for compilation or lifecycle testing.
19. Run `evaluate` after changing ranking, routing, planning, or review logic.

## Run Queries

Use an available Python 3 runtime. If `python` is unavailable in Codex
Desktop, load the workspace dependencies and use the bundled Python executable.

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py doctor
python .agents/skills/unity-architecture/scripts/query_architecture.py summary
python .agents/skills/unity-architecture/scripts/query_architecture.py flow "Loading Work"
python .agents/skills/unity-architecture/scripts/query_architecture.py scene menu
python .agents/skills/unity-architecture/scripts/query_architecture.py module Save
python .agents/skills/unity-architecture/scripts/query_architecture.py type GameFlowStep
python .agents/skills/unity-architecture/scripts/query_architecture.py validation
python .agents/skills/unity-architecture/scripts/query_architecture.py search RemoteConfig
python .agents/skills/unity-architecture/scripts/query_architecture.py context "add Remote Config before Menu"
python .agents/skills/unity-architecture/scripts/query_architecture.py plan "add Remote Config before Menu"
python .agents/skills/unity-architecture/scripts/query_architecture.py review "add Remote Config before Menu"
python .agents/skills/unity-architecture/scripts/query_architecture.py scaffold-proposal "add Remote Config before Menu"
python .agents/skills/unity-architecture/scripts/query_architecture.py design-proposal "add a Remote Config defaults Editor without Runtime Debug"
python .agents/skills/unity-architecture/scripts/query_architecture.py validate-proposal .agents/proposals/remote-config.json
python .agents/skills/unity-architecture/scripts/query_architecture.py evaluate
```

Pass `-` instead of a proposal path to read JSON from stdin. A proposal contains
`request`, reviewed `basedOn` path/hash entries, exact `operations`, declared
`affectedAssemblies`, and optional `assemblyReferencesAdded`. Each operation
requires an action, exact path, rationale, line evidence, and focused validation.
Use `resourceType: "directory"` for a new Unity folder and pair it with a
normal file operation for the folder `.meta`; directory operations support
creation only.

Use `--max-results N` before the command when a broader result is justified.
Use `--profile path/to/profile.json` only when the project intentionally keeps
its architecture profile outside `.agents/unity-architecture.json`. A profile
uses schema version `1` and an `assemblyLayers` array ordered from lowest-level
dependency to highest-level composition. Proposal validation fails closed when
a new assembly edge contains a layer absent from the profile.
The profile may also declare `manifestExporterSource` and
`manifestExporterMethod`; `doctor` verifies both before reporting the project
ready.
Keep it at or below the script maximum of 100. `context` independently caps
each fact category and returns at most 12 `readFirst` paths by default, even
when the general result limit is larger. `review` reads at most 8 selected files,
2 MB per file, and 12 evidence lines per file.

Exit codes:

- `0`: query succeeded against a fresh manifest;
- `2`: manifest, arguments, or project discovery failed;
- `3`: query returned data, but newer architecture inputs exist.
- `4`: mutation proposal validation completed with errors.
- `6`: one or more project evaluation scenarios failed.

For `validate-proposal`, exit code `4` takes precedence over stale manifest
code `3`; inspect the envelope's `stale` field to detect both conditions.

## Validate the Skill

Run the deterministic regression suite after changing scripts or workflow:

```powershell
python -m unittest discover `
  -s .agents/skills/unity-architecture/tests `
  -p "test_*.py" -v
```

The suite uses temporary Unity fixtures and must not depend on the live
`Library` manifest.

Run project-owned forward evaluations with:

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py evaluate
```

By default, stale evidence returns exit code `3`. Use `evaluate --allow-stale`
only while diagnosing ranking behavior; do not treat that mode as fresh
architecture validation.

## Refresh the Manifest

In an open Unity Editor, use:

`Tools > Unity Architect > Architecture > Export Manifest`

For unattended Unity execution, invoke:

`Game.Editor.ArchitectureManifestExporter.ExportForAutomation`

Do not launch a second Unity process against a project already open in another
Editor. Do not commit the generated file under `Library`.

## Evidence Boundaries

- `typeIndex` contains types that resolve from real project `MonoScript`
  assets. It does not claim to contain compiler-generated or secondary types
  declared in another type's source file.
- Scene composition comes from `AssetDatabase.GetDependencies`; it proves
  referenced script types but not hierarchy placement, active state, or exact
  component count.
- Serialized GameFlow parameters are asset facts. Sensitive-looking fields are
  redacted.
- Do not infer service resolution, lifecycle ordering, or runtime readiness
  solely from naming or asset references. Read the targeted implementation and
  validate runtime behavior when required.
- `context` uses normalized lexical ranking plus relationships already present
  in the manifest. Its candidate areas and reading order are not proof of
  feature ownership or dependency direction.
- `plan` is an evidence-bounded draft. Ownership, workstreams, directories,
  risks, and validation steps are candidates until source review. It never
  authorizes mutation or invents an exact edit list.
- `review` reads only approved project-relative text formats under `Assets` or
  `Packages`, redacts sensitive-looking lines, records source hashes, and leaves
  the mutation proposal empty. Extracted lines are incomplete evidence and
  require semantic interpretation.
- `scaffold-proposal` copies reviewed hashes, inferred assemblies, evidence
  lines, and validation suggestions. It intentionally leaves `operations`
  empty and never makes a feature implementation decision.
- `design-proposal` currently designs focused Editor operations. It identifies
  the primary runtime/config owner, learns from indexed Editor conventions,
  proposes an exact Editor script and paired `.meta`, limits affected
  assemblies to those operations, and validates the proposal. It does not
  generate source code, authorize mutation, or apply files.
- `validate-proposal` accepts stdin or project JSON under `.agents/proposals`.
  It checks evidence freshness, operation safety, assemblies, reference
  direction, and paired Unity meta/GUID data. It never records user approval,
  writes files, or changes `mutationAuthorized` to true.
