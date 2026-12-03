# Events & Variables

This module provides Unity ScriptableObject event channels, shared runtime
variables, and compact constant-or-variable references. It is intended for
explicit game-facing signals and authoring-friendly shared values. Operations
that require a result, cancellation, failure handling, or transactional
ownership should continue to use a direct service API.

## Event channels

Create a built-in Void, Bool, Int, Float, or String Event Channel from
`Assets > Create > Unity Architect > Events`. Publishers hold the channel asset
and call `Raise`. Code subscribers call `Subscribe`, retain the returned
`IScriptableSubscription`, and dispose it when their scope ends. Scene and
prefab wiring can use the matching Event Channel Listener component.

Unassigned Event Channel and Variable fields include a `Create` action.
Concrete fields create their exact type; base fields offer compatible built-in
and project-defined concrete types. The save dialog starts beside the owning
game script when that path is writable, then falls back to the inspected asset,
selected project folder, or `Assets`. It never defaults content into
`Packages` or `Assets/UnityArchitect`.

Create captures the serialized owner before opening a menu/dialog and rechecks it
before creation and assignment. Changed references, reordered collections, destroyed
owners or a busy Editor require reopening Create; existing values are preserved.
Canceling the save dialog creates nothing. If assignment becomes stale after asset
creation, the asset remains at the selected path with feedback to assign manually
or undo creation. Successful assignment participates in Undo.

Subscribers run synchronously on the calling thread. Higher priorities run
first and equal priorities preserve subscription order. Dispatch uses a stable
snapshot: subscribers added during a raise start on the next raise, while a
subscription disposed before its turn is skipped. All active subscribers are
attempted and failures are rethrown together as an `AggregateException`.

Raising is synchronous and does not marshal to Unity's main thread. Publishers
must use the main-thread dispatcher before raising a channel whose subscribers
access Unity objects.

The channel Inspector shows active Play Mode subscribers without continuously
scanning scenes or prefabs. Listener components identify their owner so the
Inspector can select or ping it. Pure C# subscribers show their target type and
method; callers can also provide a diagnostic description. Disabled objects do
not appear because their listener has unsubscribed.

## Variables and references

Bool, Int, Float, and String Variable assets keep a serialized initial value
and a non-serialized runtime value. Runtime values reset lazily for every Play
session, including when Domain Reload is disabled. `SubscribeChanged` fires
only when the effective value changes.

`ScriptableVariableBase` also exposes the runtime value type, boxed current
value, and a type-erased change subscription. Generic adapters such as
Analytics can bind built-in or project-defined primitive Variables without one
adapter class per Variable type.

Matching Variable Listener components provide codeless UnityEvent responses.
They can invoke the current value once when enabled, then observe only real
changes until disabled.

Bool, Int, Float, and String Reference values render as one compact Inspector
row. Each field selects either a local Constant or a shared Variable asset.
This makes reusable components configurable without forcing every value into a
global asset.

## Ownership boundary

Scriptable event channels replace the generic `IEventBus`; they are assets and
are not registered through dependency injection. DI still owns service
construction and lifecycle. Use event channels for notifications and
fire-and-forget requests such as a sound request. Call services directly for
rewarded ads, purchases, saving, or any operation that needs a returned result
or cancellation.

## Performance boundary

Raising an event does not copy the subscriber collection. Subscribe and
unsubscribe use copy-on-write arrays at lifecycle boundaries. Runtime
subscriber snapshots allocate only when explicitly requested by diagnostics.
The custom inspectors do not poll `AssetDatabase` or scan project content.
Compatible custom asset types are discovered through `TypeCache` once per
domain reload and reused by subsequent Inspector draws.

## Error handling

`Raise` attempts every subscriber and then throws one `AggregateException` to
the publisher; the publisher decides whether a failing subscriber is fatal. This
differs on purpose from services that publish through Core's `SafeEventInvoker`,
which reports observer failures to the error reporter and never throws to the
publisher. Catch around `Raise` when a signal must not affect the raiser.

## Example

```csharp
// Publisher (ScriptableObject asset assigned in the Inspector).
[SerializeField] private IntEventChannel scoreChanged;
scoreChanged.Raise(score);

// Code subscriber: keep the subscription and dispose it with the owner.
private IScriptableSubscription _subscription;
void OnEnable()  => _subscription = scoreChanged.Subscribe(OnScore, priority: 10, owner: this);
void OnDisable() { _subscription?.Dispose(); _subscription = null; }

// Shared variable with change notification.
[SerializeField] private IntVariable lives;
lives.Value -= 1;                            // raises only when the value changes
using IScriptableSubscription watch = lives.SubscribeChanged(value => Refresh(value));
```
