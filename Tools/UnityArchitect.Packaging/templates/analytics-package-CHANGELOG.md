# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.3

- Stops automatic batch retries after a provider failure while retaining the
  queue for an explicit, lifecycle, or later event trigger.
- Releases Variable subscriptions if User Property source construction fails.
- Prevents Analytics Config mutation while the Editor is playing, compiling,
  or updating.

## 0.1.0-beta.2

- Added immutable typed Analytics event requests and one optional shared
  ScriptableObject request channel.
- Added Variable-backed User Property bindings with initial synchronization,
  latest-value coalescing, retry retention, and collection re-enable recovery.
- Added retired-name cleanup for provider values persisted across sessions.
- Added an Analytics Config Inspector for event channel and User Property
  authoring without project-wide scans during repaint.
- Added focused domain and Unity binding tests.

## 0.1.0-beta.1

- Added provider-neutral Analytics contracts and Unity composition.
- Added bounded pre-initialization queueing and drop accounting.
- Added single-flight batch, initialization, and lifecycle-triggered flush.
- Added runtime collection control and immutable default properties.
- Added initialization, flushing, sent, pending, dropped, and error snapshot
  state.
- Added focused Editor tests for queue, retry, toggle, defaults, lifecycle, and
  flush behavior.
