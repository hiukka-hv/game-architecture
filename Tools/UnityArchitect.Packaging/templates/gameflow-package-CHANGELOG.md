# Changelog

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports GameFlow Runtime and Editor authoring as one adoption unit.
- Adds the reusable `UnityGameFlowInstaller` with a required
  `GameFlowRunner` and pipeline validation.
- Bundles the pinned UniTask requirement manifest.
- Declares direct Core, Bootstrap, and Scene package dependencies.
- Handles the transient empty asset path Unity can report while creating a new
  pipeline, preventing repeated Inspector exceptions.
- Renames the Add Component entry to **Game Flow Installer** for discovery.
