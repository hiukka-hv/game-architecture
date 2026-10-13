---
knowledgeType: investigation
topics: threading, dispatcher, shutdown
scope: Unity main-thread dispatch ownership
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded source and compilation claims; metadata reconciled only, original run date unspecified
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Main-thread dispatcher lifecycle

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Context

Unity resource, audio, pooling, and lifecycle adapters use
`IMainThreadDispatcher` to move Unity object access onto the main thread.
Some cleanup paths use fire-and-forget `Post`, while operations that need a
result use `InvokeAsync`.

## Verified project facts

- `UnityMainThreadDispatcher` is created by `UnityMainThreadModule` and is
  disposed after the services that resolved it because the service resolver
  disposes owned singletons in reverse creation order.
- Off-thread Addressables handle release uses `Post`.
- Pending `InvokeAsync` operations are tracked and failed explicitly when the
  dispatcher is disposed.

## Reusable lifecycle rule

Once a dispatcher accepts work, it must not silently discard that work merely
because disposal begins before the queued callback executes.

- Reject new work after disposal starts.
- Let already accepted fire-and-forget callbacks execute.
- Complete every tracked invocation with a result, its original exception,
  cancellation, or an explicit disposal exception.
- During shutdown, continue completing the remaining pending invocations even
  if cleanup for one invocation fails; aggregate cleanup failures afterward.
- If cancellation registration or queue submission fails, complete and remove
  the affected invocation instead of leaving it pending.

## Failure boundaries

- Cancellation cannot stop a delegate that has already claimed execution on
  the main thread.
- A fire-and-forget callback has no completion channel; its exception must be
  logged without being returned to the caller.
- This policy does not guarantee execution after Unity's player loop or
  synchronization context itself has stopped.

## Validation evidence

The updated dispatcher and all dependent assemblies through
`UnityArchitect.Game` compiled successfully with zero errors. Play Mode and
device lifecycle validation remain deferred.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
