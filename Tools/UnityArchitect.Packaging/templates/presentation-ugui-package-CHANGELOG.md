# Changelog

## [{{VERSION}}]

- `UGuiToggleVisualStateView`: an image binding without a Disabled entry keeps its On/Off art while disabled, so a
  Toggle or Switch no longer falls back to its default sprite while a popup or screen shows or closes.
- `UGuiTextStyle` and `UGuiTextStyleBinding` replace `UGuiTextOutline`: a text keeps its style's material
  preset for whichever font it has, so outlines are shared presets that survive a localized font swap.

## 0.1.0-beta.7

- `UGuiTextOutline` keeps a TMP outline on a text and applies it again after every font or material change.

## 0.1.0-beta.5

- Declares the Logging dependency required by the UGUI Presentation assembly.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.3

- Adds native Unity Slider and Toggle adapters with no-notify presenter writes,
  single semantic user-change forwarding, and automatic listener ownership.

## 0.1.0-beta.2

- Adds `UGuiTextContent` as the default UGUI literal-text implementation.
- Makes ActionButton delegate label mutation through `IUiTextContent` when one
  is present while preserving direct TMP behavior for existing prefabs.

## 0.1.0-beta.1

- Exports UGUI ActionButton, motion, sensory-feedback, loading, and safe-area
  adapters separately from Presentation contracts and lifecycle ownership.
- Declares Presentation base and Unity UI dependencies explicitly.
- Includes the focused Presentation Editor test assembly without adding UGUI
  to the base package.
