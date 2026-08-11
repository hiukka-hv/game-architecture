# Changelog

## [{{VERSION}}]

- Exports engine-independent wall/monotonic clock contracts and the Unity game
  clock as one adoption unit.
- Declares Core and Lifecycle package dependencies and requires no external
  consumer package.
- Preserves ownership-safe nested pauses, positive resume-scale control,
  external time-scale observation, idempotent handles, and deterministic
  shutdown cleanup.
