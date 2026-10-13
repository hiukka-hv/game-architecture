# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Moves `UnityLocalizedText`, `UnityLocalizationScope`, and their focused
  Inspectors into the optional Presentation Localization UGUI integration
  package while preserving their script GUIDs and public namespaces.
- Removes TextMeshPro from the base Localization runtime assembly; TMP remains
  an Editor-only dependency for the existing font-coverage workflow.
- Makes `Check All Languages` deduplicate Unicode across every key, locale, and
  extra runtime character, then populate only missing glyphs into configured
  Dynamic TMP fonts with Undo and dirty-asset detection; repeated checks add no
  duplicate glyphs while Static font assets remain read-only.
- Shows Static/Dynamic mode in the configured font chain and gives distinct
  guidance when a Static atlas is incomplete or a Dynamic source font cannot
  supply a requested glyph.
- Clarifies Manager and Inspector key selection with consistent two-line rows,
  visible fallback copy, and an explicit selected check/highlight instead of
  mixing unrelated Unity button styles.
- Adds an Editor-only font coverage profile and Fonts workflow that checks real
  localized strings by locale, reports missing Unicode glyphs and affected
  keys, accepts extra runtime character sets, and can optionally block builds.
- Adds explicit Undo-aware TMP fallback application, static-atlas character-set
  export, development Dynamic TMP font creation, and focused
  `UnityLocalizedText` coverage warnings without bundling or downloading fonts.
- Reworks Localization Manager into focused Languages, Text & Keys, and Tools
  tabs with per-config remembered authoring state.
- Adds a searchable language picker with readable names, standard locale
  codes, duplicate filtering, and an explicit custom-locale fallback.
- Simplifies language rows to immutable locale identity, default/fallback
  selection, and removal; every language now appears directly as a compact
  editable value for each key without an Add Translation step.
- Adds draggable language ordering, preserves that order in runtime
  `AvailableLocales`, and compacts translation rows by moving role/fallback
  details into tooltips.
- Expands CSV preview into removable per-row updates and additions with reset,
  select-all recovery, selected-change validation, and one-step bulk apply;
  merge-missing now also fills existing empty values.
- Adds a scalable key list/detail workflow, multiline values, confirmed
  destructive operations, unsaved-change protection, and a read-only config
  Inspector summary.
- Adds per-key Translate All Languages previews and treats empty target values
  as missing without ever overwriting reviewed translations, including values
  entered manually while a preview is open; links to Google's official setup
  documentation from the Manager.
- Adds searchable Inspector localization-key fields, TMP Text bindings, key
  creation/reuse from current fallback copy, and focused Manager navigation.
- Adds lifecycle-owned `UnityLocalizationScope` refresh for active, inactive,
  nested, and dynamically registered localized texts without depending on MVP,
  Scene, or UI Navigation assemblies.
- Compacts Google Translation setup and distinguishes session credentials from
  environment credentials without exposing, clearing, or placing the raw
  environment-variable name in the main form.
- Exports immutable locale tables, fallback lookup, culture-aware formatting,
  ordered locale notifications, and config-driven composition.
- Adds `UnityLocalizationModule` for one-line registration from a
  `LocalizationConfig`.
- Adds Localization Manager locale/key/value authoring with validation, Undo,
  Play Mode guards, and project-owned asset creation.
- Adds long-form CSV import/export with preview, merge and explicit overwrite
  policies, duplicate detection, and fallback coverage validation.
- Adds optional reviewed Google Cloud Translation Basic v2 authoring with
  request estimates, bounded batches, session-only credentials, and composite
  placeholder protection.
- Keeps Settings synchronization, language persistence, UI refresh policy,
  fonts, and game-specific Runtime Debug in the consuming Game layer.
- Declares Core, UGUI/TextMeshPro, and the built-in UnityWebRequest module; adds
  no separately managed external consumer package requirement.
