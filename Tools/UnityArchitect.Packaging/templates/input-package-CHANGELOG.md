# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Exports engine-independent input maps, typed actions, ownership handles, and
  temporary suspension together with the isolated Unity Input System adapter.
- Declares Core and Unity Input System `1.19.0` as package dependencies and
  bundles the requirement manifest for Package Setup status checks.
- Keeps action assets, action names, bindings, rebinding persistence, and
  character movement owned by the consuming project.
- Uses Unity's Input Actions editor instead of introducing a duplicate package
  authoring surface.
