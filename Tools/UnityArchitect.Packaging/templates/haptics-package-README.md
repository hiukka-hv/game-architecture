# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.threading@0.1.0-beta.1`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Threading requires UniTask, and Unity Package Manager cannot resolve that Git
dependency transitively. Add the pinned UniTask dependency to the consuming
project's `Packages/manifest.json`; Unity Architect Package Setup validates it
after import.

## Adoption

Create `Unity Architect/Haptics/Config`. In application composition, add
`HapticsModule` and `UnityHapticsModule(config)` after
`UnityMainThreadModule`. In a scene service scope whose parent provides
`IMainThreadDispatcher`, call `services.AddUnityHaptics(config)` instead; this
registers both layers without requiring a scene-owned ModuleCollection.

Resolve `IHapticsService`, synchronize `SetEnabled` with the consuming game's
settings policy, and call `TryPlay` with semantic patterns. The service returns
explicit `Disabled`, `Unsupported`, `RateLimited`, `WrongThread`, or `Failed`
results instead of hiding rejected requests.

The built-in provider uses `Handheld.Vibrate`, reports `Basic` on Android and
iOS players, and reports `Unsupported` in the Editor and on other platforms.
All semantic patterns intentionally produce the same basic vibration. Replace
`IHapticsProvider` with a native or SDK provider when distinct selection,
impact, success, warning, or error feedback is required.

## Editor and device tooling

The config contains only an enable default and a bounded minimum interval, so
its CreateAssetMenu entry and Unity's default Inspector are sufficient. No
custom Editor window is included. Test vibration through a project test script
or an existing Device debug page; the package does not impose a debug shell.

## Validation boundary

Editor Play Mode can validate composition, disabled/unsupported results, and
rate-limit policy but cannot validate vibration. Check capability, system
settings, physical feel, repeated requests, and frame-time impact in a
Development Build on representative Android and iOS devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
