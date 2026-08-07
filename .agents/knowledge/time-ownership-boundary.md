# Time Ownership Boundary

## Context

Game features commonly need configured durations, local or gameplay clocks,
and eventually an authoritative server timestamp. Treating all three as a
Network concern couples feature policy to transport and makes offline behavior
hard to reason about.

## Verified project facts

- `UnityArchitect.Systems.Time.IClock` exposes device UTC, Unix milliseconds,
  and process-relative monotonic elapsed time.
- `UnityArchitect.Systems.Time.IGameClock` exposes scaled and unscaled Unity
  frame time plus owned pause and time-scale behavior.
- Device UTC can move when the user or operating system changes the clock.
- Process-relative elapsed time is not a durable clock across app restarts.
- The Network module reports local interface availability and executes retry
  policy; it does not own backend reachability or authoritative time.

## Reusable ownership rule

- A duration such as a cooldown, event length, or energy interval belongs to
  the feature's config. Remote Config may override that value without becoming
  the timer owner.
- Session work and timeout measurement use `IClock.Elapsed` when monotonic time
  is required.
- Persisted offline progress may use `IClock.UtcNow` when device-clock
  manipulation is an accepted product limitation.
- Gameplay affected by pause or time scale uses `IGameClock.DeltaTime`.
- UI or foreground gameplay that ignores time scale uses
  `IGameClock.UnscaledDeltaTime`.
- Scheduling owns when callbacks execute; Time owns the clock being observed.
- Network remains a transport dependency and must not become the owner of time
  policy.

## Deferred trusted-time design

After the offline core and current module review are complete, evaluate an
optional trusted/server-time contract in the Time architecture with a
project/backend adapter that obtains timestamps through Network. The adapter
should expose synchronization and staleness explicitly; security-sensitive
rewards and expirations must still be validated by the backend.

This is a deferred design decision, not an implemented project fact. Before it
is promoted to a reusable API, validate clock offset behavior, suspension,
restart persistence, stale/offline policy, cancellation, and backend authority
on target platforms.
