# Changelog

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports engine-independent object pools and the Addressables-backed Unity
  GameObject pool as one adoption unit.
- Declares Core, Bootstrap, Threading, Resource, Scene, and pinned UniTask
  requirements.
- Adds explicit scene-scoped registration that cannot omit
  `ISceneServiceLifetime` initialization and asynchronous cleanup.
- Preserves caller-owned feature customization without requiring a shared
  prefab lifecycle interface.
