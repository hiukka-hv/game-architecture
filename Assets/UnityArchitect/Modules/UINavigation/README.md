# UI Navigation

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
- `UnityUINavigationScreen` owns one CanvasGroup-backed target and optional
  cancellable animation.
- `UINavigationCatalog` maps stable popup IDs to Addressable prefab GUIDs and
  load policies.
- `UnityUINavigationInstaller` registers one navigation service inside a
  `UnitySceneServiceScope`.

The service never loads or unloads scenes. GameFlow and Scene remain the only
owners of scene navigation, while the persistent Transition service remains the
visual owner for scene swaps.

## Authoring

1. Add a local `UnitySceneServiceScope` beneath the scene root.
2. Add `UnityUINavigationInstaller` under that scope.
3. Keep the initial screen resident, attach `UnityUINavigationScreen`, assign
   its route, and add it to the installer's resident target array.
4. Create one `UINavigationCatalog` per feature or scene. Use **Create
   Popup...** in its Inspector to create an inactive, Addressable-ready prefab
   and add its stable catalog entry as one transaction.
5. For an existing prefab, mark it Addressable, select it in the Project
   window, then use **Add Selected Addressable Popups**. The tool never scans
   every popup into every catalog.
6. Assign the required catalogs and Popup Root to the installer.
7. Resolve `IUIScreenNavigator` or `IUIPopupService` in a presenter and await
   navigation from an explicit cancellable interaction operation.

Popup IDs are generated once by the catalog and remain stable when the prefab,
display name, or Addressable address changes. A serialized string field can use
`[PopupId]` to select a compatible Addressable popup from a cached Inspector
dropdown without maintaining a generated constants class:

```csharp
[SerializeField, PopupId]
private string settingsPopup;
```

The dropdown only includes cataloged Addressable prefabs containing exactly
one `UnityUINavigationScreen` with the Popup layer. Runtime lookup never scans
the AssetDatabase or reflects over popup types.

Popup targets require a Canvas so the adapter can assign deterministic sorting
orders. A target may keep the underlying visual visible but non-interactive by
disabling `Hide When Paused`.

`PresentAsync` queues by default. If several systems request popups at the same
time, only the first is shown; each next request is presented after the current
popup is dismissed. Use `UIPopupPresentationMode.Stack` only for an intentional
nested popup that must pause the current one.

Animation is optional per prefab. Assign any
`UnityUINavigationTransition` implementation, use the built-in cancellable
CanvasGroup fade, or leave the field empty for an immediate transition.

## Payloads

`UINavigationRequest.Payload` carries immutable presentation input or a stable
domain ID. A typed screen rejects a wrong payload before current visual
ownership changes:

```csharp
public sealed class RewardPopup :
    UnityUINavigationScreen<RewardPopupArgs>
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

Present it with `new UINavigationRequest(rewardPopupId, args)`. Do not pass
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

Popup creation, selected-prefab registration, catalog validation, and
`[PopupId]` selection are Editor-only authoring workflows. The module
intentionally has no Runtime Debug page because navigation policies and asset
ownership are not recurring device-side controls.
