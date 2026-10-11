# Unity Architect

A reusable Unity architecture with a Game-owned sample application. Reusable
modules live under `Assets/UnityArchitect`; application composition and content
live under `Assets/Game`.

## Start here

1. Install the Unity version in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)
   and open this repository through Unity Hub. Wait for package resolution and compilation.
2. Open [Bootstrap.unity](Assets/Game/Scenes/Application/Bootstrap.unity), review
   the Game runtime/service configuration, and enter Play Mode. Startup runs
   through GameFlow to the configured initial route.
3. Follow the [Game guide](Assets/Game/README.md) for scene composition and
   configuration. External login/cloud/store providers require their own setup;
   signing in to Unity Hub does not configure those providers.

## Documentation

- [Architecture and ownership](ARCHITECTURE.md)
- [Documentation index](Documentation/UnityArchitect/README.md) and [module index](Documentation/UnityArchitect/Modules/README.md)
- [Running this project and adopting packages](Documentation/UnityArchitect/Adoption/NewProjectSetup.md)
- [Authentication](Assets/UnityArchitect/Modules/Authentication/README.md), [Player Progress](Assets/UnityArchitect/Modules/PlayerProgress/README.md), and [Optimization](Assets/UnityArchitect/Modules/Optimization/README.md)
- [Current review findings and remaining work](Documentation/ProjectReview.md)

## Validation and contributions

Use Python 3.12+ for `python -B Tools/UnityArchitect.Validation/check_source.py`.
This runs source checks; Unity compilation, workflow tests and device measurements
are separate evidence. See the [documentation exporter](Tools/UnityArchitect.Documentation/README.md)
for regeneration and drift checks. Generated documentation is a dated evidence
snapshot, not a claim that every module or provider workflow is complete.

Read [AGENTS.md](AGENTS.md) before repository changes. Preserve persisted IDs,
keep configurable choices with their owning module, and use config-backed
selectors for existing references rather than requiring manual ID entry.
