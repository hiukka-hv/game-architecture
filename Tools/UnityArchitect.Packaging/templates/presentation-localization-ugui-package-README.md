# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.presentation@0.1.0-beta.2`.
- `com.unityarchitect.localization@0.1.0-beta.7`.
- `com.unity.ugui@2.0.0` for TextMeshPro labels.

## Adoption

Add one `UnityUIScope` and one `UnityLocalizationScope` to each independently
owned Screen, Popup, or view root. `UnityUIScope` discovers and drives the
localization participant automatically; do not register it manually or rely
on component order.

Add `UnityLocalizedText` beside a TMP label and select its key through the
searchable Inspector. The component implements `IUiTextContent`, so controls
such as ActionButton can assign literal text without depending on Localization.
A literal assignment clears the key and arguments, preventing a later locale
refresh from overwriting explicit content.

Nested UI and localization scopes retain nearest-root ownership. Project-owned
prefabs remain responsible for typography, layout, materials, and
locale-specific font choices.

## Validation boundary

Editor tests verify UI-scope discovery, key and argument refresh, literal
override behavior, and the Presentation text contract. Validate final copy,
font rendering, layout expansion, right-to-left behavior, atlas memory, and
worst-frame cost on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
