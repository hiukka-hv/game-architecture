# UI Navigation

## Popup architecture

The Create Popup workflow supports three explicit ownership models:

- Navigation Only uses the built-in `UnityUINavigationPopup` without
  generating a target script.
- MVP generates a View, Presenter, and PresenterBinder, then composes them
  through a `ViewRoot`.
- Custom Target generates a `UnityUINavigationPopup` subclass for typed
  payload or target-specific preparation.

Every generated popup receives one root `UnityUIScope` and one
`UnityUINavigationScopeLifecycleBridge`. The scope automatically owns
`IUiScopeParticipant` components; consumers do not maintain a UI participant
array. MVP remains optional. When MVP popup authoring is selected, the optional
Presentation MVP integration adds one `UnityMvpUiScopeParticipant` beside the
generated `ViewRoot` on `MvpScope`; Navigation Only and Custom Target do not
receive it.

The provider initializes resident and Addressable target bridges with the
owning scene service provider. Acquiring the first lease for a resident target
enters its scope; duplicate leases share that ownership, and the final release
exits it. Addressable leases enter legacy participants followed by the UI
scope, then reverse that order after target exit before the target is cached or
destroyed. Provider shutdown disposes resident scopes in reverse declaration
order, while final Addressable target disposal releases its scope and legacy
participants before the instance handle. Resident screens without a bridge
and existing popup prefabs without a UI scope remain supported.

The installer automatically discovers resident screens owned by its nearest
`UnitySceneRoot`, including inactive screens. Discovered screens are ordered by
their stable route instead of hierarchy order. The serialized **Additional
Targets** list remains a compatibility extension for scene-local screens
outside that root; explicit entries retain their authored order and an entry
that is also discovered is registered only once. Missing targets, cross-scene
references, repeated explicit entries, and duplicate routes fail before the
scene service provider is built.

`UnityUINavigationInstaller` constructs the navigation service in a deferred
state, then registers a scene lifetime that resolves the cached service and
activates its initial resident lease while the local scene service scope is
being initialized. The resident UI scope can therefore resolve that same
`IUIScreenNavigator` instance during participant initialization without
recursively constructing the service. Activation is idempotent and
failure-atomic; navigation operations reject use before activation commits.
The public `UINavigationService` constructor and the default
`UINavigationModule` path remain immediately initialized for non-Unity and
existing consumers. The lifetime does not dispose or duplicate the navigation
service; the scene resolver remains its sole owner and releases it during
scope shutdown.

Bridge activation is failure-atomic for both legacy Core lifecycle
participants and the root `UnityUIScope`. A participant is part of the rollback
boundary before its `Enter` call begins, so partial activation is exited in
reverse order even when that participant throws. Rollback continues after
individual exit failures, preserves the original enter failure as the primary
error, and leaves the initialized bridge available for retry.

The runtime dependency is one-way: UI Navigation references Presentation
contracts and the generic Unity scope, never the UGUI component assembly, MVP,
Localization, or Game. This keeps the packages separable and leaves UI Toolkit
or another rendering adapter as a future consumer of the same lifecycle seam.
The Editor discovers the optional MVP integration only when MVP authoring is
requested and reports the missing package explicitly instead of adding a
runtime dependency.

UI Navigation provides scene-scoped screen and popup navigation without taking
ownership of scene loading or the persistent transition overlay. The domain
service serializes all mutations, commits stack state only after visual work
succeeds, and rolls the previous target back after cancellation or failure.

## Responsibilities

- `IUIScreenNavigator` owns the screen stack: push, replace, pop, and back.
- `IUIPopupService` owns popup presentation. FIFO queueing is the safe default;
  stack, replace, and dismiss-all remain explicit policies.
- `IUINavigationTargetProvider` acquires an owned target lease before visual
  work begins.
- `UnityUINavigationTarget` owns the shared CanvasGroup-backed lifecycle and
  optional cancellable animation.
- `UnityUINavigationScreen` is a resident scene screen with one authored
  route. `UnityUINavigationPopup` is a catalog-owned popup with its own Canvas
  and deterministic sorting.
- `UINavigationCatalog` maps stable popup routes to Addressable prefab GUIDs and
  load policies.
- `UnityUINavigationInstaller` registers one navigation service inside a
  `UnitySceneServiceScope`.

The service never loads or unloads scenes. GameFlow and Scene remain the only
owners of scene navigation, while the persistent Transition service remains the
visual owner for scene swaps.

## Authoring

