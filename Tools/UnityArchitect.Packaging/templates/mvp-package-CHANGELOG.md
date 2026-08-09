# Changelog

## [{{VERSION}}]

- Exports MVP Runtime and its focused `ViewRoot` Editor inspector as one
  adoption unit.
- Declares Core as the only package dependency.
- Preserves optional Scene integration through the shared Core lifecycle
  participant contract without adding a Scene or GameFlow dependency.
