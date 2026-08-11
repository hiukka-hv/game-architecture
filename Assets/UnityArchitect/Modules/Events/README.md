# Events

The Events module provides synchronous, in-process message dispatch for
decoupling systems that already share an application or scene-service scope.
It is not a durable queue, cross-thread dispatcher, network transport, or
replacement for direct calls when a required response is needed.

## Adoption

Add `EventModule` to application or scoped composition, then resolve
`IEventBus` in publishers and subscribers. Event messages are ordinary C#
types; no catalog, asset, scene component, or registration step is required.
Prefer immutable message values and use direct interfaces when a caller needs a
required response instead of a notification.

## Subscription ownership

`Subscribe` returns an `IEventSubscription`. The subscriber owns that handle
and must dispose it when its presenter, feature, or scene scope ends. Disposal
is idempotent, thread-safe, and releases the captured handler reference so a
retained handle does not retain feature objects unnecessarily.

There is intentionally no public operation that clears the entire bus. One
feature must not be able to remove subscriptions owned by another feature. The
service resolver disposes the bus and deactivates every remaining subscription
when the owning scope shuts down.

Disposal prevents a handler that has not started yet. It does not interrupt a
handler that has already begun executing.

## Dispatch semantics

`Publish` invokes handlers synchronously on the thread that calls it. Publishing
from a worker thread does not marshal handlers to the Unity main thread. Use the
main-thread dispatcher before publishing events whose handlers access Unity
objects.

Higher-priority handlers run first. Equal priorities retain subscription order.
Dispatch uses a stable snapshot:

- a handler subscribed during publish runs from the next publish;
- a subscription disposed before its turn is skipped;
- nested publish is allowed but remains the caller's responsibility to bound.

Every active handler is attempted even when another handler throws. After the
snapshot finishes, subscriber failures are reported together through an
`AggregateException`.

## Allocation boundary

Normal publish does not copy the subscriber collection. Subscribe and
unsubscribe use copy-on-write arrays to keep dispatch stable and thread-safe,
so they allocate by design and belong at lifecycle boundaries rather than in a
per-frame loop. Publishing allocates exception collection data only when a
handler fails.

## Tooling

This zero-configuration infrastructure intentionally has no Editor tool. Active
subscriptions exist only at runtime, and recording every message or payload for
a generic inspector would add retention, allocation, and data-exposure risks to
normal dispatch. The existing application health surface may report service
availability; a consuming game can add narrowly scoped Runtime Debug counters
for recurring QA workflows without changing the reusable bus.