1. Add a local `UnitySceneServiceScope` beneath the scene root.
2. Add `UnityUINavigationInstaller` under that scope.
3. Keep the initial screen resident, attach `UnityUINavigationScreen`, generate
   its stable route in the Inspector, and add `UnityUIScope` plus
   `UnityUINavigationScopeLifecycleBridge` when the screen owns UI lifecycle
   participants. Place the screen beneath the same `UnitySceneRoot`; the
   installer discovers it automatically and exposes it in **Initial Screen
   Route**. Use **Additional Targets** only for compatible scene-local screens
   outside that root. The provider initializes every resident scope once; the
   navigation lease controls its active lifetime.
4. Create one `UINavigationCatalog` per feature or scene. Use **Create
   Popup...** in its Inspector, choose the ownership mode, editable script
   paths, prefab path, Addressables group, and transition. The window proposes
   `Assets/Game/UI/Popups/{PopupName}` with scripts in a `Scripts` child folder;
   change them to the function's `Prefabs` and `Runtime` folders (Naming D13,
   D16), or use the `popup.create` command, which places them there and uses the
   file name as the address. The prefab keeps navigation ownership
   on its shell. Every generated prefab contains a direct `View` visual owner
   with `CanvasGroup` and an initially empty `VisualRoot` for layout and product
   content. MVP mode adds a sibling `MvpScope` containing `ViewRoot` plus the UI
   scope participant, with its generated binder isolated under `Presenter`.
   The generated feature View remains on `View`; the template does not impose
   buttons, popup-specific interactions, or a Localization dependency. Install both
   `com.unityarchitect.mvp` and `com.unityarchitect.presentation.mvp` before
   choosing MVP mode; the generated adapter makes the `ViewRoot` part of the
   nearest `UnityUIScope` automatically.

Generated templates are part of the architecture contract: their hierarchy
role names must match the current authored prefab convention. A tool must not
emit a legacy parallel tree that consumers need to rename after generation.
5. For an existing saved prefab, click or drag its
   `UnityUINavigationPopup` component into the catalog's **Popup** field
   field or select it and use **Add Selected Popups**. The prefab must contain
   exactly one `UnityUINavigationPopup` component (a derived or typed popup is
   supported). Registration adds a missing Addressables entry to the default
   group with address `UI/Popups/{PrefabName}`, generates a route from the
   prefab name, and adds the catalog entry as one rollback-safe operation. Set
   that address to the file name afterwards (Naming D10). The tool never scans
   every popup into every catalog.
6. Assign the required catalogs and Popup Root to the installer. Catalogs
   from outside the scene come from an `IUINavigationCatalogSource` in the
   parent scope: the installer adds the ones returned for its scene's name.
7. Resolve `IUIScreenNavigator` or `IUIPopupService` in a presenter and await
   navigation from an explicit cancellable interaction operation.

Popup routes are generated once from the popup name by the catalog and remain
stable when the prefab, display name, or Addressable address changes. They are
displayed as route identities rather than editable text fields in the normal
Inspector. Use the focused **Rename...** workflow to change an ID; it previews
and migrates known serialized route references with Undo, while reporting C#
string literals and closed scenes for manual review. A serialized
string field can use `[PopupRoute]` to select a compatible Addressable popup
from a cached Inspector dropdown without maintaining a generated constants
class:

```csharp
[SerializeField, PopupRoute]
private string settingsPopupRoute;
```

The dropdown only includes cataloged Addressable prefabs containing exactly
one `UnityUINavigationPopup`. Runtime lookup never scans the AssetDatabase or
reflects over popup types. `[ScreenRoute]` provides the equivalent `<None>` or
registered-screen selector. Its choices merge automatically discovered screens
under loaded installer `UnitySceneRoot` owners with their **Additional
Targets**, matching the runtime registration source. Scene discovery is cached
and invalidated by hierarchy, project, Undo, and Play Mode changes rather than
running on every Inspector repaint. Screen, Popup, and initial-route selectors
display only the actual route ID; owner information remains available to
validation rather than becoming a nested selection label.

The popup prefab Inspector resolves its catalog owner and displays the popup
route without duplicating that route on the prefab. A saved popup prefab with
no catalog owner can be registered into a selected catalog from the same
Inspector; if it is not Addressable yet, registration adds it to the default
Addressables group first. Prefab Mode resolves its isolated stage back to the
saved prefab asset, preventing false missing-owner warnings for cataloged
Addressables.

