# Changelog

## [{{VERSION}}]

- Exports the engine-independent synchronous event bus as one runtime-only
  adoption unit.
- Declares Core as the only package dependency and requires no external
  consumer package.
- Preserves deterministic priority, stable copy-on-write dispatch snapshots,
  idempotent subscription ownership, thread safety, and aggregated subscriber
  failures.
