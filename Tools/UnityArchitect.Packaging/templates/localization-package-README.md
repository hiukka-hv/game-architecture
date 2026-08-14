# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unity.ugui@2.0.0` for TextMeshPro localization bindings.
- UnityWebRequest built-in module `1.0.0` for the optional Editor translation
  workflow.

Localization has no external consumer package requirement. Runtime lookup and
locale switching do not call Google or require network access.

## Adoption

Open `Tools > Unity Architect > Localization > Localization Manager`. Select an
existing `LocalizationConfig` or create one at a project-owned asset path. The
Languages tab defines every locale available to the app, selects the default
and fallback locales. Locale codes are read-only after creation; remove and add
the language again if its identity was incorrect. Drag language rows into the
order the app should present; `ILocalizationService.AvailableLocales` preserves
that config order.
Use `Add Language` to search by readable language name or locale code. Use the
separate custom-locale field only for a project-specific code or regional
variant that is absent from the picker; custom codes may not be accepted by
Google Translation.
The Text & Keys tab keeps a searchable key list beside compact values for
every configured language. Missing non-fallback values are edited directly—no
separate Add Translation step—and remain runtime fallback values while empty.
Language roles and fallback details are available from the locale tooltip
without widening each row. Add, rename, and remove keys there, then save
explicitly.

Manager and Inspector key lists use the same consistent rows. A selected key
has a check mark, accent bar, and highlight, while its fallback copy remains
visible below the key. Serialized key pickers keep `None` as a distinct first
choice instead of encoding selection through different button styles.

## TextMeshPro bindings

Add `UnityLocalizedText` beside a TMP Text component and choose its key through
the searchable Inspector picker. The picker shows `None`, validates missing
keys, previews fallback copy, opens the selected key in Localization Manager,
and can create a key from the current TMP text. If the same fallback copy is
already registered, reuse the existing key instead of creating a duplicate.
Localization Manager's selected config is the active Inspector authoring
config. With multiple configs, select the intended one before assigning keys.

Add one `UnityLocalizationScope` to each independently owned Screen, Popup, or
view root and register that component with the owner's scope lifecycle. It
resolves `ILocalizationService` once and updates its nearest localized texts,
including inactive children; nested scopes retain independent ownership. For a
formatted key such as `loading.progress = Loading {0}/{1}`, pass only the
changing values:

```csharp
localizedProgressText.SetArguments(current, total);
```

Any serialized string can opt into the same picker with
`[SerializeField, LocalizationKey]`. The package does not add an MVP, Scene, or
UI Navigation dependency; those composition owners only initialize the generic
`IScopeLifecycleParticipant`. Serialized fields retain the selected key value;
Manager rename/removal warns that project references are not rewritten, and
Inspectors highlight any resulting missing key.

Register the config once in application composition:

```csharp
builder.Modules.Add(new UnityLocalizationModule(localizationConfig));
```

Resolve `ILocalizationService` for `Get`, `TryGet`, `Format`, locale discovery,
and `SetLocale`. Missing values resolve through the configured fallback locale.
The package does not own a Settings system; persist and synchronize the chosen
language in the Game layer.

`LocaleChanged` runs synchronously on the thread that calls `SetLocale`. Call
it from the Unity main thread when subscribers update Unity objects.

## Localization Manager

The Manager creates and renames locales, changes keys across every locale,
edits values, displays intentional fallback entries, validates coverage, and
applies asset changes with Unity Undo. Removing keys/locales requires
confirmation, and unsaved changes are protected when reloading, changing
assets, or closing the window. Mutating operations are disabled during Play
Mode, compilation, and asset updates. The LocalizationConfig Inspector is a
read-only summary so raw per-locale edits cannot desynchronize shared keys.

CSV uses the long-form schema `key,locale,value`. Export preserves multiline,
comma, quote, and empty values. Import always creates a preview and supports
merge-missing or explicit overwrite. Updates and new rows are shown separately;
exclude unwanted rows, select all rows again when needed, then use
`Apply All Selected` to apply the remaining preview in one operation. Merge
Missing fills absent and empty values; explicit overwrite also previews changed
non-empty values. Invalid duplicates and missing fallback coverage block apply.
CSV and Google Cloud configuration live in the Tools tab. Credential status is
shown as Session or Environment without displaying the environment-variable
name in the main form; hover `Environment API Key` to see the optional variable
name.

## Font coverage

The Fonts tab checks the project's real localized strings against a
project-owned TMP primary font and ordered fallback list. Create one
Editor-only `LocalizationFontCoverageProfile` for the active config, assign the
fonts, then use `Check All Languages`. Results are grouped by locale and include
missing Unicode code points plus affected keys. Add characters generated only
at runtime—such as player-name alphabets—to `Extra Runtime Characters`.

`Apply Fallbacks` is an explicit, Undo-aware, duplicate-safe operation on the
primary TMP font; the package never changes global TMP settings silently.
`Check All Languages` creates one deduplicated Unicode set from every key and
locale plus `Extra Runtime Characters`. It adds only missing glyphs to
configured Dynamic fonts, records Undo, and saves only assets whose character
tables changed. Repeated checks do not duplicate glyphs. Static fonts remain
read-only: use `Export Character Set` to regenerate their release atlas, or
create a Dynamic TMP font from a project-owned `.ttf`/`.otf` for development
testing. Build blocking is opt-in per profile. The package does not download or
bundle fonts, and device QA remains responsible for visual quality, layout
expansion, right-to-left behavior, atlas memory, and worst-frame cost.

## Google Cloud translation

Google translation is optional Editor tooling. It uses Cloud Translation Basic
v2, shows the string and character estimate before sending, batches requests,
and keeps results as a preview until explicitly applied. Each selected key can
translate from the configured source language into all other app languages.
Translate All always fills only absent and empty values without overwriting
reviewed translations. Apply rechecks current values, so a manual translation
entered while the request or preview is open is preserved. Composite-format
placeholder changes such as losing `{0}` are blocked.

The compact Google panel shows the effective credential source without
revealing environment credentials. A session key overrides the
`UNITYARCHITECT_GOOGLE_TRANSLATE_API_KEY` environment value and can be cleared
without modifying that environment value. Credentials remain collapsed after
configuration; `Setup` opens Google's official documentation.

Provide a restricted API key through the Editor session field or the
`UNITYARCHITECT_GOOGLE_TRANSLATE_API_KEY` environment variable. The key is not
serialized into the localization asset or project and is sent through the
`X-Goog-Api-Key` header. Enable the Cloud Translation API and billing in the
owning Google Cloud project, restrict the key to that API, and configure quotas
appropriate for the project budget.
Use the `Google Cloud Translation Setup` button for Google's official project,
billing, API, credential, and quota setup documentation.

## Validation boundary

Editor validation proves config structure, configured font/glyph coverage, CSV
structure, placeholder preservation, and package compilation. Review
machine-translated text with native-language QA. Validate font appearance,
pluralization, layout expansion, right-to-left behavior, and memory footprint
in target-device builds. Large catalogs should use a separate asynchronous table provider with
explicit loading and release ownership.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
