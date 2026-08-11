# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.

Events has no external package requirement and owns no configuration asset.

## Adoption

Add `EventModule` to application or scoped composition and resolve `IEventBus`.
Messages are ordinary C# values. Subscribe with an optional priority, retain
the returned `IEventSubscription`, and dispose it when the subscriber's scope
ends.

`Publish` is synchronous on the calling thread. Higher priorities run first;
equal priorities keep subscription order. Marshal through the main-thread
dispatcher before publishing when handlers access Unity objects.

Dispatch uses a stable snapshot. New subscriptions begin on the next publish,
a subscription disposed before its turn is skipped, and nested publish is
allowed. Every active handler is attempted before failures are rethrown in one
`AggregateException`.

## Tooling

Events is zero-configuration infrastructure and intentionally has no Editor
tool. Active subscriptions exist only at runtime; generic payload capture would
add retention and allocation to normal dispatch. Add narrowly scoped counters
to a consuming game's Runtime Debug shell only when recurring QA work needs
them.

## Validation boundary

Compilation validates API and assembly compatibility. Verify priority, equal
ordering, disposal during publish, nested publish, exception aggregation,
thread ownership, and scope cleanup in focused tests or Play Mode.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
