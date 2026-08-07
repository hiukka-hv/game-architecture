# Time

The Time module separates wall-clock time, process-relative monotonic time, and
Unity game time. These clocks have different correctness boundaries and should
not be substituted for one another.

## Wall and monotonic clock

`IClock.UtcNow` and `UnixTimeMilliseconds` read the device wall clock. The value
can move forward or backward when the user, operating system, or network time
service adjusts the clock. Do not trust it alone for purchases, competitive
cooldowns, or backend expiration decisions.

`IClock.Elapsed` is monotonic relative to creation of the service. It is useful
for measuring work inside the current process, but projects must not assume it
is durable across process restarts or that every platform counts suspended time
the same way. Persisted UTC values and backend timestamps own offline progress.

## Unity game clock

`IGameClock` exposes Unity frame deltas, the current global time scale, and the
positive `DesiredTimeScale` that will be active after owned pauses end. Mutating
operations must run on the Unity main thread. The clock observes direct changes
made by plugins or legacy code on the next Unity update and publishes
`TimeScaleChanged` without allocating during unchanged frames.

`SetTimeScale` accepts a finite value greater than zero. It changes game speed
without changing `Time.fixedDeltaTime`; fixed-step policy belongs to each game.

## Pause ownership

Call `AcquirePause` to receive an `IGamePauseHandle`. Game time remains paused
until every active handle is disposed, so a menu, advertisement, and gameplay
system cannot resume one another accidentally. Handles are idempotent and must
be disposed on the Unity main thread at the owning lifecycle boundary.

Changing the desired time scale while paused updates the value that will be
applied after the final pause handle is released. If external code attempts to
set a non-zero scale while an owned pause is active, the clock records that
value for resume and reapplies the pause on the next Unity update.

If the first pause handle is acquired while external code already owns a zero
time scale, releasing the final handle preserves that external pause. A later
positive external scale change remains the signal that the external owner has
resumed game time.

The Runtime Debug Time page owns its own pause handle. Pause and Resume only
change that handle. The positive slider and presets update `DesiredTimeScale`
without releasing feature-owned pause handles.
