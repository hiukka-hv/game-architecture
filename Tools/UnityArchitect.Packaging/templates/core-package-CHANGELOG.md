# Changelog

## [{{VERSION}}]

- Treats an installed canonical Registry package version equal to or higher
  than the effective recommendation as Ready, including persisted install
  queues after a domain reload. Git, archive, and unparseable identifiers remain
  exact-match requirements.
- Reuses an existing scoped registry when requirement manifests give the same
  URL different display names, while preserving name-to-URL conflict checks.
- Resolves duplicate canonical Registry requirements to the higher stable
  version and keeps Git, archive, source, and unparseable-version conflicts
  fail-closed.
- Re-evaluates external package requirements when the registered Unity
  Architect module set changes, so a newly imported SDK-gated provider cannot
  inherit a stale same-session dependency-prompt suppression state.
- Exports the engine-independent `UnityArchitect.Core` assembly.
- Synchronizes package-owned agent instructions to the consumer project root.
- Exports the Package Setup Editor workflow for module dependency discovery.
- Hides the focused-module dependency warning as soon as every requirement is
  satisfied.
- Adds the public scope lifecycle participant contract used to compose Scene
  content without coupling Scene to MVP.
- Keeps Agent Instructions and Package Setup in separate Editor assembly folders.
- Skips the optional `Assets/UnityArchitect` scan when a package-only consumer
  does not contain that source folder.
- Provides deterministic local-package export and consumer inspection.
- Adds explicit scoped-registry setup for provider packages, including
  conflict validation, scope merging, atomic manifest writes, domain-reload
  queue recovery, and safe recommended-version updates.
