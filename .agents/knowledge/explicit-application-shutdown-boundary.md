---
knowledgeType: reusable-pattern
topics: shutdown, bootstrap, lifecycle, cancellation
scope: application and GameFlow shutdown ownership
claimState: mixed
confidence: medium
verifiedAt: 2026-08-22
evidence: recorded Unity 6000.3.12f1 compilation and 12 focused contract tests
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Explicit Application Shutdown Boundary

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and context

Unity destruction messages cannot await asynchronous cleanup. Treating
`OnDestroy` as the primary application shutdown owner therefore allowed scene
teardown or process exit to outlive Core shutdown and disposal. Startup also
had no shared readiness task, and multiple application consumers could imply
startup order through hierarchy or Inspector order.

## Invariant and decision

- The initial composition contains exactly one
  `IUnityApplicationStartConsumer`. A missing or duplicate owner is a
  composition error, and a subsequently loaded scene cannot add another owner.
- `IUnityApplicationLifetime` publishes one shared startup task and one shared
  shutdown task. Every caller observes the same completion or failure.
- Cancelling a caller's wait cancels only that wait. It never cancels shared
  startup or cleanup ownership.
- Explicit Game-owned exit flow awaits `ShutdownAsync`. `OnDestroy` invokes the
  same operation only as a best-effort fallback because a Unity message cannot
  await it.
- Shutdown cancels and joins active startup before Core shutdown and disposal.
  Core shutdown and disposal each run at most once.

## Reusable procedure

1. Register the bootstrap itself as `IUnityApplicationLifetime` in the
   application service collection.
2. Initialize all Unity consumers, select exactly one explicit startup owner,
   start it once, and store its task before exposing readiness.
3. Let GameFlow await the stored startup task and propagate readiness or
   failure; do not launch an independent fire-and-forget startup path.
4. When startup fails, retain that failure for `WaitForStartupAsync`, invoke the
   shared shutdown operation, and report emergency cleanup failure separately.
5. Publish the shared shutdown task while holding the lifetime lock, then run
   cleanup after releasing the lock. This prevents cancellation continuations
   from re-entering shutdown before its identity exists.
6. Cancel and join startup, run Core shutdown, dispose the application, clear
   ownership, and aggregate cleanup failures only after every cleanup stage has
   been attempted.

## Failure modes and boundaries

- Starting cleanup before publishing its shared task permits synchronous
  cancellation continuations to re-enter and create duplicate cleanup work.
- Cancelling a caller-provided token must not be forwarded to shared cleanup;
  otherwise one observer can strand process-wide ownership.
- A startup failure must remain observable after automatic cleanup. Replacing
  it with a cleanup result hides the cause.
- Concurrent and repeated shutdown calls must join one task, including when a
  shutdown handler fails.
- Handler failure must not skip application disposal. Aggregate failures after
  cleanup rather than failing fast.
- Edit Mode tests establish the async ownership contract, not real application
  quit, scene teardown timing, or target-device behavior.

## Validation evidence

Verified in the main project on 2026-08-22 with Unity `6000.3.12f1`:

- Current-source filesystem compilation discovered all six affected Bootstrap
  and GameFlow runtime, Editor, and test assemblies with zero errors and zero
  warnings.
- Focused Bootstrap and GameFlow Edit Mode suites passed 12/12 with a matching
  request token and source hash, and zero compiler diagnostics.
- Bootstrap `0.1.0-beta.7` and GameFlow `0.1.0-beta.4` exports verified, and the
  packaging suite passed 44/44.
- Architecture Doctor passed 9/9 with a fresh manifest, and architecture
  evaluation passed 6/6.

## Project-specific assumptions

The implementation uses UniTask and the current Unity bootstrap composition
model. The initial GameFlow owner is expected to be created with the bootstrap
scene. A consuming project must explicitly call `IUnityApplicationLifetime`
from its controlled exit path. Puzzle reimport plus Play Mode and device quit
validation remain consumer evidence, not facts established by this contract
suite.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
