# Shell Addressables Sync

Checked against the code: 2026-12-22, commit 3bddc550.

## Purpose
Keeps the project's Addressables in step with manifests. Each owner (the shell, a template, a game) lists the
assets it ships in an `AddressablesManifest` in its own folder; the sync registers them, with the file name as the
address, so a package or a moved project brings its Addressables along. It also registers the feature sets a build
loads, and stops a build whose Addressables drifted. Editor only. Layer: Shell.

## When to use
- Make an asset Addressable for the shell, a template or a game: add it to that owner's manifest, then sync.
- Which group an asset goes to: [Grouping Addressable assets](../../../../../Documentation/Tasks/Addressables.md).
- Profiles and remote catalogs: Unity's Addressables settings; the sync only creates the groups the
  manifests name and leaves other groups alone.

## Setup and use
- *Unity Architect > Addressables Manifest* creates a manifest; list entries by group.
- *Tools > Unity Architect > Sync Addressables* applies every manifest in Assets and Packages. `ShellProjectSetup`
  runs it at Editor load when it finds drift.
- *Tools > Unity Architect > Create Addressables Manifests From Groups* writes manifests from what a project
  registered by hand; an asset outside every `Assets/Game/<Owner>` folder goes to the Shell manifest. It lists every
  group: take out the entries of `Shared`, `Fonts` and `Levels`, which no manifest names.
- *Assets > Unity Architect > Copy Example To Game* copies a template example into the game's matching folder.
- From a tool: `addressables.register` adds an asset to its owner's manifest and `addressables.sync` applies the
  manifests ([Editor commands](../../../../../Tools/UnityArchitect.Automation/README.md#editor-commands)).

## Flow
1. `AddressablesSync.Sync` collects every manifest, creates missing groups, registers each asset under its file
   name, and removes from those groups entries no manifest lists (`AddressablesSync.cs`).
2. Feature sets are registered under `GameFeatureSet.Label`; a new one goes to the feature-set group, one already in
   a group stays (`AddressablesSync.FeatureSets.cs`).
3. A template's manifest marked `Examples` registers only in the template's own repository, never in a game that
   installs the template as a package (`AddressablesManifest.cs`, `TemplateExampleReferences.cs`).
4. Before a build, `AddressablesManifestBuildValidator` stops it when Addressables differ from the manifests or a
   feature set uses a template example from the package.

## Extending
- Add: a manifest in the game's folder for the game's assets.
- Two listed assets with the same file name, or one asset in two groups, are refused: rename one.

## Must not break
- Address of a listed asset = file name; code and configs load by it. `AddressablesManifestTests.Collect_UsesTheFileNameAsTheAddress`.
- Examples from a package never register. `Registers_SkipsATemplatesExamplesOnlyWhenTheyComeFromAPackage`.
- The repository's Addressables match its manifests. `Addressables_MatchTheManifests`.

## Used by
- Shell: `ShellProjectSetup`, Game Setup (`GameCreator`, `GameSetupWiring`, `GameSetupWindow.Samples`, `GameSampleMove`).
- Every manifest in the shell, the templates and the games.

## Decisions
- Manifests live with their owner so packages carry their Addressables (`AddressablesManifest` summary). The
  Addressables settings and group assets are written by the sync, so they change after it runs.

## Tests
`AddressablesManifestTests` in `UnityArchitect.Game.Tests`. Run with
[Automation](../../../../../Tools/UnityArchitect.Automation/README.md).

## Editor and device
Editor only. A build stops early when the Addressables drifted from the manifests.
