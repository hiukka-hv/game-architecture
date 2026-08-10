# Changelog

## [{{VERSION}}]

- Exports engine-independent resource ownership contracts and the Unity
  Addressables adapter as one adoption unit.
- Declares Core, Threading, Addressables, and pinned UniTask requirements.
- Preserves explicit idempotent handle cleanup, main-thread release routing,
  cancellation cleanup, and allocation-free ownership diagnostics.
