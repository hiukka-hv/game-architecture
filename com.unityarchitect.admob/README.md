# Unity Architect AdMob

Google Mobile Ads (AdMob) advertising provider for Unity Architect.

## Install

Add every Unity Architect package the game uses to `Packages/manifest.json` as a git URL; Unity does not follow git
dependencies by itself, so a game lists the core too:

```json
"com.unityarchitect.admob": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.admob#upm/admob/1.0.0-beta.2"
```

Access to the `hiukka-hv/game-architecture` repository is what grants access to the package.

It needs `com.unityarchitect.core` and the Google Mobile Ads SDK. A game turns the provider on by listing its configs in its
feature set.
