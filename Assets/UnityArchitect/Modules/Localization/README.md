# Localization

Localization provides immutable locale tables, deterministic fallback lookup,
runtime locale switching, and culture-aware composite formatting without an
engine dependency.

## Composition

Register `LocalizationModule` with prebuilt tables, or create a
`LocalizationConfig` and register `UnityLocalizationModule` in the application
composition root:

```csharp
builder.Modules.Add(new UnityLocalizationModule(localizationConfig));
```

Localization does not depend on a project Settings system. A consuming game
may synchronize its own language preference with `ILocalizationService`, but
that policy and persistence remain in the Game layer.

Every key used by any locale must exist in the configured fallback locale.
Other locales may omit a value and resolve it from that fallback table.

## Runtime behavior

- Each table's culture is resolved when the table is registered. Tables can be added or replaced later through
  `ILocalizationCatalog.AddOrReplaceTable` (downloaded language packs, hot updates); a lookup reads one snapshot, so it
  never mixes two tables.
- Lookup order: current locale, its language (`pt-BR` then `pt`), then the fallback locale. Regional fallback is
  always on.
- `Get`, `TryGet`, and `Format` read one immutable locale state, so a concurrent
  switch cannot mix text from one locale with culture from another.
- Hot lookups are lock-free and do not allocate for valid, already-trimmed
  keys. `Format` still follows normal `params object[]` and value-boxing costs.
- Locale changes publish in commit order. Concurrent and re-entrant switches
  are queued. A failing subscriber is reported through `SafeEventInvoker` and never fails `SetLocale`, since the
  locale has already changed; the other subscribers still run.
- Replacing the table of the current locale raises `LocaleChanged` so text refreshes.
- `ILocalizationCatalog.GetDisplayName(locale)` gives the name for a language picker: the table's optional
  `DisplayName`, else the culture's native name, else the locale code.
- Register an `ILocalizationMissingKeyObserver` to be told once per key when no locale has a value (for logging).
  Observer failures never change lookup results.
- Unknown Settings locale values are repaired to the configured fallback
  locale, not an incidental previously selected locale.

Locale callbacks run on the thread that owns the active notification drain.
The domain module does not marshal work to Unity's main thread; project code
that modifies Unity objects must switch to the main thread when necessary.

## Authoring and debug

The Localization Manager separates Languages, Text & Keys, Tools, and Fonts
workflows. A searchable picker adds standard languages by
readable name and locale code, while an explicit custom-locale path remains
available for project-defined variants. Language setup owns the runtime locale
list plus the default and fallback choices. Locale codes are immutable after
creation; remove and add a language again when its identity was incorrect.
Languages can be dragged into the project-owned display order, and
`ILocalizationService.AvailableLocales` preserves that config order for a game
language selector. The translation workspace follows the same order, keeps
keys aligned across locales, and shows a compact editable value for every
configured language without a separate add-entry step. Locale roles and
missing fallback details remain available as tooltips instead of consuming row
space. Leaving a non-fallback value empty preserves runtime fallback rather
than serializing an empty override. Google Cloud can preview one key into every
configured target language, filling missing values without overwriting
reviewed translations. Translate All has no overwrite mode: it only targets
missing or empty values, and applying a preview rechecks the current document
so a translation entered manually after the request started is preserved. The
Tools tab links directly to Google's official Cloud Translation
setup documentation.

Key lists use one consistent row layout in both Localization Manager and
Inspector pickers. The selected key has an explicit check mark, accent bar, and
highlight; every key also shows its fallback copy underneath. `None` remains a
separate first option in serialized key pickers, so selection state no longer
depends on subtle differences between Unity button styles.

