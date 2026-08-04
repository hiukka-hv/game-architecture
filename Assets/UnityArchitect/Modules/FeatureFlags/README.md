# Feature Flags

Feature Flags provides a small engine-independent registry for runtime feature
decisions. Values resolve in this order:

1. local override;
2. remote value;
3. configured default;
4. the fallback passed to `IsEnabled` when the key is unknown.

## Composition

Register `FeatureFlagModule` in engine-independent composition, or create a
`FeatureFlagConfig` and install it through the project's Persistent scene.
Feature Flags has no Unity host and no lifecycle work of its own.

Project-specific providers should translate their payload into a complete
dictionary and call `ApplyRemote`. Passing `clearMissing: true` makes the
payload authoritative: remote values absent from the new payload are removed,
while defaults and local overrides remain intact.

## Runtime behavior

- Reads and mutations are thread-safe.
- Mutations are committed before `Changed` is raised.
- Batch notifications are ordered by ordinal key.
- Concurrent and re-entrant mutations are published in commit order.
- Callbacks run on the thread that owns the active notification drain. The
  module does not marshal callbacks to Unity's main thread.
- A callback failure is rethrown after already-queued notifications have been
  drained, so the registry cannot remain stuck in a partially published state.

Use `GetAll` for diagnostics and infrequent inspection. It intentionally
returns a sorted snapshot and allocates; hot gameplay paths should use
`IsEnabled` or `TryGet`.

## Remote Config and cancellation

The project GameFlow refresh step applies cached/default values after a normal
provider failure so its configured failure policy can decide whether startup
continues. Caller cancellation is different: it propagates before Feature
Flags are synchronized and must not create new observable flag state.

## Authoring and debug

`FeatureFlagConfig` validates empty and duplicate trimmed keys. Its existing
Inspector supports filtering and authoring defaults. Runtime Debug exposes the
effective/default/remote/override layers for recurring device QA; it is not a
production control surface.
