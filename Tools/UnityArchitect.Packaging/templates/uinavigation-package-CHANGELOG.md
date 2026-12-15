# Changelog

## [{{VERSION}}]

- A target keeps its `CanvasGroup` interactable while it shows, hides or pauses; only raycasts stop, so controls no
  longer flash their disabled look during a transition.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.17

- Automatically discovers resident screens beneath the installer's nearest
  `UnitySceneRoot` and orders discovered lifecycle ownership by stable route.
- Retains the serialized target list as backward-compatible **Additional
  Targets**, with actionable validation for missing, repeated, cross-scene,
  and duplicate-route configuration.
- Updates cached Editor route selectors to merge discovered and additional
  screens without scanning the hierarchy on each Inspector repaint.

## 0.1.0-beta.16

- Makes MVP popup authoring compose the optional Presentation MVP scope
  participant beside its `ViewRoot`, removing manual legacy participant
  registration.
- Keeps MVP and Presentation MVP out of the UI Navigation runtime dependency
  graph and reports either missing authoring package explicitly.
- Aligns the direct Presentation requirement with `0.1.0-beta.2`.

## 0.1.0-beta.15

- Declares the technology-neutral Presentation package used by the navigation
  scope lifecycle bridge while keeping the optional Presentation UGUI adapter
  outside the dependency graph.
- Aligns the direct Core requirement with Presentation's verified minimum.

## 0.1.0-beta.14

- Makes lifecycle-bridge initialization failure-atomic by disposing the
  currently failing participant before earlier participants in reverse order.

## 0.1.0-beta.13

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.

## 0.1.0-beta.12

- Replaced the generic popup drop input with a large, clickable and draggable
  `UnityUINavigationPopup` field that also accepts derived popup components.
- Reduced generated popup content to the navigation shell and presentation
  Root; MVP generation now produces an interaction-neutral skeleton without a
  Close button or hardcoded dismissal behavior.

## 0.1.0-beta.11

- Added drag-and-drop and selected-prefab catalog registration for any saved
  prefab containing exactly one popup target, including derived and typed
  popup components.
- Automatically creates a missing Addressables entry in the default group and
  rolls it back if catalog registration fails.
- Creates each popup in its own folder, places generated scripts in `Scripts`,
  and separates the navigation shell from the presentation `Root` hierarchy.

## 0.1.0-beta.10

- Added a generic scope lifecycle bridge for dynamically instantiated
  Addressable targets with lease-scoped activation and deterministic
  participant cleanup before handle release.
- Added Navigation Only, MVP, and Custom Target modes to Create Popup.
- MVP mode generates an immediately usable View/Presenter/Binder composition
  with a Close button without adding an MVP package dependency.

## [{{VERSION}}]

- Exports UI Navigation Domain, Unity Runtime, and focused Editor authoring as
  one adoption unit.
- Declares Core, Scene, Resource, Addressables, Unity UI, and pinned UniTask
  requirements explicitly.
- Preserves serialized mutation, rollback-safe visual commits, scene-scoped
  Addressable ownership, catalog validation, and transactional popup creation.
- Adds an exact prefab save-path picker and discovers concrete navigation
  transition components dynamically, including an explicit `None` option.
- Uses one canonical popup route from authoring through runtime and provides a
  `[PopupRoute]` catalog dropdown without a duplicate popup-ID concept.
- Normalizes instantiated popup roots at runtime and validates prefab structure
  without rejecting Unity's canonical root-Canvas serialization.
- Renames the component menu entry to **UI Navigation Installer**.
- Separates resident `UnityUINavigationScreen` and catalog-owned
  `UnityUINavigationPopup` components over a shared lifecycle target, removing
  the irrelevant Layer, Popup Canvas, and duplicate popup-route fields.
- Generates an editable `{PopupName}Screen` class at a selected script path and
  resumes prefab, Addressables, and catalog creation after script compilation.
- Replaces free-text route references with `<None>`-aware Screen and Popup
  selectors and generated, read-only route identities.
- Renames the built-in fade component to
  `UnityUIFadeNavigationTransition` while preserving its Unity script GUID.
- Lists screen references only from the `Targets` registered by loaded UI
  Navigation Installers while keeping every Screen, Popup, and initial-route
  selector focused on the actual route ID.
- Adds route identity, copy, catalog-owner discovery, and controlled rename
  tooling for both resident screens and catalog-owned popup prefabs.
- Migrates known serialized route references with Undo while reporting C#
  literals and closed-scene occurrences that require manual review.
- Normalizes the configured popup Visual Root and rejects generated script
  paths that escape the project's `Assets` folder.
- Keeps route identity and **Rename...** on one compact Inspector row and
  removes redundant copy/open action rows from route definitions.
- Resolves popup components opened in Prefab Mode back to their prefab asset,
  so existing Addressable catalog ownership is displayed instead of a false
  missing-route warning.
