# Changelog

## [{{VERSION}}]

- Adds `IPresenterView` for presenters whose visibility is owned by another
  system such as UI Navigation, while keeping `IView` source compatible.
- Exports MVP Runtime and its focused `ViewRoot` Editor inspector as one
  adoption unit.
- Declares Core as the only package dependency.
- Preserves optional Scene integration through the shared Core lifecycle
  participant contract without adding a Scene or GameFlow dependency.
