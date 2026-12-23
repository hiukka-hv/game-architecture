# Shell Architecture Dashboard

Checked against the code: 2026-12-22, commit 3bddc550.

## Purpose
An Editor window that shows how the project is put together and what is wrong with it: modules and their
dependencies, assembly direction, configuration and scene validation, assembly references and startup timing. It
reads; it changes nothing. Editor only. Layer: Shell.

## When to use
- Check layer direction or a module's dependencies after a change.
- Find a misconfigured asset before a build.
- Export the same facts for a tool or an AI (`manifest.json`).

## Setup and use
*Tools > Unity Architect > Architecture Dashboard*, tabs Overview, Modules, Validation, Assemblies and Startup
Timing. *Tools > Unity Architect > Architecture > Export Manifest* writes
`Library/UnityArchitect/Architecture/manifest.json` (local cache, never committed). Details:
[Debugging and validation](../../README.md#debugging-and-validation).

## Flow
1. `ArchitectureProjectAnalyzer` reads assemblies, modules, dependencies and validation results
   (`ArchitectureProjectAnalyzer*.cs`).
2. `ArchitectureSceneFlowCollector` and `ArchitectureTypeIndexCollector` add the scene catalog, scene composition
   and the type-to-source index.
3. `ArchitectureManifestExporter` writes them as JSON; `ExportForAutomation` does the same for tools.
4. `ArchitectureStartupTimingMonitor` reads known timing lines from the log for the Startup Timing tab.

## Extending
None. A game uses the window as it is.

## Must not break
- `ArchitectureManifestExporter.ExportForAutomation` and the manifest's schema, for local tools outside this
  repository; no tool in this repository reads the manifest. No test.
- Dependency rules. `ArchitectureDependencyValidatorTests`.

## Used by
Developers and local tooling. Game Setup is also reachable from the Overview tab.

## Decisions
None recorded.

## Tests
`ArchitectureDependencyValidatorTests` in `UnityArchitect.Game.Tests`. No test: the window and the export.

## Editor and device
Editor only.
