# Changelog

## [{{VERSION}}]

- Adds `UnityMvpUiScopeParticipant` as the optional adapter from
  `UnityUIScope` to one colocated MVP `ViewRoot`.
- Preserves independent MVP, Presentation, and UI Navigation package
  boundaries without a global registry or hard dependency from either base
  package.
- Adds focused Edit Mode coverage for discovery, nested scopes, lifecycle
  idempotence, failure rollback, and foreign-root rejection.