The Fonts tab keeps font ownership in the consuming game while making glyph
coverage repeatable. Create one Editor-only coverage profile for a
`LocalizationConfig`, assign the TMP primary font plus a short ordered fallback
chain, and run `Check All Languages`. The report checks the real configured
strings per locale, lists missing Unicode code points and affected keys, and
accepts extra runtime-generated characters that cannot be discovered from the
tables. `Apply Fallbacks` explicitly updates the primary TMP font with Undo and
deduplication; it is never done silently. `Check All Languages` deduplicates
every Unicode value across all keys/locales and `Extra Runtime Characters`,
then adds only missing glyphs to configured Dynamic fonts with Undo. Repeated
checks add nothing when the chain is already current. Static fonts remain
read-only and must be regenerated from the exported character set when glyphs
are missing. The same workflow can create a Dynamic TMP font asset from a
project-owned `.ttf`/`.otf` for development testing. Build blocking is opt-in
per profile. The build check asks a Dynamic font to add each glyph from its source
font, as it would at runtime, so an empty Dynamic font (as shipped in a package or cleared on build) passes when
its source covers the text. No font is downloaded, bundled, or selected on the game's behalf,
and target-device layout and rendering still require QA.

TextMeshPro UI binding is owned by the optional
`com.unityarchitect.presentation.localization.ugui` integration package.
That package preserves `UnityLocalizedText` key authoring and formatting while
making it an `IUiTextContent`, and makes `UnityLocalizationScope` an
automatically discovered participant below the root `UnityUIScope`.
Localization runtime services therefore do not own UI-root lifecycle policy.

For other serialized project fields, `[SerializeField, LocalizationKey]`
provides the same searchable key selector. Runtime code may continue using the
existing string-key service API. Inspector references currently store the key
value rather than a stable generated identifier, so Manager rename/removal asks
for confirmation and missing references are highlighted instead of silently
rewriting project assets.

CSV import shows updates and new values separately. Individual rows can be
excluded, selected again in bulk, and validated before all selected changes
are applied in one operation. Merge Missing treats both absent entries and
existing empty values as missing.
Google translation also remains an explicit preview, and all in-memory edits
remain unsaved until `Save Changes`. Reloading, changing assets, or closing the
Manager protects unsaved work. The focused Inspector is read-only apart from
opening the Manager and validation, preventing raw per-locale edits from
desynchronizing shared keys.

The package does not add Runtime Debug. A game that owns a language setting
should expose mutation through its existing Settings Debug workflow so the
real settings, localization, and persistence path is exercised together.

## Language picker example

```csharp
ILocalizationService localization = services.GetRequiredService<ILocalizationService>();
ILocalizationCatalog catalog = services.GetRequiredService<ILocalizationCatalog>();

// First launch: the closest locale to the device language, else the fallback.
localization.SetLocale(DeviceLocale.Resolve(localization.AvailableLocales, localization.FallbackLocale));

// Picker rows: locale code plus the name to show (for example "vi" -> "Tiếng Việt").
foreach (string locale in localization.AvailableLocales)
{
    AddRow(locale, catalog.GetDisplayName(locale));
}
```

Set `displayName` on a locale in the config to override the culture's native name.

## Scale boundary

This core implementation eagerly constructs configured tables and is suitable
when the supported locale set fits the project's startup memory budget. Large
catalogs that require Addressable or on-demand locale loading should use a
separate asynchronous table-provider extension with explicit preload,
cancellation, ownership, and release semantics; it should not change this
synchronous lookup contract implicitly.

## Delayed key selection

The key picker uses the Localization Manager's active authoring configuration.
Selection revalidates that active config, its inline serialized locale tables,
current key membership and every target before writing. Changed config/table
data or a reordered target collection requires reopening the picker; an invalid
selection leaves stored values intact. Valid selection supports Undo. This
authoring context does not infer the consumer's runtime service scope.


### Editor owner selection

The active configuration is stored by GUID in project-scoped Editor preferences. A missing or explicitly cleared selection stays unassigned; select another config explicitly to repair it. FindFirstConfig retains its public signature but returns a config only when discovery is unambiguous. The Manager does not bypass the active selection with a first-asset fallback.


### Inspector summary refresh

The Localization Config Inspector caches locale coverage, key counts and error
messages. Stable drawing reuses that snapshot. Selected-asset dirty versions,
project changes and Undo/Redo schedule one deferred refresh; pending work is shown
as updating. Validate Localization explicitly refreshes before validating. Closing
the Inspector removes its subscriptions and cancels pending work. This changes
Editor computation only; locale IDs, values and runtime tables are unchanged.

For scripts that bypass Unity change notifications or dirty tracking, use
**Validate Localization** to request a fresh snapshot explicitly. Automatic invalidation
covers the subscribed Editor authoring events; it is not a per-frame deep scan.
