# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.threading@0.1.0-beta.1`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Threading requires UniTask, and Unity Package Manager cannot resolve that Git
dependency transitively. Add the pinned UniTask dependency to the consuming
project's `Packages/manifest.json`; Unity Architect Package Setup validates it
after import.

## Adoption

Create `Unity Architect/Quality/Config`. Use its focused Inspector to define
stable preset IDs, choose Unity quality levels from `Project Settings >
Quality`, set target frame rates, and select whether a change applies expensive
quality work.

In application composition, add `QualityModule` and
`UnityQualityModule(config)` after `UnityMainThreadModule`. In a scene service
scope whose parent provides `IMainThreadDispatcher`, call
`services.AddUnityQuality(config)` instead; this registers both layers exactly
once.

Resolve `IQualityService` and apply stable preset IDs. Do not persist Unity
quality indices: target platforms may strip quality levels and change their
indices. The configured default must remain available in every target build.

## Editor tooling

The package includes a focused `QualityConfig` Inspector. Default preset and
Unity quality-level references use selectors, preset edits use serialized Unity
properties and Undo, mutation is disabled during Play Mode, and validation
reports invalid IDs, duplicates, frame rates, and missing current-project
levels.

## Validation boundary

Editor validation checks the current project and Play Mode can check apply,
unchanged, missing-preset, and wrong-thread results. It cannot prove that every
level survives a platform build or that visible quality changes meet the frame
budget. Profile expensive changes, shader and texture work, thermal behavior,
frame pacing, and worst-frame time in Development Builds on representative
devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
