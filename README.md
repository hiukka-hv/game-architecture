# Unity Architect

A reusable Unity architecture with a Game-owned sample application. Reusable
modules live under `Assets/UnityArchitect`; the reference game's composition and
content live under `Assets/Game`. Keep this checkout as the Foundation source;
build production games in separate consumer projects using exported packages.

## Start here

Choose the task you need:

- **Use Foundation in a real game:** follow the
  [Packaging guide](Tools/UnityArchitect.Packaging/README.md) to preview a starter
  or package update, then apply only the reviewed selection. Keep product content,
  credentials and provider setup in the consumer; do not copy this entire checkout.
- **Develop Foundation:** change reusable implementation here, preserve its tests
  and reference game, then export a new package version. Do not maintain hidden
  framework patches inside a consumer.
- **Run the reference game:** use the steps below. This sample remains an example
  and integration host, not the starting content required by every game.

Agent usage examples are optional: [Working with an Agent](Documentation/AgentGettingStarted.md).
They are not a prerequisite or an active onboarding campaign.

1. Install the Unity version in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)
   and open this repository through Unity Hub. Wait for package resolution and compilation.
2. Open [Bootstrap.unity](Assets/Game/Scenes/Application/Bootstrap.unity), review
   the Game runtime/service configuration, and enter Play Mode. Startup runs
   through GameFlow to the configured initial route.
3. Follow the [Game guide](Assets/Game/README.md) for scene composition and
   configuration. External login/cloud/store providers require their own setup;
   signing in to Unity Hub does not configure those providers.

## Documentation

Start at the [Documentation Standard](Documentation/README.md): it says where
each kind of document lives, which one is authoritative, and links every
guide, plan and agent workflow. The most used entries:

- [Architecture Map](Documentation/ArchitectureMap.md) for orientation, then
  [Architecture](ARCHITECTURE.md) for approved ownership and dependency rules
- [Application Flow](Documentation/ApplicationFlow.md) (standard) and
  [Startup Flow](Documentation/StartupFlow.md) (current behavior)
- [Module index](Documentation/UnityArchitect/Modules/README.md) (generated)

## Validation and contributions

Keep reference content, regression tests, validators and evidence in this source
repository. Generated caches and local build outputs are ignored, not deliverables;
deleting them is not required for a clean package. Use the exporter allowlists.

Use Python 3.12+ for `python -B Tools/UnityArchitect.Validation/check_source.py`.
This runs source checks; Unity compilation, workflow tests and device measurements
are separate evidence. See the [documentation exporter](Tools/UnityArchitect.Documentation/README.md)
for regeneration and drift checks. Generated documentation is a dated evidence
snapshot, not a claim that every module or provider workflow is complete.

Read [AGENTS.md](AGENTS.md) before repository changes. Preserve persisted IDs,
keep configurable choices with their owning module, and use config-backed
selectors for existing references rather than requiring manual ID entry.
