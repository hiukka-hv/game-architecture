---
name: unity-architecture
description: Query verified Unity architecture facts from the generated Unity Architect manifest and locate the smallest relevant source set. Use when planning, reviewing, diagnosing, or implementing features in this Unity project; inspecting modules, assemblies, Scene Catalog entries, scene service scopes, GameFlow phases or steps, validation findings, or type-to-source mappings; and whenever an agent would otherwise rescan broad Unity architecture folders.
---

# Unity Architecture

Use the generated manifest as the first architecture evidence source. Query a
small result before reading source files.

## Workflow

1. Read the repository `AGENTS.md` and obey its change protocol.
2. Locate the Unity project root containing `Assets` and `ProjectSettings`.
3. Run `summary` before inspecting feature-specific data.
4. Treat exit code `3` or `"stale": true` as stale evidence. Export a fresh
   manifest, then repeat the query.
5. Query only the relevant domain.
6. Open only source paths returned by `type`, `search`, or related results.
7. Distinguish manifest facts from conclusions inferred after reading source.
8. Validate changes through the repository workflow; the manifest is an index,
   not a substitute for compilation or lifecycle testing.

## Run Queries

Use an available Python 3 runtime. If `python` is unavailable in Codex
Desktop, load the workspace dependencies and use the bundled Python executable.

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py summary
python .agents/skills/unity-architecture/scripts/query_architecture.py flow "Loading Work"
python .agents/skills/unity-architecture/scripts/query_architecture.py scene menu
python .agents/skills/unity-architecture/scripts/query_architecture.py module Save
python .agents/skills/unity-architecture/scripts/query_architecture.py type GameFlowStep
python .agents/skills/unity-architecture/scripts/query_architecture.py validation
python .agents/skills/unity-architecture/scripts/query_architecture.py search RemoteConfig
```

Use `--max-results N` before the command when a broader result is justified.
Keep it at or below the script maximum of 100.

Exit codes:

- `0`: query succeeded against a fresh manifest;
- `2`: manifest, arguments, or project discovery failed;
- `3`: query returned data, but newer architecture inputs exist.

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
