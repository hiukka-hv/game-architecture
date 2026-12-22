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

## Behavior notes

- `UnityLocalizationScope` requires `ILocalizationService` in the container and fails
  `Initialize` with the container's error when the Localization module is not registered.
- `SetLiteralText` replaces the key with plain text; the locale font is applied again on
  the next locale change or `SetLocalizationKey`.
- The integration lives in namespace `UnityArchitect.Platforms.Unity.Localization`
  (the same namespace as the Localization Unity module) but in its own assembly.
- Outside Play mode the Editor writes the key's fallback-locale value into the TMP text, so scenes and prefabs
  show real copy instead of a placeholder (keys with arguments show the raw pattern, such as `Level {0}`). A prefab
  instance follows its prefab asset unless it overrides the key. Saving the localization config (Localization Manager)
  refreshes texts in open scenes and Prefab Mode when a fallback value changed. **Tools > Unity Architect > Localization > Refresh
  Text Previews** updates every prefab under `Assets` at once.
- Rendering never stops at the first broken key: all labels are refreshed and the
  failures are thrown together afterwards.

## Adoption

Install Presentation, Localization, and this integration package. Add
`UnityUIScope` and `UnityLocalizationScope` to a Screen, Popup, or view root,
then add `UnityLocalizedText` beside a TMP label and select a key with its
searchable Inspector. Register one `ILocalizedFontProfileSource` with the scope's
services to give every text without a profile of its own the font for the
current locale; assign a profile on a text only when that text needs other
fonts. Project prefabs remain responsible
for font size, layout, materials, and other typography choices.

The integration has no Runtime Debug page. Language selection belongs to the
game's Settings workflow so it exercises the real persistence and
`ILocalizationService.SetLocale` path.

## Existing-project migration

Open **Tools > Unity Architect > Localization > Migrate Existing UI** to
convert literal TMP labels in an existing project:

1. choose and save the active `LocalizationConfig`; close target scenes and
   their Prefab Mode before scanning;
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

Scan results belong to the selected config and the exact saved asset contents.
Changing config clears the preview. Editing a scanned asset or config requires a
new scan; Apply checks the entire selection before writing and checks again at
each commit. Open target scenes and the active target Prefab Mode are rejected,
even when clean, so saved disk changes cannot diverge from a live editing session.
Save any pending config/asset edits before using this tool.

Apply is a disk migration, not an Undo transaction. Use version control to revert
a successful migration. Before writing, the tool copies every selected asset and
the config to a unique temporary backup directory. On failure it attempts to
restore every attempted write, including the config, and reports the retained
backup directory. If recovery is incomplete, the error identifies the failed
asset; preserve the backups and restore those files before rescanning. Do not
retry blindly. Successful migrations remove their temporary backups. This is
recovery from handled failures, not a guarantee against an Editor/process crash,
a disk failure, or concurrent changes by another process.


## Font profile authoring

Assign the optional **Font Profile** on the UnityLocalizedText Inspector. Leave
it empty to retain the TMP label's font. On the LocalizedFontProfile Inspector,
set **Default Font**, then add a locale-font row and select its locale from
**Locale Source**. This source is the active LocalizationConfig shared with
Localization Manager; it is Editor context and does not add a runtime config
reference to the profile. A unique config can be resolved automatically; when
multiple configs exist without an explicit selection, choose the source first.

Choices come from that config's locale tables. Empty, duplicate and already
assigned choices cannot be selected. Existing missing/ambiguous IDs remain
visible until explicitly repaired; changing the source never rewrites them.
Undo/Redo and project changes refresh the cached choices; **Refresh Locale
Choices** rebuilds the local snapshot explicitly. A menu opened before the
profile or source changes is rejected at commit. The selected ID and font
references remain serialized and Undo-aware.

A localized text takes its locale's font only at runtime, so a prefab saved with
another font looks different in the Editor. **Apply Default Font To Prefabs** on
the profile gives every text in the prefabs of the project that owns the profile
(`Assets/Game/<Project>`, else the profile's folder) the Default Font. A material
named after the old font (`OldFont Outline`) moves to the new font's material
with the same suffix next to the font, otherwise to the font's default material.
It saves through Unity, so run it on a game's prefabs, not on hand-written YAML
prefabs whose file IDs other prefabs override. An agent runs the same code with the
`font.apply` command ([Automation](../../../../Tools/UnityArchitect.Automation/README.md#editor-commands)),
which lists the texts first and changes them only with `apply`, optionally only in the given prefabs.

Font/key authoring and Reuse/Create actions are disabled while entering/running
Play Mode, compiling or importing. Read-only status and navigation remain
available. The runtime profile still falls back to Default Font for an unknown
locale; Editor warnings do not change that compatibility behavior.


### Localization Scope Inspector refresh

Owned Localized Texts is a cached hierarchy count, including inactive text objects
and excluding texts whose nearest localization scope is nested. Hierarchy,
component/prefab, project, Undo/Redo and Play Mode transition events schedule one
deferred recount. Pending work is shown as updating. Closing the Inspector cancels
its callback and subscriptions. Runtime State remains a direct read of the live
scope; the cache does not alter runtime binding registration.

For scripts that bypass Unity change notifications or dirty tracking, use
**Refresh Count** to request a fresh snapshot explicitly. Automatic invalidation
covers the subscribed Editor authoring events; it is not a per-frame deep scan.
