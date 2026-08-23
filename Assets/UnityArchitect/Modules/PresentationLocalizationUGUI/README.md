# Presentation Localization UGUI

Presentation Localization UGUI is the optional TextMeshPro integration between
Presentation text contracts and Localization. It does not change ownership in
either base package.

## Runtime ownership

`UnityLocalizedText` owns one label's localization key, formatting arguments,
and literal override state. It implements `IUiTextContent`, so controls such as
`UGuiActionButtonView` can update copy without referencing Localization.

Place one `UnityLocalizationScope` below each independently owned
`UnityUIScope`. The UI scope discovers the localization participant
automatically, initializes it with `ILocalizationService`, and enters, exits,
and disposes it with the root. No manual participant registration is required.
Nested UI or localization scopes retain the nearest-binding ownership rule.

## Adoption

Install Presentation, Localization, and this integration package. Add
`UnityUIScope` and `UnityLocalizationScope` to a Screen, Popup, or view root,
then add `UnityLocalizedText` beside a TMP label and select a key with its
searchable Inspector. Project prefabs remain responsible for typography,
layout, materials, and locale-aware font choices.

The integration has no Runtime Debug page. Language selection belongs to the
game's Settings workflow so it exercises the real persistence and
`ILocalizationService.SetLocale` path.
