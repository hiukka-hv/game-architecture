# Changelog

## [{{VERSION}}]

- Exports engine-independent save and migration contracts, the Unity JSON and
  atomic file-storage adapters, and Save Manager Editor tooling.
- Declares Core as the only package dependency and requires no external Unity
  package.
- Adds a path-selectable, Undo-aware `SaveConfig` creation workflow guarded
  against Play Mode and transient Editor work.
- Treats a null result from a custom serializer as corrupted data instead of a
  successful versioned load.
- Documents checksum, encryption, anti-cheat, shutdown, and device-validation
  boundaries explicitly.
