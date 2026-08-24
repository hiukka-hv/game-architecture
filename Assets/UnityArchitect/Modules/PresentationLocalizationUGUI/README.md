# Presentation Localization UGUI

Presentation Localization UGUI is the optional TextMeshPro integration between
Presentation text contracts and Localization. It does not change ownership in
either base package.

## Runtime ownership

`UnityLocalizedText` owns one label's localization key, formatting arguments,
literal override state, and optional locale-aware font profile. It implements
`ILocalizedUiTextContent`, so game presenters and controls can update localized
copy without referencing this UGUI implementation.

`LocalizedFontProfile` maps exact locale identifiers to TMP font assets and
falls back to one required default font. Keep project font assets and the
profile project-owned; the reusable integration owns only selection and
validation behavior.

Place one `UnityLocalizationScope` below each independently owned
`UnityUIScope`. The UI scope discovers the localization participant
automatically, initializes it with `ILocalizationService`, and enters, exits,
and disposes it with the root. No manual participant registration is required.
Nested UI or localization scopes retain the nearest-binding ownership rule.

Every localized text object owns its own `UnityLocalizedText`, including text
inside a deeply nested prefab. The binding connects directly to the nearest
`UnityLocalizationScope`; a button, row, popup, or other intermediate prefab
must not relay localization ownership. Composite controls reference the nested
binding through `IUiTextContent` or `ILocalizedUiTextContent`, so Presentation
keeps no hard dependency on Localization while parent prefab variants can still
override the nested text's key.

## Adoption

Install Presentation, Localization, and this integration package. Add
`UnityUIScope` and `UnityLocalizationScope` to a Screen, Popup, or view root,
then add `UnityLocalizedText` beside a TMP label and select a key with its
searchable Inspector. Assign a `LocalizedFontProfile` when the supported
scripts require different primary fonts. Project prefabs remain responsible
for font size, layout, materials, and other typography choices.

The integration has no Runtime Debug page. Language selection belongs to the
game's Settings workflow so it exercises the real persistence and
`ILocalizationService.SetLocale` path.

## Existing-project migration

Open **Tools > Unity Architect > Localization > Migrate Existing UI** to
convert literal TMP labels in an existing project:

1. choose the active `LocalizationConfig`;
2. use **Add Entire Assets** for a complete project migration, or select
   project-owned folders, prefabs, and scenes and use **Add Selected Assets**;
3. run **Scan and Build Preview**, then use the summary, search, and status
   filter to review every proposed binding and dotted key;
4. use **Select Ready** or choose individual rows, resolve items marked for
   review, and leave blocked dynamic/conflicting rows for a presenter decision;
5. apply the selected bindings, translate missing locale values in
   Localization Manager, and run validation.

The operation is scoped and idempotent. It adds the current literal only to the
fallback locale, leaves other locales missing for explicit translation, reuses
an existing key when its fallback text matches, and never overwrites an
existing value. The window scans only after an explicit action and renders a
cached candidate snapshot, so repaint never performs project discovery.
Package and vendor content is excluded unless it is copied under a selected
project-owned `Assets` path. Formatted/dynamic text remains a manual presenter
decision because the tool cannot infer argument semantics.
