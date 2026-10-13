---
knowledgeType: reusable-pattern
topics: activation, rollback, lifecycle
scope: Scene, UI Navigation, Advertising and MVP activation
claimState: mixed
confidence: medium
verifiedAt: 2026-08-23
evidence: source hashes and focused Unity requests recorded under Validation evidence
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Activation Failure Atomicity

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Status

Verified in the current project for the Scene root, UI Navigation legacy
participant bridge, Advertising component scope, and MVP presenter collection.
This is one completed master Phase 1A readiness slice. The remaining public-API
inventory stays visible in the coverage ledger and is completed progressively
through module-owned and real Game consumer evidence; it does not independently
block vertical-slice integration.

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

Extended on 2026-08-23 to the MVP presenter collection at canonical source
hash `e8cf6716784e3c74bc0fb05e384d910ec6f2f744deb2af0f43fc942e79337691`:

- The collection now records the current presenter before calling `Activate`,
  so reverse rollback includes a custom `IPresenter` that throws after partial
  activation instead of relying on `Presenter<TView>` local cleanup.
- The current-source MVP, Presentation MVP, and UI Navigation fixture group
  passed 37/37 focused Edit Mode tests with zero compiler errors or warnings
  under automation token `7ece518e846344ca98357a41bacdb97c`.
- MVP `0.1.0-beta.4` exported deterministically and verified as 28 files; the
  37-package catalog remained acyclic and all 44 packaging tests passed.
- The refreshed architecture manifest includes the MVP test assembly; Doctor
  passed 9/9 and architecture evaluation passed 6/6.
- This Edit Mode evidence covers the handler logic but does not claim actual
  Play Mode dispatch of `OnEnable`, `OnDisable`, or `OnDestroy`.

## Project-specific scope

The current slices apply the invariant to `UnitySceneRoot`, the legacy
participant group in `UnityUINavigationScopeLifecycleBridge`, the component
group in `UnityAdvertisingScope`, and `PresenterCollection`. `UnityUIScope`
already records its attempted participant before `Enter`; MVP presenters still
self-roll back local activation, while the collection now independently
protects custom `IPresenter` implementations at the owner boundary.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
