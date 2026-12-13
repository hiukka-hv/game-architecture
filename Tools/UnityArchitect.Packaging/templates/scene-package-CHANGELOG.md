# Changelog

## 0.1.0-beta.8

- Scenes from read-only packages are not opened: the Scenes menu, Scene Catalog and GameScene Inspector disable
  Open for them, and Play runs them through Bootstrap.
- An unsaved scene plays through Bootstrap.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Makes scene participant and scene-service initialization failure-atomic by
  cleaning the currently failing item before earlier items in reverse order.
- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports Scene domain, Unity Addressables adapter, and Editor authoring
  assemblies as one adoption unit.
- Uses the Core scope lifecycle contract instead of depending on MVP.
- Bundles the Scene requirement manifest for UniTask and Addressables status.
- Adds an Undo-aware Scene Catalog create workflow with project folder and
  filename selection.
- Adds Scene and `GameScene` config path pickers to the authoring wizard.
- Adds an in-workflow action for creating missing default Addressables Settings
  and groups.
