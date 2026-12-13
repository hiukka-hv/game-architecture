# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- The Unity Architect packages listed in `package.json`, installed from the same registry.
- UniTask, added by the consumer project.
- TextMesh Pro Essential Resources (`Window > TextMeshPro > Import TMP Essential Resources`). The shell's fonts and
  text prefabs use its SDF shader and fallback font.

## Adoption

The shell is read-only. A game changes it only through its own project folder, `Assets/Game/<Project>`: a
`GameFeatureSet` in that folder's `Resources/GameFeatures` adds installers, scenes, routes, popups and configs, and
replaces the shell's Splash, Loading, Menu and fonts where it supplies its own. Removing a part of the game falls
back to the shell's version. See the shell's `Shell/README.md` and the repository's `Documentation/Templates.md`.

After installing or updating, run `Tools > Unity Architect > Sync Addressables`, and put the shell's
`Shell/Bootstrap/Scenes/Bootstrap.unity` first in Build Settings.

## Ads, analytics and remote config

The shell ships with no advertising, analytics or remote config provider, so it needs no third-party SDK. Without
one, Advertising and Analytics are not installed and Remote Config serves its defaults. A game that uses a provider
installs its package (for example `com.unityarchitect.advertising.applovin-max` or
`com.unityarchitect.analytics.firebase`) and lists the configs in its feature set: an `AdvertisingConfiguration`, an
analytics provider factory, or a `RemoteConfigConfig` whose source is the provider's.
