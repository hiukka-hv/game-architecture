# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.lifecycle@0.1.0-beta.1`.

Time has no external package requirement and owns no configuration asset.

## Adoption

Add `TimeModule`, then add `UnityTimeModule` after
`UnityLifecycleModule`. Declared module dependencies validate the required
order. Resolve `IClock` for UTC, Unix milliseconds, and monotonic process time;
resolve `IGameClock` for Unity frame values, time scale, and owned pauses.

Use `AcquirePause` for every independent pause owner and dispose that handle at
the owning lifecycle boundary. Game time resumes only after all active handles
are released. `SetTimeScale` accepts positive finite values and updates the
resume scale while owned pauses remain active.

Wall time can move when the device clock changes, and monotonic elapsed time is
not durable across process restarts. Server-authoritative expiration and
persisted offline progress remain game/backend responsibilities.

## Tooling

Time is zero-configuration infrastructure and intentionally has no package
Editor tool. A consuming game may expose `IClock` and `IGameClock` through its
own Runtime Debug shell for recurring device inspection and QA controls.

## Validation boundary

Compilation validates API and assembly compatibility. Verify nested pause
ownership, external time-scale changes, focus/suspend behavior, shutdown
restoration, fixed-step policy, and frame impact in Play Mode and on target
devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
