---
knowledgeType: decision
topics: time, clock, scheduling, server time
scope: clock ownership and deferred trusted-time design
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded clock contract facts and deferred design; metadata reconciliation only
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Time Ownership Boundary

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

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

## Hypotheses

Trusted/server time remains the deferred design described below, not an
implemented API. Current applicability of the recorded clock facts also needs
source reconciliation; promotion requires the stated offset, suspension,
persistence, cancellation and backend-authority checks.
