---
knowledgeType: reusable-pattern
topics: initialization, rollback, cancellation
scope: scene participant and service initialization
claimState: mixed
confidence: medium
verifiedAt: 2026-08-22
evidence: recorded main-project compilation, four Edit Mode cases and package checks
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Initialization Failure Atomicity

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and context

A lifecycle owner can lose resources acquired by the item whose initialization
throws when it records ownership only after the call succeeds. This affected
synchronous scene participants, asynchronous scene-service lifetimes, and the
UI Navigation lifecycle bridge: earlier successful items were cleaned, but the
currently failing item was excluded.

## Invariant and decision

Initialization is failure-atomic at the owner boundary.

- A participant or lifetime must make cleanup safe before, during, and after
  initialization, including after initialization throws or is cancelled.
- The owner records an item as attempted immediately before invoking its
  initializer.
- On failure or cancellation, the owner cleans the currently failing item and
  every earlier attempted item in reverse order.
- Cleanup continues after individual cleanup failures.
- The original initialization or cancellation exception remains the primary,
  first reported failure.
- Cleanup remains idempotent so an implementation that already self-rolled back
  can safely receive the owner cleanup call.

## Reusable procedure

1. Validate the complete participant or lifetime collection before acquiring
   ownership.
2. Increment the attempted-item boundary immediately before each initialization
   call.
3. On any exception, clean the attempted range in reverse order.
4. Use a non-cancelled cleanup token after initialization cancellation so the
   caller cannot prevent ownership release.
5. Record cleanup failures without stopping the remaining cleanup.
6. Report the original failure first, followed by cleanup failures in cleanup
   order.
7. Reset the owner''s initialized state and owned collections after cleanup.
8. Cover failure, cancellation, reverse order, continued cleanup, primary-error
   ordering, and exactly-once behavior with focused tests.

## Failure modes and boundaries

- Incrementing the boundary after initialization succeeds excludes the failing
  item and leaks any ownership it acquired before throwing.
- Reusing the cancelled initialization token for cleanup can abort release.
- Assuming every implementation self-rolls back makes the generic owner unsafe
  for future implementations.
- Owner cleanup does not replace implementation rollback for complex local
  invariants; both layers must be safe and idempotent.
- This rule covers initialization only. Enter or activation rollback and
  explicit application shutdown have separate ownership contracts.
- Compilation proves compatibility but not lifecycle behavior; focused tests
  are required. Play Mode or device validation remains necessary when cleanup
  depends on Unity messages, rendering, timing, platform APIs, or scene state.

## Validation evidence

Verified in the main project on 2026-08-22:

- UnitySceneRoot, UnitySceneServiceScope, and
  UnityUINavigationScopeLifecycleBridge record the attempted item before
  initialization.
- Unity discovered both new Editor test assemblies among 234 assemblies.
- Core, Scene, UI Navigation, MVP, and both test assemblies compiled with zero
  errors and zero warnings.
- Four focused Edit Mode tests passed for synchronous failure, asynchronous
  failure, cancellation, reverse cleanup, continued cleanup after errors,
  original-failure ordering, and exactly-once cleanup.
- Core 0.1.0-beta.15, Scene 0.1.0-beta.5, and UI Navigation
  0.1.0-beta.14 exported and verified deterministically.
- Architecture Doctor passed 9/9 checks and architecture evaluation passed 6/6.

## Project-specific assumptions

The current synchronous participants implement
IScopeLifecycleParticipant; scene-service lifetimes implement
ISceneServiceLifetime. MVP ViewRoot already self-rolls back and keeps Dispose
safe after failed initialization, so the stronger owner contract is compatible
without an MVP runtime change.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
