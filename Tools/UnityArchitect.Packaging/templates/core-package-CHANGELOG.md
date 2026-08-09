# Changelog

## [{{VERSION}}]

- Exports the engine-independent `UnityArchitect.Core` assembly.
- Synchronizes package-owned agent instructions to the consumer project root.
- Exports the Package Setup Editor workflow for module dependency discovery.
- Hides the focused-module dependency warning as soon as every requirement is
  satisfied.
- Keeps Agent Instructions and Package Setup in separate Editor assembly folders.
- Skips the optional `Assets/UnityArchitect` scan when a package-only consumer
  does not contain that source folder.
- Provides deterministic local-package export and consumer inspection.
