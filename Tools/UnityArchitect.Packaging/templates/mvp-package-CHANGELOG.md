# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Makes collection activation failure-atomic by rolling back the currently
  failing presenter as well as earlier presenters in reverse order.
- Enforces nearest-`ViewRoot` binder ownership at runtime before presenter
  construction.
- Adds focused presenter, root lifecycle, nested ownership, retry, cleanup, and
  Editor authoring evidence while keeping the package surface Runtime + Editor.

## 0.1.0-beta.3

- Documents the separate `com.unityarchitect.presentation.mvp` adoption path
  for UI-scope-owned presenters without adding Presentation to MVP's
  dependency graph.

## 0.1.0-beta.2

- Adds `IPresenterView` for presenters whose visibility is owned by another
  system such as UI Navigation, while keeping `IView` source compatible.
- Exports MVP Runtime and its focused `ViewRoot` Editor inspector as one
  adoption unit.
- Declares Core as the only package dependency.
- Preserves optional Scene integration through the shared Core lifecycle
  participant contract without adding a Scene or GameFlow dependency.
