# Haptics

Haptics exposes semantic feedback requests without coupling game code to a
mobile SDK. The Systems assembly owns the contract and enable policy. The Unity
adapter owns device calls, main-thread enforcement, and rate limiting.

## Composition

Create `Unity Architect/Haptics/Config`. For application composition, add
`HapticsModule` and `UnityHapticsModule(config)` after
`UnityMainThreadModule`. Their declared dependencies provide deterministic
ordering without relying on hierarchy or Inspector component order.

For a scene service scope whose parent already provides
`IMainThreadDispatcher`, call `services.AddUnityHaptics(config)`. This focused
extension registers both the provider and engine-independent service because a
scene service collection does not own an application `ModuleCollection`.

Resolve `IHapticsService` and call `TryPlay` with a semantic pattern. The Core
game's `HapticsServiceInstaller` uses the scene-service path and synchronizes
`GameSettings.VibrationEnabled`; consuming projects may implement an equivalent
settings policy without coupling the reusable package to Game settings.

No scene is modified automatically. The default provider uses
`Handheld.Vibrate`, reports only `Basic` capability on Android and iOS players,
and reports `Unsupported` in the Editor and on other platforms. The assembly
remains available on every platform so shared game code continues to compile.
It deliberately does not pretend that `Light`, `Heavy`, or result patterns feel
different on hardware. A native or SDK provider can implement
`IHapticsProvider` later while keeping all gameplay calls unchanged.

The config has only an enable default and a bounded minimum interval, so its
`CreateAssetMenu` entry and Unity's default Inspector are the complete authoring
workflow. A custom Editor window would duplicate two clear fields. Runtime
device testing belongs in a project test script or an existing Device debug
page rather than a package-owned debug shell.

## Runtime behavior

- `TryPlay` validates the pattern before observing or mutating state.
- Disabled, unsupported, rate-limited, wrong-thread, and failed calls return an
  explicit result.
- The configured minimum interval prevents stacked requests from producing
  noisy continuous vibration.
- The normal call path performs no managed allocation and has no `Update` or
  polling work.
- Unity device access is rejected off the main thread rather than queued, so a
  fire-and-forget request cannot allocate or outlive its caller unexpectedly.

Compilation validates contracts and assembly direction only. Capability,
platform permission behavior, vibration feel, and frame-time impact must be
checked in a Development Build on representative Android and iOS devices.
