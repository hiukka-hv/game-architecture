# Unity Architect Core

The application core every game installs: dependency injection, modules (save, audio, ads and analytics contracts, UI navigation, level flow and more) and the shell (Bootstrap, Splash, Loading, Menu and Persistent scenes, startup flow, popups and settings).

## Install

Add every Unity Architect package the game uses to `Packages/manifest.json` as a git URL; Unity does not follow git
dependencies by itself, so a game lists the core too:

```json
"com.unityarchitect.core": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.core#upm/core/1.0.0-beta.76"
```

Access to the `hiukka-hv/game-architecture` repository is what grants access to the package.

Also add UniTask (`https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11`) and import
TextMesh Pro Essential Resources. The core is read-only: a game changes it through its own `Assets/Game/<Project>`
folder and a `GameFeatureSet`. After installing or updating, run `Tools > Unity Architect > Sync Addressables` and put
`Shell/Bootstrap/Scenes/Bootstrap.unity` first in Build Settings.

## Reusable parts

Tabs, a page carousel, pack offers, reward counters, tutorial steps and more are ready to use. Look in
[Reusable Parts](https://github.com/hiukka-hv/game-architecture/blob/main/Documentation/ReusableParts.md) before
writing one.
