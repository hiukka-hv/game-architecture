# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.2

- Added logical-to-provider key mapping with optional Android and iOS
  overrides while keeping snapshots and cache provider-neutral.
- Added validated, normalized JSON values across defaults, cache, typed
  getters, Firebase conversion, and optional StringVariable output.
- Reworked Remote Config Manager around a setup summary, compact value list,
  selected-value details, typed editors, and explicit Variable output state.
- Added optional cache composition, shared `[SaveKey]` authoring, confirmed
  removal, filtered-safe drag reorder, and Inspector-to-Manager navigation.

## 0.1.0-beta.1

- Added provider-neutral typed defaults, immutable snapshots, cache fallback,
  serialized refreshes, cancellation-safe commit boundaries, and typed getters.
- Added Scriptable Variable outputs with main-thread application.
- Added cached Remote Config Manager, provider discovery/creation, key picker,
  validation, and focused EditMode tests.
