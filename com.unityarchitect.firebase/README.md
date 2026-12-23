# Unity Architect Firebase

Firebase integration, analytics and remote config providers for Unity Architect.

## Install

Add every Unity Architect package the game uses to `Packages/manifest.json` as a git URL; Unity does not follow git
dependencies by itself, so a game lists the core too:

```json
"com.unityarchitect.firebase": "https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.firebase#upm/firebase/1.0.0-beta.4"
```

Access to the `hiukka-hv/game-architecture` repository is what grants access to the package.

It needs `com.unityarchitect.core` and the Firebase SDKs (`com.google.firebase.app`, `.analytics`, `.remote-config`) from the scoped registry `https://hiukka-hv.github.io/unityarchitect-sdk-catalog`. A game turns the provider on by listing its configs in its
feature set.

## Android manifest

The build writes Firebase's consent defaults (all off) into the Android manifest Unity generates, so a game needs no
Firebase lines of its own. Without a custom manifest Unity's own is used. With **Player Settings > Publishing
Settings > Custom Main Manifest**, `Assets/Plugins/Android/AndroidManifest.xml` stays as Unity made it: its template
lists both `UnityPlayerActivity` and `UnityPlayerGameActivity` as launchers, and the generated copy keeps only the one
**Application Entry** picks. The build stops when no single launcher is left, such as with both entries ticked.