Route definitions use a compact `Route ID` plus **Rename...** row. Example
selector values are `screens/home` and `hello-popup`; users never need to
navigate scene, installer, or catalog name layers to choose them.

A route identifies a logical destination; it does not store visibility.
`PresentAsync` makes that route active, while dismiss or pop removes it from
the active stack. A `KeepAlive` popup may remain cached as an inactive instance
after dismissal. Its Addressables address can change without changing the
route used by callers.

### Popup prefab standard

Save every popup prefab so it can be previewed by toggling one switch:

- The `View` `CanvasGroup` stays at Alpha 1, Interactable and Blocks Raycasts.
  To preview or hide the popup while editing, toggle only the `View` active
  state. At runtime the target sets alpha and active itself, so the saved
  values only affect editing.
- The root `Canvas` overrides sorting, uses the project's popup sorting order
  and enables the TexCoord1, Normal and Tangent shader channels used by
  TextMesh Pro.
- Assign a `UnityUINavigationTransition`: **Create Popup...** adds `UnityUIPopupNavigationTransition`, which follows
  the game's shared popup transition (see below).
- The root and `View` rects need no manual fixing: Unity saves a root overlay
  Canvas with scale 0 and pivot 0, and `UnityUINavigationPopup` stretches both
  to fill `Popup Root` when the popup opens.

**Create Popup...** writes this shape. A game can assert it for its popup
folder in an Editor test.

Popup targets require a Canvas so the adapter can assign deterministic sorting
orders. A target may keep the underlying visual visible but non-interactive by
disabling `Hide When Paused`.

`PresentAsync` queues by default. If several systems request popups at the same
time, only the first is shown; each next request is presented after the current
popup is dismissed. Use `UIPopupPresentationMode.Stack` only for an intentional
nested popup that must pause the current one.

Animation is optional per target. Assign any `UnityUINavigationTransition`
implementation, use the built-in cancellable
`UnityUIFadeNavigationTransition`, or leave the field empty for an immediate
transition.

### Shared popup transition

`UnityUIPopupNavigationTransition` plays the transition the whole game shares, so one change reaches every popup:

1. Create **Unity Architect > UI Navigation > Popup Transition Config** and add it to the game's feature set configs
   (the shell's `GameConfigOverrides`). Without one, popups play the default short fade (0.2 s in, 0.15 s out).
2. Pick **Style**: `Fade` fades the whole popup; `Pop` fades the popup's `CanvasGroup` (its backdrop with it) over
   **Fade Duration** and scales only the transition's **Panel** from **Start Scale** past its size by **Overshoot**
   (BackOut) over **Enter Duration**, then shrinks it to **Exit Scale** while it fades over **Exit Duration** (InQuad).
   Assign the popup's panel to **Panel**; empty scales the `CanvasGroup` object.
3. A popup that needs something else ticks the fields it changes under **Overrides** and fills them in. Unticked
   fields stay greyed and keep following the shared config, so later changes there still reach that popup.

The popup takes the shared config when it loads (`UnityUINavigationTransition.Configure`), and plays on unscaled
time, so it animates while the game is paused. `UnityUIFadeNavigationTransition` still works for a fixed fade.

### Popup sounds

Each `UnityUIPopupNavigationTransition` has two optional audio addresses: **Open Sound** plays as the popup starts
to open, **Close Sound** as it starts to close. Leave a field empty and nothing plays; a game without an
`IAudioService` plays nothing either. Give a popup its own sound, such as a win jingle on a win popup, instead of
playing it from game code before the popup has loaded, so the sound and the popup arrive together. The sound is not
awaited; one that fails to play is logged.

While a target shows, hides or pauses, only its raycasts stop (`Blocks Raycasts` off) and a keyboard or gamepad
selection inside it is dropped; its `CanvasGroup` stays `Interactable`, so its buttons, sliders and toggles keep their
normal look instead of flashing their disabled tint. A hidden target is not interactable. Wait for a control to take
raycasts, not for `IsInteractable()`, to know a transition has ended.

`UnityUISlideNavigationTransition` slides a panel in from the top or bottom
edge and back out. When a component implementing
`IUINavigationTransitionDriver` sits among the target's parents (a finger
gesture), the panel follows its `Progress` while it drives and finishes the
slide from where the finger let go.

## Payloads

`UINavigationRequest.Payload` carries immutable presentation input or a stable
domain ID. A typed screen rejects a wrong payload before current visual
ownership changes:

