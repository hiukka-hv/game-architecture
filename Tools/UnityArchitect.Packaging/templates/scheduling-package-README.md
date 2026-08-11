# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.logging@0.1.0-beta.1`.
- `com.unityarchitect.lifecycle@0.1.0-beta.1`.
- `com.unityarchitect.time@0.1.0-beta.1`.

Scheduling has no external package requirement and owns no configuration asset.

## Adoption

Add `UnitySchedulerModule` after Logging, Lifecycle, and Time. The parameterless
constructor uses a budget of 64 callbacks per Unity update. Pass immutable
`SchedulerOptions` only when measured frame budgets justify a different limit.

Resolve `IScheduler`. Retain every returned `IScheduledTask` and dispose it when
its feature, presenter, or scope ends. `Scaled` follows game time;
`Unscaled` ignores `timeScale` but still requires Unity update frames.

Repeating callbacks coalesce missed intervals instead of replaying catch-up
bursts. Callback failures cancel repeating tasks by default; use `Continue`
only when the callback can recover safely. Keep callbacks short because the
count budget cannot protect a frame from one expensive operation.

Use `AddUnityScheduling(options)` only when a custom scene or service scope owns
its own scheduler. Do not add a second global scheduler through hierarchy or
Inspector ordering.

## Tooling

Scheduling intentionally has no package Editor tool. The default module has no
asset setup, and a project-specific scoped installer can expose the single
integer budget through Unity's default Inspector. An existing Service Health
surface can check `IScheduler`; no dedicated Runtime Debug page is required.

## Validation boundary

Compilation validates API and assembly compatibility. Verify one-shot and
repeating timing, cancellation races, scaled pause behavior, unscaled progress,
failure policy, callback budget, shutdown, and worst-frame time in Play Mode
and on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
