# MVP

MVP provides scope-owned presenter composition for Unity views. It keeps
construction and service resolution out of view components while giving scene
loading one deterministic lifecycle to initialize, enter, exit, and dispose.

Use `IPresenterView` when another system owns visibility, such as a UI
Navigation target. Use `IView` when the presenter owns synchronous `Show` and
`Hide` behavior. `IView` extends `IPresenterView`, so existing visibility-owned
views remain source compatible.

## New project setup

MVP has no configuration asset or service registration. It depends only on
Unity Architect Core for the shared scope lifecycle contract. Add a reference
to `UnityArchitect.Platforms.Unity.MVP` from the feature assembly, then create
an `IView`, a `Presenter<TView>`, and a `PresenterBinder` for the feature.

When a screen or popup is owned by Presentation's `UnityUIScope`, install the
optional `com.unityarchitect.presentation.mvp` integration and place
`UnityMvpUiScopeParticipant` beside the `ViewRoot`. The nearest UI scope then
discovers and drives it automatically. MVP itself does not depend on
Presentation, and scene-owned MVP roots may continue using the Core lifecycle
contract directly.

Place the binder under the owning `ViewRoot`. Its Inspector can collect binders
owned by that root in hierarchy order and validate null, duplicate, missing,
and nested-root ownership errors before Play Mode. `ViewRoot` implements Core
`IScopeLifecycleParticipant`; it can be registered with `UnitySceneRoot` when
Scene is installed, but MVP does not depend on Scene.

## Ownership

The normal scene ownership chain is:

`UnitySceneRoot -> ViewRoot -> PresenterCollection -> IPresenter`

The optional UI ownership chain is:

`UnityUIScope -> UnityMvpUiScopeParticipant -> ViewRoot -> PresenterCollection`

An instantiated target may instead initialize the same `ViewRoot` through an
explicit scope-lifecycle bridge. The bridge, not the Addressable prefab or the
presenter, receives the owning scope's service provider.

When Scene is installed, `UnitySceneRoot` initializes each registered
participant with the scene service provider without knowing about MVP. A
`ViewRoot` builds presenters through its serialized `PresenterBinder`
components and owns those presenter instances exclusively until disposal. A
binder must not return a singleton or presenter shared with another owner.

The presenter references its view but does not destroy the Unity component.
Unity scene ownership destroys the view hierarchy after presenter cleanup.

## Lifecycle contract

Initialization prepares subscriptions and validates state. Activation begins
interactive behavior; deactivation stops it without releasing ownership.
Disposal releases subscriptions and resources permanently. Successful repeated
calls are safe, while activation before initialization and use after disposal
fail explicitly.

`Presenter<TView>` rolls back failed initialization through `OnDispose` and
failed activation through `OnDeactivate`. Therefore:

- `OnDispose` must tolerate partial initialization and disposal before
  initialization;
- `OnDeactivate` must tolerate partial activation;
- subscription and host attachment created in `OnInitialize` must be released
  in `OnDispose`;
- active-only work created in `OnActivate` must be released in `OnDeactivate`;
- async work should take `LifetimeToken`, which is cancelled after `OnDispose`
  returns (also when initialization fails) and can still be checked afterwards.

Collections initialize and activate in authoring order, then roll back,
deactivate, and dispose in reverse order. Cleanup continues after individual
failures and reports aggregated exceptions.

Activation is failure-atomic at both levels. A presenter derived from
`Presenter<TView>` rolls back its own partial activation. The owning collection
also includes the currently failing `IPresenter` in reverse cleanup, so a
custom implementation cannot leak partial state by throwing during
`Activate`. The original activation exception remains first when cleanup also
fails, and the initialized root remains retryable after successful rollback.

## Authoring a feature

Create an `IView` component, a presenter derived from `Presenter<TView>`, and a
`PresenterBinder` that combines serialized view references with scene services.
Add the binder to its `ViewRoot`, then add that root to the owning
`UnitySceneRoot`. Binders and view roots must belong to their configured owner
hierarchy; duplicate references are rejected during initialization.

A binder belongs to its nearest `ViewRoot`. Assigning a binder owned by a
nested root to an outer root fails before any presenter is built. The Inspector
collects only the nearest root's binders and reports null, duplicate, missing,
and cross-root assignments before Play Mode; runtime validation enforces the
same ownership boundary for programmatic or stale serialized input.

The MVP lifecycle is intentionally synchronous and runs on the Unity main
thread. Keep cancellable animation, loading, and other asynchronous work in an
explicit view or GameFlow operation with caller and destruction cancellation;
do not hide fire-and-forget work inside lifecycle hooks.

The module performs setup allocations during scene initialization but has no
per-frame loop. Presenter callbacks should avoid redundant UI updates and
steady-state managed allocations. This module needs neither a custom Editor
window nor a Runtime Debug page; normal scene authoring and focused feature
diagnostics are the appropriate workflows.

MVP is zero-configuration presentation infrastructure. A fresh project needs
only the Core dependency, one feature-owned view/presenter/binder set, and one
`ViewRoot`. No installer, configuration asset, Addressable registration,
platform setting, Manager window, or global registry is required.


Binder-list editing and **Collect Binders From Hierarchy** are disabled while
entering/running Play Mode, compiling or importing. Collection rechecks that
boundary before modifying the root. Validation remains available; successful
collection preserves serialized Undo and prefab overrides.


### Inspector validation refresh

ViewRoot caches its binder validation report outside the Inspector drawing path.
Binder edits, collection, hierarchy/component changes, Undo/Redo and Play Mode
transitions invalidate the report and coalesce into one deferred refresh. The
Inspector shows updating while work is pending. Validate View Root explicitly
refreshes before displaying the report. Nested roots retain their own binders;
closing the Inspector removes subscriptions and pending callbacks. This does not
change runtime presenter ownership or ordering.

For scripts that bypass Unity change notifications or dirty tracking, use
**Validate View Root** to request a fresh snapshot explicitly. Automatic invalidation
covers the subscribed Editor authoring events; it is not a per-frame deep scan.

## Example

```csharp
public interface IScoreView : IPresenterView
{
    event Action ContinuePressed;
    void SetScore(int score);
}

public sealed class ScorePresenter : Presenter<IScoreView>
{
    private readonly IScoreService _scores;

    public ScorePresenter(IScoreView view, IScoreService scores) : base(view) => _scores = scores;

    protected override void OnInitialize() => View.SetScore(_scores.Current);
    protected override void OnActivate() => View.ContinuePressed += OnContinue;
    protected override void OnDeactivate() => View.ContinuePressed -= OnContinue;   // tolerates partial activation

    private void OnContinue() { /* start async work with LifetimeToken */ }
}

public sealed class ScorePresenterBinder : PresenterBinder
{
    [SerializeField] private ScoreView view;   // component implementing IScoreView

    protected override IPresenter CreatePresenter(IServiceProvider services) =>
        new ScorePresenter(view, services.GetRequiredService<IScoreService>());
}
```

Put `ScorePresenterBinder` under a `ViewRoot`. Failures while a presenter is
disposed (including an exception thrown by a callback registered on
`LifetimeToken`) are thrown after cleanup and combined with any lifecycle
failure; the presenter is always left disposed.
