# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unity.addressables@2.9.1` (resolved by Unity Package Manager).
- A project-level `com.cysharp.unitask` Git dependency. Resolve it through
  **Tools > Unity Architect > Package Setup** after importing this package.

## Adoption

This package provides the `UnityArchitect.Systems.Scene` contracts,
`UnityArchitect.Platforms.Unity.Scene` Addressables adapter, and
`UnityArchitect.Platforms.Unity.Scene.Editor` authoring workflow.

Use **Tools > Unity Architect > Scenes > Scene Catalog** to create, register,
repair, validate, and open catalog scenes. The workflow configures Addressables,
the scene catalog entry, `UnitySceneRoot`, and the selected service scope.

`UnitySceneRoot` drives Core lifecycle participants without requiring MVP. If
MVP is installed, `ViewRoot` implements that contract and can be assigned as a
participant; other presentation frameworks can implement the same contract.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
