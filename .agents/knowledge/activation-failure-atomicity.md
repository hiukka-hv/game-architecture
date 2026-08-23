# Activation Failure Atomicity

## Status

Verified in the current project for the Scene root, UI Navigation legacy
participant bridge, and Advertising component scope. This is one completed
master Phase 1A runtime slice; it does not complete the Foundation public-API
inventory or authorize master Phase 1B.

## Problem and context

A lifecycle owner can exclude the participant whose `Enter` method throws when
it records the entered boundary only after the call succeeds. Earlier
participants are then rolled back, while ownership acquired by the currently
failing participant can remain active.

## Invariant and decision

Activation is failure-atomic at the owner boundary.

- A participant makes `Exit` safe before, during, and after `Enter`, including
  after `Enter` throws.
- The owner records a participant as attempted immediately before invoking
  `Enter`.
- Failure or cancellation exits the currently failing participant and every
  earlier attempted participant in reverse order.
- Rollback continues after individual exit failures.
- The original activation or cancellation exception remains the primary,
  first reported failure.
- A failed activation does not commit the owner's entered state and can be
  retried while its initialized ownership remains valid.
- Repeated `Exit` and later disposal remain idempotent.

## Reusable procedure

1. Validate and initialize the complete participant collection before entry.
2. Increment the attempted-participant boundary immediately before `Enter`.
3. On any exception, call `Exit` over the attempted range in reverse order.
4. Continue rollback after cleanup failures and retain their cleanup order.
5. Report the original failure first, followed by cleanup failures.
6. Leave the owner's entered flag false after rollback.
7. Cover the failing participant, earlier participants, cancellation, reverse
   order, cleanup continuation, retry, and exactly-once exit with focused
   tests.

## Failure modes and boundaries

- Incrementing the boundary after `Enter` succeeds excludes the failing
  participant from owner rollback.
- Assuming every participant self-rolls back makes the generic owner unsafe
  for future implementations.
- Owner rollback complements rather than replaces a participant's local
  failure cleanup; both layers must keep `Exit` safe and idempotent.
- This rule covers synchronous scope activation. Initialization and explicit
  application shutdown retain their separate ownership contracts.
- Compilation alone does not establish lifecycle behavior. Unity tests are
  required, with Play Mode or device evidence only when cleanup depends on
  Unity messages, rendering, timing, or platform behavior.

## Validation evidence

Verified on 2026-08-23 against canonical source hash
`e6c71e0d4624443c116fc6d60a907157b0e396f19e329f3fd9b24a26546bffc4`:

- Unity imported the current source with zero compiler errors and warnings and
  discovered all three requested test assemblies among 240 assemblies.
- The focused Scene root, UI Navigation bridge, and Advertising scope fixtures
  passed 12/12 Edit Mode tests under automation token
  `20a6fc07e5cf47f1af7fcb74949d81f7`.
- The tests cover the currently failing participant, cancellation at the Scene
  boundary, reverse rollback, cleanup continuation, original-error-first
  aggregation, retry after successful rollback, repeated exit, and exactly-once
  exit per activation attempt.
- All seven affected generated projects compiled sequentially with zero errors
  and warnings after Unity regenerated the Advertising test project with the
  new fixture.
- The exact-path authoring validator passed with zero findings. The refreshed
  architecture manifest passed Doctor 9/9 and evaluation 6/6.

## Project-specific scope

The current slice applies the invariant to `UnitySceneRoot`, the legacy
participant group in `UnityUINavigationScopeLifecycleBridge`, and the component
group in `UnityAdvertisingScope`. `UnityUIScope` already records its attempted
participant before `Enter`, and MVP presenters self-roll back their local
activation before the owner performs scope cleanup.
