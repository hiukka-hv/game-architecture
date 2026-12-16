# Unity Architect LevelBase

Level-based game template on the core: Gameplay scene and route, level modes and catalogs, missions, pause, result and win flow.

## Install

List the template and everything it needs in `Packages/manifest.json`; Unity does not follow git dependencies:

```json
"com.unityarchitect.core": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.core#upm/core/<version>",
"com.unityarchitect.applovin-max": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.applovin-max#upm/applovin-max/<version>",
"com.unityarchitect.firebase": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.firebase#upm/firebase/<version>",
"com.unityarchitect.levelbase": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.levelbase#upm/levelbase/1.0.0-beta.14"
```

Add UniTask, the AppLovin MAX SDK and the Firebase SDKs (registry `https://hiukka-hv.github.io/unityarchitect-sdk-catalog`).
A game builds its own `Assets/Game/<Project>` from the template's sample and changes the template only through its
`GameFeatureSet`; the template's screens are examples, each game makes its own.
