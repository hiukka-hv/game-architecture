# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Popup architecture

Create Popup offers Navigation Only, MVP, and Custom Target modes. Navigation
Only uses `UnityUINavigationPopup` directly. MVP generates View, Presenter, and
PresenterBinder scripts and composes them through a `ViewRoot` plus the generic
`UnityMvpUiScopeParticipant`. Custom Target generates a target subclass for
typed payload or target-specific preparation.

MVP is optional and is detected at authoring time. MVP mode requires both
`com.unityarchitect.mvp` and `com.unityarchitect.presentation.mvp`; Navigation
Only and Custom Target do not. This package adds neither as a runtime
dependency.

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.15`.
- `com.unityarchitect.presentation@0.1.0-beta.2`.
- `com.unityarchitect.scene@0.1.0-beta.3`.
- `com.unityarchitect.resource@0.1.0-beta.1`.
- `com.unity.addressables@2.9.1`.
- `com.unity.ugui@2.0.0`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Unity Package Manager resolves Presentation, Addressables, and Unity UI from
the package manifest. Navigation uses the technology-neutral Presentation
scope lifecycle and does not require the Presentation UGUI adapter. Add the
pinned UniTask Git dependency to the consuming project's
`Packages/manifest.json`; Unity Architect Package Setup validates all external
requirements after import.

## Adoption

Add a local `UnitySceneServiceScope`, then place
`UnityUINavigationInstaller` beneath it. Add resident
`UnityUINavigationScreen` components beneath the same `UnitySceneRoot`; the
installer discovers them automatically and exposes them in the initial-route
dropdown. Use **Additional Targets** only for compatible scene-local screens
outside that root, then assign a popup root and one or more
`UINavigationCatalog` assets. Add
`UINavigationModule` to composition with the initial route; the installer owns
scene-scoped target registration and cleanup.

The screen navigator serializes push, replace, pop, and back operations. The
popup service queues by default, while stack and replace policies remain
explicit. State commits only after the next visual enters successfully;
cancellation and failure restore the previous visual before releasing owned
Addressable handles.

Resolve `IUINavigationPreloader` only after the destination scene scope exists.
Preloaded assets, warm instances, and keep-alive entries remain scene-scoped
and are released during scope disposal.

The lifecycle bridge also disposes the participant whose initialization fails,
then cleans earlier participants in reverse order before releasing the target.

## Editor tooling

Create a `UINavigationCatalog`, then use its Inspector's **Create Popup...**
workflow. Choose an editable script class name (default
`{PopupName}Screen`), namespace, exact new `.cs` path, prefab path,
Addressables group, address, transition, and load policy. The tool generates a
`UnityUINavigationPopup` subclass, waits for Unity compilation/domain reload,
then resumes the transactional prefab, Addressables, and catalog creation.
By default each popup is contained under
`Assets/Game/UI/Popups/{PopupName}`, its scripts are placed in `Scripts`, and
the prefab keeps the navigation shell separate from its initially empty
presentation `Root`. MVP mode composes a minimal View, Presenter, Binder, and
ViewRoot skeleton plus its UI-scope participant without generating a Close
button or hardcoding dismissal.
The stable route is generated from the popup name and is not a free-text field
in the normal Inspector; Address is only the resource loading key. Use the
focused **Rename...** workflow when an ID must change: it previews and updates
known serialized route references, while listing C# literals and closed scenes
for manual review. Choose **None (Immediate)** or
any concrete `UnityUINavigationTransition`, including the built-in
`UnityUIFadeNavigationTransition`. An existing saved popup prefab can be
clicked or dragged through the catalog's typed **Popup** field, or selected and added with **Add
Selected Popups**. The shared registration workflow accepts derived and typed
`UnityUINavigationPopup` components, makes a missing prefab Addressable in the
default group at `UI/Popups/{PrefabName}`, generates its route, and rolls back
the new Addressables entry if catalog registration fails. `[PopupRoute]`,
`[ScreenRoute]`, and the installer initial route
use validated selectors with `<None>` when no compatible route exists. Screen
selectors merge automatically discovered screens beneath loaded installer
`UnitySceneRoot` owners with their **Additional Targets**. The scene lookup is
cached between hierarchy, project, Undo, and Play Mode changes. Popup selectors
list valid catalog entries. Both selectors show only the actual route ID;
ownership remains validation metadata rather than a selection hierarchy.

Selecting a popup prefab shows every owning catalog and route in its custom
Inspector. A saved popup without an owner can be registered into a chosen
catalog directly from that Inspector, including automatic Addressables setup
when needed. The same ownership resolution is used inside Prefab Mode, where
the isolated stage is mapped back to its saved prefab asset before checking
Addressables and catalogs.

Screen, popup, and catalog Inspectors keep the route identity and focused
**Rename...** action on one row. Route selectors show IDs directly, such as
`screens/home` or `hello-popup`.

Screen and popup components are structurally separate. Common visual lifecycle
lives in `UnityUINavigationTarget`; only `UnityUINavigationScreen` stores a
resident route, and only `UnityUINavigationPopup` stores Popup Canvas and
sorting behavior.

## Validation boundary

Compilation validates API and assembly compatibility. Validate input races,
animation cancellation, Canvas rebuilds, Addressable ownership, scene-scope
shutdown, allocations, and target-device frame time in Play Mode and builds.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
