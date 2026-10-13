# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports stable quality preset contracts, Unity quality/frame-rate adapter,
  configuration asset, and focused Inspector.
- Separates application ModuleCollection composition from scene-service
  registration so Domain services are registered exactly once.
- Selects Unity quality-level names from current Project Settings instead of
  requiring error-prone typed strings.
- Declares Core, Threading, and pinned UniTask adoption requirements.
