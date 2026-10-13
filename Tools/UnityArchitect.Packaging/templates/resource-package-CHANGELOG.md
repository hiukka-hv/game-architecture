# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports engine-independent resource ownership contracts and the Unity
  Addressables adapter as one adoption unit.
- Declares Core, Threading, Addressables, and pinned UniTask requirements.
- Preserves explicit idempotent handle cleanup, main-thread release routing,
  cancellation cleanup, and allocation-free ownership diagnostics.
