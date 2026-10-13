# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Extracts TextMeshPro bindings and their focused Inspectors from the base
  Localization runtime into an optional Presentation integration package.
- Makes `UnityLocalizedText` implement `IUiTextContent` while preserving its
  serialized script identity, localization key, arguments, and literal
  override behavior.
- Makes `UnityLocalizationScope` an automatically discovered
  `IUiScopeParticipant`, so one `UnityUIScope` owns the complete root lifecycle
  without manual registration.
- Includes focused Editor tests and searchable localization-key authoring.
