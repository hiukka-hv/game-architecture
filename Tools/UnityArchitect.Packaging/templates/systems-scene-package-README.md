# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.

## Adoption

This is a zero-configuration, engine-independent package. It provides the
`UnityArchitect.Systems.Scene` contracts and lifecycle state machine but does
not load Unity scenes by itself.

Register `SceneModule` only after composition provides an `ISceneLoader` and a
`SceneRegistry`. Import the separate Unity Scene adapter when the project needs
Addressable Unity scene loading and scene-scoped Unity services.

The package intentionally contains no Unity adapter, Editor tooling,
Addressables dependency, UniTask dependency, or external package requirement.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
