# Haptics

Haptics exposes semantic feedback requests without coupling game code to a
mobile SDK. The Systems assembly owns the contract and enable policy. The Unity
adapter owns device calls, main-thread enforcement, and rate limiting.

## Composition

1. Create `Unity Architect/Haptics/Config`.
2. Add `HapticsServiceInstaller` to Persistent when scene composition is ready.
3. Resolve `IHapticsService` and call `TryPlay` with a semantic pattern.

The project installer synchronizes `GameSettings.VibrationEnabled` during
scene-service initialization and whenever settings change. The config's
`Enabled By Default` value remains useful when the shared module is composed by
a project without `GameSettings`.

No scene is modified automatically. The default provider uses
`Handheld.Vibrate`, reports only `Basic` capability, and is unsupported in the
Editor. It deliberately does not pretend that `Light`, `Heavy`, or result
patterns feel different on hardware. A native or SDK provider can implement
`IHapticsProvider` later while keeping all gameplay calls unchanged.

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
