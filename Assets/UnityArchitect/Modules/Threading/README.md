# Threading

The Threading module provides a bounded bridge from worker threads to short
Unity main-thread operations. `UnityMainThreadModule` depends on Unity Logging
and registers one shared `IMainThreadDispatcher`.

## Dispatch behavior

`InvokeAsync` executes immediately when it is called on the Unity main thread.
Calls from other threads and every `Post` call enter a shared PlayerLoop queue.
The pump is registered only while work exists, so an idle dispatcher performs
no per-frame polling.

The default queue accepts up to 1024 operations and processes at most 64
operations or approximately 1 millisecond during one Update, whichever limit
is reached first. Projects can pass immutable
`UnityMainThreadDispatcherOptions` to `UnityMainThreadModule` to tune these
limits for measured target-device budgets.

The time budget is cooperative. One operation that performs expensive Unity
work can still exceed a frame budget, so dispatched delegates must stay short.
Slice heavy main-thread work at the feature level.

## Backpressure

`TryPost` returns `false` when the queue is full or shutting down. `Post` keeps
the convenient fire-and-forget contract but throws when the operation cannot
be accepted. `InvokeAsync` returns a faulted task for the same conditions.
Producers must not retry in a tight loop; reduce production, await capacity at
the owning feature boundary, or coalesce replaceable state updates.

## Cancellation and shutdown

A canceled invocation is removed from the queue immediately and never executes
when cancellation wins the ownership race. Task continuations run
asynchronously so completing work does not run arbitrary continuations inside
the dispatcher pump.

Dispatcher disposal must occur on the Unity main thread. It is idempotent,
rejects new work, faults queued `InvokeAsync` operations, and discards queued
fire-and-forget operations. Required cleanup must be awaited before application
service disposal instead of relying on `Post` during shutdown.

The module does not need an Editor tool or a dedicated Runtime Debug page.

In this Game, Bootstrap `CoreInfrastructureFeatureInstaller` exposes the queue
capacity, operation count and millisecond budget through its default Inspector.
These values are validated before module registration and captured at application
construction. Editing the component does not reconfigure a running dispatcher.
The defaults remain 1024 queued operations, 64 operations and 1 ms per Update;
these are starting values, not target-device performance evidence.

## Example

```csharp
// From a worker thread: run a short Unity call and await its result.
string name = await dispatcher.InvokeAsync(() => Application.productName, cancellationToken);

// Fire-and-forget without throwing when the queue is full or shutting down.
if (!dispatcher.TryPost(() => view.Refresh()))
{
    // Coalesce or drop replaceable state instead of retrying in a loop.
}
```