```csharp
public sealed class RewardPopupScreen :
    UnityUINavigationPopup<RewardPopupArgs>
{
    protected override UniTask OnPrepareAsync(
        RewardPopupArgs payload,
        CancellationToken cancellationToken)
    {
        // Bind already-loaded data while the current visual remains active.
        return UniTask.CompletedTask;
    }
}
```

Present it with `new UINavigationRequest(rewardPopupRoute, args)`. Do not pass
Addressable handles, scene objects, mutable services, or ownership through the
payload; resolve services through the scene scope and let the target provider
own loaded UI resources.

## Addressable ownership

Addressable popup instances are created through the existing
`IUnityResourceService`. Each committed stack entry owns one
`IUnityResourceInstanceHandle`. A failed acquire, prepare, animation, rollback,
dismiss, or scene-scope shutdown releases that ownership exactly once.

- `ReleaseOnDismiss` destroys and releases the instance after it exits.
- `KeepAlive` returns the inactive instance to a scene-scoped cache.
- `Asset` preload retains the prefab asset without instantiating UI early.
- `WarmInstance` creates and initializes one inactive cached instance. Use it
  only for a critical popup whose first instantiate, layout, or upload cost was
  measured as a visible hitch.

Resolve and await `IUINavigationPreloader` from an explicit GameFlow step after
the destination scene scope exists and while Loading still owns the screen.
KeepAlive instances and preload handles never survive disposal of that scene
scope.

When `IUnityLifecycle` is registered, the target provider also releases inactive
`KeepAlive` and warmed instances on `LowMemory`. Active screens and popups are
never touched; a released target is loaded again the next time it opens.

## Lifecycle and failure behavior

Operations are serialized to prevent double-click and competing animation
races. Payload preparation happens before current visual ownership changes.
The current visual remains active while an Addressable target loads and binds
its payload. Screen and popup stacks are updated only after the next target
enters. Failed or canceled operations restore the previous target with cleanup
cancellation disabled so the scene does not remain partially committed.

Queued popup callers complete when their popup is shown. Caller cancellation,
scene-scope disposal, or an explicit dismiss-all with queue clearing completes
the queued task as canceled. Disposal cancels active and queued operations and
releases synchronization resources after active work finishes cleanup.

## Performance

The module has no idle update loop and performs no steady-state per-frame work.
Navigation operations allocate task/cancellation state only while a user-visible
operation is active. The default CanvasGroup transition yields through UniTask
without creating a tween object. Frame time, Canvas rebuilds, and operation-time
allocations still require Development Build profiling on target devices.

Popup script/prefab creation, selected-prefab registration, catalog validation,
and `[PopupRoute]`/`[ScreenRoute]` selection are Editor-only authoring
workflows. The module intentionally has no Runtime Debug page because
navigation policies and asset ownership are not recurring device-side
controls.
# Route authoring

Popup catalog entries store the prefab Addressables GUID as their stable
resource key. Editor resolution remains compatible with legacy address values
so existing catalogs can be migrated safely. Screen and popup route fields use
the same searchable picker interaction while each package keeps its own Editor
implementation and dependencies.

## Route picker context and freshness

In a `[ScreenRoute]` or `[PopupRoute]` field, select **Installer Context** first.
Use the loaded scene's `UnityUINavigationInstaller` that provides navigation to
that consumer. For a configuration asset or prefab, open its consumer scene and
select that installer; the picker does not infer a runtime owner from an asset.
This temporary Editor context is not serialized and does not register services.

Screen choices use that installer's additional targets and its owning scene
root's resident screens. Popup choices use all catalogs assigned to that
installer. Independent installers may reuse a route; duplicates inside the
selected installer's catalog set remain unavailable, including duplicates hidden
by a target-type filter. Missing stored routes are preserved for correction.

Options are cached between authoring changes. On commit the picker checks the
installer, catalog contents, serialized targets, current route membership and
uniqueness again. Changing context or sources while the picker is open rejects
the write, including clearing a field. Reopen and select from current choices.
Accepted changes support Undo. This authoring context is an explicit user choice,
not proof that a particular runtime consumer resolves that installer.


### Editor owner selection

Initial Screen Route uses the owner-scoped route picker. Missing and ambiguous stored routes remain visible without rewriting the serialized ID. Duplicate route choices are disabled; repair their owners or explicitly select a unique route. The picker revalidates current owners before committing and supports Undo. Installer authoring is disabled during Play Mode, compilation and import.
