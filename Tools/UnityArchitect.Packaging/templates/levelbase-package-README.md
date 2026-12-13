# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release, and the shell package `com.unityarchitect.shell`.
- The Unity Architect packages listed in `package.json`, installed from the same registry.
- UniTask, added by the consumer project.
- TextMesh Pro Essential Resources (`Window > TextMeshPro > Import TMP Essential Resources`).
- The AppLovin MAX and Firebase SDKs the provider packages need, with the project's own SDK keys and
  `google-services` files.

## Adoption

The template is read-only. A game built on it keeps its own work in `Assets/Game/<Project>`: a `GameFeatureSet` there
replaces the template's configs (`GameplayConfig`, the level mode catalog, ads, analytics and remote config) by
supplying its own of the same type. See the template's `LevelBase/README.md`.

After installing or updating, run `Tools > Unity Architect > Sync Addressables`, and put the shell's
`Shell/Bootstrap/Scenes/Bootstrap.unity` first in Build Settings.
