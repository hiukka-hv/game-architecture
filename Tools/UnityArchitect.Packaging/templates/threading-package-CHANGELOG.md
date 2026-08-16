# Changelog

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports engine-independent main-thread dispatch contracts and the bounded
  Unity PlayerLoop implementation as one adoption unit.
- Declares Core and Logging package dependencies plus the pinned UniTask
  consumer requirement.
- Preserves zero-configuration defaults, explicit backpressure, cancellation,
  bounded per-frame work, and deterministic shutdown behavior.
