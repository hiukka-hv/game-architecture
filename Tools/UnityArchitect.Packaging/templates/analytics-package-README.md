# Unity Architect Analytics

Provider-neutral analytics with a bounded pre-initialization queue,
single-flight automatic batching, runtime collection control, immutable typed
event requests, Variable-backed User Properties, lifecycle flush, snapshots,
and focused Editor tests.

## Setup

1. Ensure Unity Architect Lifecycle is composed in the persistent application.
2. Create `Unity Architect/Analytics/Config`; collection defaults to enabled.
3. Install a provider package and create its provider factory asset.
4. Compose `UnityAnalyticsModule` from the persistent project installer.
5. Initialize `IAnalyticsService` during GameFlow before feature events are
   expected to leave the in-memory queue.

Events tracked before initialization remain queued. Successful initialization,
reaching `BatchSize`, pause, focus loss, low memory, or quit requests a flush.
The queue is memory-only; provider SDKs own durable upload storage after they
accept a batch. A provider failure retains queued events and marks the service
degraded, but does not immediately retry in a tight loop. A later explicit
flush, lifecycle request, or newly accepted event can request another attempt.

Use `SetCollectionEnabledAsync` for runtime collection changes and
`SetDefaultProperties` for project context such as content version. Do not send
personal data, credentials, receipts, or unrestricted user input.

## Typed events

Assign one shared Analytics Event Request Channel in Analytics Config. Gameplay
raises immutable requests; the package bridge validates and queues them without
exposing provider SDK types:

```csharp
public sealed class LevelCompletedAnalyticsEvent : AnalyticsEventRequest
{
    public LevelCompletedAnalyticsEvent(int level, double seconds, int score)
        : base(
            "level_complete",
            new AnalyticsParameter("level", level),
            new AnalyticsParameter("duration_seconds", seconds),
            new AnalyticsParameter("score", score))
    {
    }
}
```

Raise it with
`analyticsEventChannel.Raise(new LevelCompletedAnalyticsEvent(...))`.
Invalid channel requests are rejected and reported by the Analytics snapshot;
they do not escape into gameplay dispatch. Direct `IAnalyticsService.Track`
calls remain available when the caller needs the returned status.

## User Properties

Add a property name and a Bool, Int, Float, String, or compatible custom
Variable to Analytics Config. The runtime reads every initial value and
subscribes to real changes. Before provider initialization, changes collapse to
the latest value per key. Initialization, re-enabling collection, and event
flush synchronize pending User Properties before events leave the queue.

Renaming or removing a binding retains the previous key in **Retired Names To
Clear**. Keep that migration entry for releases that must clear provider values
persisted on existing installations.
