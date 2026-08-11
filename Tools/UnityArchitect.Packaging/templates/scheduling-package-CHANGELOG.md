# Changelog

## [{{VERSION}}]

- Exports the scheduling contracts and Unity update-thread implementation as
  one adoption unit.
- Declares Core, Logging, Lifecycle, and Time package dependencies and requires
  no external consumer package.
- Preserves scaled/unscaled queues, bounded callback dispatch, alternating
  fairness, coalesced repeats, idempotent cancellation, failure policy, and
  deterministic shutdown cleanup.
