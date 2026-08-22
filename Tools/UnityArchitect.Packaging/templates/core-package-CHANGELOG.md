# Changelog

## [{{VERSION}}]

- Defines failure-atomic scope lifecycle ownership: containers dispose the
  currently failing participant as well as previously initialized participants.
- Resolves identical unpinned Git requirements to the highest stable minimum
  version while preserving the shared clean URL written to the consumer
  manifest.
- Treats an installed stable Git package version equal to or higher than that
  minimum as Ready, including persisted install queues.
- Adds a provider-neutral local SDK archive importer to Package Setup. It
  discovers only declared missing `.tgz` files after an explicit folder
  selection, validates package identity and version, previews destinations,
  and rolls back partial copies without overwriting project archives.
- Treats LocalArchive requirements as presence-managed after installation, so
  a manually updated SDK remains Ready and its original `.tgz` is no longer
  required. Archive updates remain an explicit Package Manager workflow.
- Treats an installed canonical Registry package version equal to or higher
  than the effective recommendation as Ready, including persisted install
  queues after a domain reload. Pinned Git and unparseable identifiers remain
  exact-match requirements.
- Reuses an existing scoped registry when requirement manifests give the same
  URL different display names, while preserving name-to-URL conflict checks.
- Resolves duplicate canonical Registry and identical unpinned Git
  requirements to the higher stable version while keeping archive, source,
  pinned-Git, and unparseable-version conflicts fail-closed.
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
