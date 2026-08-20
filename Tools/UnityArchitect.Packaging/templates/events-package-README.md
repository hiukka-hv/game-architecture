# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- No Unity Architect or external package dependency.

## Adoption

Create a built-in Event Channel or Variable asset from
`Assets > Create > Unity Architect`. Event publishers call `Raise`; code
subscribers call `Subscribe` and dispose the returned
`IScriptableSubscription`. For codeless scene or prefab wiring, add the
matching Event Channel Listener component and assign its UnityEvent response.
Unassigned Event Channel and Variable fields include a `Create` action. It
creates the exact concrete type or offers compatible built-in and custom
project types when the field uses a base type. The save dialog starts beside a
writable game script and never defaults content into package source.

Use Event Channels for notifications and fire-and-forget requests. Continue to
call service interfaces directly when an operation needs a result,
cancellation, failure handling, or transactional ownership.

Variables expose a serialized initial value and a non-serialized runtime value
that resets for each Play session even when Domain Reload is disabled. Built-in
Reference fields select a local Constant or a shared Variable in one compact
Inspector row.

`ScriptableVariableBase` exposes the runtime value type, boxed current value,
and a type-erased change subscription for generic adapters. Built-in and custom
primitive Variables can therefore feed systems such as Analytics without one
adapter class per property.

Matching Variable Listener components optionally invoke the current value when
enabled and then forward real changes through a typed UnityEvent.

## Runtime diagnostics

Select an Event Channel while in Play Mode to inspect its active subscribers,
priority, target type, method, and optional owner. Listener components identify
their GameObject and can be selected or pinged from the channel Inspector.
Disabled listeners are absent because they are not currently subscribed.

Diagnostics refresh only when subscription ownership changes or the user asks
for a refresh. They do not scan scenes, prefabs, or `AssetDatabase`, and event
payloads are not retained.

## Dispatch and lifecycle

Dispatch is synchronous on the calling thread. Higher priorities run first and
equal priorities preserve subscription order. New subscriptions start on the
next raise; subscriptions disposed before their turn are skipped. Every active
handler is attempted before failures are reported together through an
`AggregateException`.

Event Channels do not marshal to Unity's main thread. Use the owning
main-thread dispatcher before raising a channel whose listeners access Unity
objects.

Subscription changes use copy-on-write arrays at lifecycle boundaries. Normal
event raises do not copy the subscriber collection. Session generation clears
stale subscriptions and variable values when a new Play session starts.
Compatible custom asset types are cached through `TypeCache`; Inspector repaint
does not scan the project.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
