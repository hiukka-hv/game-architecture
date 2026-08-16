# Changelog

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports semantic haptics contracts, enable/rate-limit policy, config, and the
  main-thread-safe Unity vibration provider.
- Separates application ModuleCollection composition from scene-service
  registration so Domain services are registered exactly once.
- Keeps the Unity assembly available on all platforms while reporting Basic
  only in Android/iOS players and Unsupported elsewhere.
- Declares Core, Threading, and pinned UniTask adoption requirements.
- Uses CreateAssetMenu and the bounded default Inspector instead of adding a
  duplicate Editor window.
