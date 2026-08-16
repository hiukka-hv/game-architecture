# Unity Architect Analytics

Provider-neutral analytics with a bounded pre-initialization queue,
single-flight automatic batching, runtime collection control, immutable default
properties, lifecycle flush, snapshots, and focused Editor tests.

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
accept a batch.

Use `SetCollectionEnabledAsync` for runtime collection changes and
`SetDefaultProperties` for project context such as content version. Do not send
personal data, credentials, receipts, or unrestricted user input.
