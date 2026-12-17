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

No scene is modified automatically. The default provider reports `Basic` and
`SemanticPatterns` only on Android and iOS players whose
`SystemInfo.supportsVibration` is true, and reports `Unsupported` in the
Editor and on other platforms or devices without vibration. The assembly
remains available on every platform so shared game code continues to compile.

Each pattern plays as its own feedback:

- **Android** plays the pattern's pulse from `HapticsConfig > Android Pulses`
  through the system Vibrator: `VibrationEffect.createOneShot(ms, strength)`
  from Android 8, a timed vibration before it (strength ignored there and on
  devices without amplitude control). Without a Vibrator handle it falls back to
  `Handheld.Vibrate`, which also keeps Unity's VIBRATE permission in the build.
- **iOS** plays the system feedback (`Plugins/iOS/UnityArchitectHaptics.mm`):
  `Selection` a selection tick, `Light`/`Medium`/`Heavy` an impact of that
  style, `Success`/`Warning`/`Error` a notification. The pulse values do not
  apply on iOS.

A pattern missing from Android Pulses uses the package default (short and soft
for `Selection` and `Light`, longer and stronger for `Heavy` and `Error`).
Lower a pattern's milliseconds first to make it lighter: duration works on every
Android device, strength only on those with amplitude control.

The config has an enable default, a bounded minimum interval and the Android
pulses, so its `CreateAssetMenu` entry and Unity's default Inspector are the
complete authoring workflow. Runtime
device testing belongs in a project test script or an existing Device debug
page rather than a package-owned debug shell.

## Configuration and domain ownership

Registration validates and captures one immutable HapticsOptions snapshot.
Later config edits do not change options in an existing scope. Concrete
registrations and interface aliases resolve the same respective instances
within one scope. Module dependencies cannot be modified by consumers.
Duplicate registration follows the Core collection contract; discard a
partially configured collection if registration fails.

Enable reads and writes use volatile access. Pattern validation precedes
the enable check; disabled requests do not query capabilities or call the
provider. Enabled requests with no capability return Unsupported; otherwise
the pattern and provider result are forwarded unchanged. A concurrent
disable does not cancel a request that already passed the enable check.
Device access and rate limiting remain provider-owned.

Domain and composition tests use a fake provider or resolve the Unity provider
without playing vibration.

## Unity provider contract

First provider resolution must occur on the Unity main thread. The device
capability is probed once at construction and stored as a read-only snapshot;
later capability reads do not access Unity device APIs. The provider validates
patterns even when resolved directly. Unsupported requests precede the thread
guard; supported off-thread requests return WrongThread without reading the
clock or invoking the device. No request is queued.

Cooldown is per provider instance and shared across all patterns. It uses
realtimeSinceStartupAsDouble, accepts the exact interval boundary, and advances
only after a successful vibration API call. A failed vibration call returns
Failed without advancing cooldown. Played means the API call returned normally,
not proof that the device physically vibrated. Native permission, operating
system policy and hardware behavior still require mobile verification.
Initialization failures propagate through DI rather than publishing a provider
with an unverified capability.

The internal constructor accepts capability, clock and vibration delegates
for deterministic Editor tests. Production uses Unity APIs and introduces
no per-request delegate allocation. Tests do not invoke native vibration.

## Usage

```csharp
// Registration: application composition (modules) or scene scope (extension).
modules.Add(new HapticsModule());
modules.Add(new UnityHapticsModule(hapticsConfig));

// Playing: a result is returned, never an exception for device conditions.
HapticPlayResult result = haptics.TryPlay(HapticPattern.Light);
if (result == HapticPlayResult.Played) { /* optional feedback */ }

// Settings policy: the game owns when haptics are enabled.
haptics.SetEnabled(settings.VibrationEnabled);
```

To use a native SDK, implement `IHapticsProvider` (`Capabilities`, `TryPlay`) and
register it instead of `UnityHapticsModule`; gameplay calls stay unchanged.

## Runtime behavior

- `TryPlay` validates the pattern before observing or mutating state.
- Disabled, unsupported, rate-limited, wrong-thread, and failed calls return an
  explicit result.
- The configured minimum interval limits accepted vibration requests; the
  operating system determines actual vibration duration.
- The normal call path is designed to avoid per-request managed allocations
  and has no `Update` or polling work. Allocation and frame-time behavior have
  not been measured by profiling.
- Unity device access is rejected off the main thread rather than queued, so a
  fire-and-forget request cannot allocate or outlive its caller unexpectedly.

Compilation validates contracts and assembly direction only. Capability,
platform permission behavior, vibration feel, and frame-time impact must be
checked in a Development Build on representative Android and iOS devices.

## Dependency and verification notes

The Systems assembly references Core only and has no Unity engine dependency.
The Unity adapter uses the Threading contracts and Unity threading composition.
Keep the declared UniTask package requirement for compatible Threading installation.
Validation at the service and provider entry points intentionally protects both
contracts. Editor tests cover the service, provider and composition without invoking
native vibration; mobile device behavior and profiling remain separate verification
gates.
