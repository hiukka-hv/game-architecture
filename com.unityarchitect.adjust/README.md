# Unity Architect Adjust

Adjust attribution for Unity Architect: mapped events, ad revenue, attribution user properties and purchase revenue.

## Install

Add every Unity Architect package the game uses to `Packages/manifest.json` as a git URL; Unity does not follow git
dependencies by itself, so a game lists the core too:

```json
"com.unityarchitect.adjust": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.adjust#upm/adjust/1.0.0-beta.10"
```

It needs `com.unityarchitect.core` and the Adjust SDK 5.8:

```json
"com.adjust.sdk": "https://github.com/adjust/unity_sdk.git?path=Assets/Adjust#v5.8.0"
```

Setup: copy the sample configs from `Configs/` (Game Setup lists them) or create an Adjust Config, add the Adjust Services installer to the Persistent scene, and list the Adjust
analytics provider in a composite analytics provider next to Firebase. The SDK's own `Assets/Adjust/Resources/AdjustSettings.asset` is created
when the project opens. See `Adjust/Runtime/README.md`.
