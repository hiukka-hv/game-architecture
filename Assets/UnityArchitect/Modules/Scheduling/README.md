# Scheduling

The Scheduling module runs lightweight delayed and repeating callbacks on the
Unity update thread. It is intended for gameplay and presentation timing that
must follow Unity time, not for durable alarms, backend deadlines, or offline
progress.

## Adoption

Add `UnitySchedulerModule` after Logging, Lifecycle, and Time in application
composition. Declared module dependencies validate that order. The
parameterless constructor uses the default callback budget; pass immutable
`SchedulerOptions` only when measured frame budgets justify another limit.

Resolve `IScheduler` where delayed or repeating Unity-time work is required.
For a custom scene or service scope, call `AddUnityScheduling(options)` from
that scope's installer instead of adding another global scheduler. The
project-owned `SchedulerServiceInstaller` demonstrates this optional scoped
path and is not required for normal package adoption.

## Ownership

Every scheduled callback returns an `IScheduledTask`. The feature that creates
the task owns that handle and must dispose it when the feature, presenter, or
scene scope ends. Disposing a handle is idempotent and can be performed from
another thread; callbacks always run on the Unity update thread. Cancellation
prevents pending work but does not interrupt a callback that has already
started.

The public scheduler intentionally has no global cancellation operation. One
feature must not be able to cancel work owned by another feature. Disposing the
service scope still cancels every remaining task and releases its callback
references.

## Time modes

- `Scaled` advances with `Time.deltaTime` and pauses when `timeScale` is zero.
- `Unscaled` advances with `Time.unscaledDeltaTime` and ignores `timeScale`.

Both modes require Unity update frames. Neither advances while the application
is receiving no updates. The first delta after an application resume can vary
by Unity version and platform, so this scheduler must not own suspended-time
semantics. Use a clock or persisted UTC timestamp for cooldowns, daily rewards,
backend expirations, and other wall-clock behavior.

The Unity adapter reads both deltas through `IGameClock`, keeping game-time
ownership aligned with the Time module.

The scheduler adds the whole frame delta when it updates. A task created earlier
in the same frame, for example in `Start` or `FixedUpdate`, is credited with that
delta and can run early by up to one frame delta.

## Callback budget

The scheduler dispatches at most `MaxCallbacksPerUpdate` callbacks in one Unity
update. Due work beyond that limit remains queued for a later update. When both
scaled and unscaled queues have a backlog, the scheduler alternates which queue
is served first so one time mode cannot permanently starve the other.

The Persistent `SchedulerServiceInstaller` exposes this budget in the default
Inspector. The default is 64 callbacks per update. This limits the number of
callbacks in a burst; it cannot protect the frame from one expensive callback.

## Repeating callbacks

Repeating callbacks use coalescing behavior. When a frame hitch or application
pause crosses multiple intervals, the callback runs at most once on the next
eligible update and its next deadline is scheduled from that update. This
prevents catch-up bursts from causing another frame spike.

Repeating tasks default to `CancelTask` when their callback throws, preventing
an invalid callback from producing an endless error loop. Pass `Continue`
explicitly only when the feature can safely recover before its next interval.

The scheduler reuses its due-work buffer after its one-time capacity growth, so
normal callback dispatch does not allocate a new collection each frame. A
completed or cancelled task releases its callback reference so retained handles
do not retain feature objects unnecessarily.

Scheduled callbacks should remain short. Slice expensive Unity work across
frames explicitly, and move only engine-independent computation or I/O off the
main thread.

This module intentionally has no custom Editor tool or configuration asset.
One immutable integer budget does not justify a package Editor surface; a
project-specific installer can expose it through Unity's default Inspector
when scoped configuration is useful. The existing Service Health page checks
`IScheduler` availability, so no dedicated Runtime Debug page is required.

## Application and scene budgets

In this Game, Bootstrap `CoreInfrastructureFeatureInstaller` configures the
application scheduler through `Max Callbacks Per Update`. The Persistent scene
`SchedulerServiceInstaller` configures its own scene-scoped scheduler. Changing
one does not reconfigure the other; resolve the scheduler from the intended
service scope. Both capture their budget when the scope is built, so edits take
effect on the next scope construction, not during an existing session.

## Example

```csharp
public sealed class CountdownPresenter : IDisposable
{
    private readonly IScheduledTask _tick;
    private readonly IScheduledTask _timeout;

    public CountdownPresenter(IScheduler scheduler)
    {
        _tick = scheduler.ScheduleRepeating(
            TimeSpan.Zero, TimeSpan.FromSeconds(1), Refresh, ScheduleTimeMode.Scaled,
            ScheduledCallbackFailurePolicy.Continue);
        _timeout = scheduler.Schedule(TimeSpan.FromSeconds(30), OnTimeout);
    }

    public void Dispose()
    {
        _tick.Dispose();      // the feature that scheduled owns the handle
        _timeout.Dispose();
    }
}
```
