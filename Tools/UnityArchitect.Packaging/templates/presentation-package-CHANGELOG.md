# Changelog

## 0.1.0-beta.3

- Adds engine-independent Slider and Toggle view contracts with no-notify
  presenter writes and semantic user-change events.

## 0.1.0-beta.2

- Adds the presentation-neutral `IUiTextContent` literal-mutation contract so
  controls do not need to write directly into a renderer or localization
  binding.

## 0.1.0-beta.1

- Exports engine-independent UI contracts and `UnityUIScope` as a standalone
  package.
- Keeps rendering technology, navigation, localization, sensory providers,
  MVP, and game composition outside the base dependency graph.
- Preserves automatic ordered scope lifecycle discovery and nested-scope
  ownership without serialized participant registration.
