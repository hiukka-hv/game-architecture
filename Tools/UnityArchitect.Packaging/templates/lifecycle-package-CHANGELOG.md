# Changelog

## [{{VERSION}}]

- Exports Unity application lifecycle state and callback forwarding as one
  runtime-only adoption unit.
- Declares Core, Unity Bootstrap, Logging, and Threading package dependencies
  and requires no external consumer package.
- Ensures application composition resolves the shared lifecycle automatically,
  creating its driver without a project-specific validator or manual service
  resolution.
- Preserves thread-safe subscriptions, isolated subscriber failures, idempotent
  shutdown, and low-memory callback cleanup.
