# Localization

Localization provides immutable locale tables, deterministic fallback lookup,
runtime locale switching, and culture-aware composite formatting without an
engine dependency.

## Composition

Register `LocalizationModule` with prebuilt tables, or create a
`LocalizationConfig` and install it from the project's Persistent scene. The
Game installer depends on Settings and keeps `GameSettings.LanguageCode`
synchronized with the service.

Every key used by any locale must exist in the configured fallback locale.
Other locales may omit a value and resolve it from that fallback table.

## Runtime behavior

- Locale tables and cultures are resolved once during service construction.
- `Get`, `TryGet`, and `Format` read one immutable locale state, so a concurrent
  switch cannot mix text from one locale with culture from another.
- Hot lookups are lock-free and do not allocate for valid, already-trimmed
  keys. `Format` still follows normal `params object[]` and value-boxing costs.
- Locale changes publish in commit order. Concurrent and re-entrant switches
  are queued, and every subscriber is attempted before the first callback
  failure is rethrown.
- Unknown Settings locale values are repaired to the configured fallback
  locale, not an incidental previously selected locale.

Locale callbacks run on the thread that owns the active notification drain.
The domain module does not marshal work to Unity's main thread; project code
that modifies Unity objects must switch to the main thread when necessary.

## Authoring and debug

The existing Inspector validates locale uniqueness, key uniqueness, fallback
coverage, and displays per-locale coverage. Runtime Debug keeps lookup and
format diagnostics. Language mutation belongs to Settings Debug so the real
settings, localization, and persistence path is exercised together.

## Scale boundary

This core implementation eagerly constructs configured tables and is suitable
when the supported locale set fits the project's startup memory budget. Large
catalogs that require Addressable or on-demand locale loading should use a
separate asynchronous table-provider extension with explicit preload,
cancellation, ownership, and release semantics; it should not change this
synchronous lookup contract implicitly.
