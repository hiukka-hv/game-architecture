# Analytics

Analytics is a provider-neutral, configuration-controlled event pipeline. It
owns validation, immutable payload snapshots, a bounded in-memory queue,
single-flight batch delivery, typed ScriptableObject request routing,
Variable-backed User Properties, runtime collection control, cancellation,
and lifecycle-triggered flush. Vendor adapters remain optional packages
outside the shared contracts.

## Quick start

Record an event with plain values. The returned result says whether it was
queued:

```csharp
AnalyticsTrackResult result = analytics.Track(
    "level_started",
    new Dictionary<string, AnalyticsValue> { ["level"] = AnalyticsValue.FromInteger(3) });
```

Raise a typed request from code that should not know the service. The request
class owns the event name and its parameters; the Analytics Config routes the
channel asset to the service:

```csharp
public sealed class LevelStarted : AnalyticsEventRequest
{
    public LevelStarted(int level)
        : base("level_started", new AnalyticsParameter("level", AnalyticsValue.FromInteger(level)))
    {
    }
}

requestChannel.Raise(new LevelStarted(3));
```

Turn collection off or on, for example after a consent choice, and set the
backend user id (cleared on sign-out):

```csharp
await analytics.SetCollectionEnabledAsync(consentGranted);
analytics.SetUserId(playerId);
analytics.ClearUserId();
```

`Track` never throws for a disposed service: it returns `DroppedDisposed`, so
shutdown code may track freely. A backend that does not support user ids
rejects `SetUserId`.

## Extension points

Each optional piece is a service passed to `AnalyticsService` and found through
the container, so adding one does not change the pipeline: an
`IAnalyticsFlushTrigger` (for example a timer or a reachability change), an
`IAnalyticsUserPropertySource`, an `IAnalyticsEventSource`, and an
`IAnalyticsEventObserver`. A different backend implements `IAnalyticsProvider`.
Persisting the queue across a process kill, filtering or sampling events, and
rate limiting are not built in; they are added the same way, as optional
services the service consults before queueing or after loading.

### Several providers

To send to more than one backend (for example Firebase next to an attribution
or a realtime backend), create **Unity Architect > Analytics > Providers >
Composite**, list the provider assets, and assign the composite as the
analytics provider. Every provider receives every event and user property
it accepts.

- Each provider checks events and user properties by its own rules. One that
  rejects a value (for example Firebase's 100-character limit) is logged as a
  warning and skips it; the others still send it. Tracking fails only when
  every provider rejects the value.

- Each provider keeps its own backlog of what it has not accepted. A provider
  that fails retries on the next send or flush; the others are not delayed and
  never receive an event twice.
- The composite fails a call only when every provider fails, so the service
  keeps the batch as before. Absorbed failures are logged as warnings.
- A provider that fails to start retries before its next call.
- Turning collection off clears every backlog, and fails if any provider did
  not stop.
- `Backlog Capacity` (default 256) bounds each backlog; the oldest events are
  dropped, with a warning, when a provider falls further behind.

## Ownership

- `UnityArchitect.Systems.Analytics` owns contracts, queue policy, batching,
  provider serialization, and collection state.
- `UnityArchitect.Platforms.Unity.Analytics` owns ScriptableObject
  configuration and the project provider factory boundary.
- `Game.Persistent.AnalyticsServiceInstaller` composes the persistent service.
- A project provider adapts Firebase, AppsFlyer, Unity Analytics, or another
  destination without leaking its SDK types into Systems or Game code.

The dependency-injection container owns and disposes the registered provider.
The service cancels its work without disposing an injected provider a second
time.

Advertising and IAP integrations belong in project-level synchronizers. The
Analytics module must not reference those modules because doing so would make
the shared telemetry contract depend on optional product features.

## Initialization

Initialization publishes one service-owned completion task before starting
provider work. Concurrent callers, including reentrant state observers, join
that operation even if a Ready snapshot has already been published. Caller
cancellation cancels only that caller's wait; service lifetime cancellation
controls the owned initialization. Owned faults are observed even if all
callers stop waiting. A failed operation releases ownership for a later retry.
Disposed state is terminal. State callbacks must not synchronously wait for
the operation that invokes them. Startup queue delivery remains a separate
background flush.

Changed notifications are serialized by one service-owned dispatcher. Callbacks
run outside the state lock on the dispatching caller's thread, not necessarily
the Unity main thread. Concurrent and reentrant updates may coalesce into the
latest pending snapshot; obsolete snapshots are not dispatched after a newer
snapshot. All observers finish the active dispatch before the next begins.
Disposed uses the same dispatch path and is the terminal notification. A
concurrent or reentrant caller can return before its notification is delivered.
Observer exceptions are isolated. Changed is a state signal, not a complete
transition history; use Current for the latest state.

## Service state and recovery

The public snapshot is derived from lifecycle and outstanding operation health.
Initialization, collection changes, delivery, provider property synchronization,
and User Property source failures own independent error entries. Success clears
only the corresponding error; property recovery requires all dirty values to
be acknowledged. Provider outcomes are recorded while holding the provider
gate. A revoked epoch retires its delivery and property errors, but not
collection or source errors. A new epoch replays current properties. Source
health recovers on a valid source update (including an unchanged value); the
source contract does not identify individual failed bindings. Invalid typed
event requests remain diagnostics and do not degrade provider health. A valid
typed request clears that diagnostic. LastError exposes the latest outstanding
entry, including request diagnostics, and falls back to older unresolved
entries when the latest is cleared. Disabled collection and ordinary queued
work are not failures. Initialization retries only unresolved initialization,
collection, or pending active property work, not unrelated delivery or source
errors. Disposed is terminal.

## Collection control

`AnalyticsConfig.CollectionEnabled` is the project default and starts enabled.
`SetCollectionEnabledAsync` can change the active session state after startup.
Disabling is fail-closed: it rejects new events, cancels the active send epoch,
and counts queued events as dropped. Before initialization is requested, the
local collection policy permits startup buffering. Once initialization is
requested, enabling a closed local collection waits for provider confirmation
and required User Property synchronization. The preparing collection epoch
owns the property apply token before local collection opens. Revocation
invalidates either a preparing or active epoch; a subsequent enable creates
a fresh epoch and marks properties dirty again. A successful transition
retains the preparing token as the active epoch. Initialization and runtime changes
reconcile the latest requested state under the provider gate. Concurrent
collection callers share an owned operation; caller cancellation only cancels
the wait. Provider state is committed as soon as the provider confirms a
change, independently of subsequent property synchronization. A failed
provider change leaves its state unknown and local collection closed; a later
request retries reconciliation without assuming the previous state was
preserved. A failed property apply retains dirty values without repeating a
confirmed provider change. Requests after a failed provider initialization
retain the desired policy for the next initialization attempt. The project
config remains authoritative on the next startup.

A provider must not enable vendor automatic collection, session capture, or
identifier gathering outside the configured service state. Cancellation can
stop work that has not been accepted by a provider, but cannot retract a batch
already accepted by a remote destination. Product-specific legal or privacy
policy remains an application concern and is not coupled to this reusable
pipeline.

### Consent mode

`AnalyticsConfig.consentMode` decides whether a player is asked before analytics collects:

| Mode | Behaviour |
|---|---|
| `NeverAsk` (default) | Collects from the first launch; no prompt. |
| `AlwaysAsk` | Shows the game's consent prompt to every player and collects only after consent. Needs a Privacy purpose on the Analytics installer. |

A game shipping where the law asks for consent first (EEA, UK, Switzerland) switches to `AlwaysAsk` in its own
`AnalyticsConfig`, supplied through its feature set.

The Advertising consent form (MAX or Google UMP) only covers ads: Analytics does not read its answer. A build with
`NeverAsk` and an `AdvertisingConfiguration` with consent enabled therefore logs a red error and still finishes, so an
EU release is not shipped with that pair by mistake.

## Queue and delivery

- `Track` validates and snapshots the complete event before enqueueing it,
  including before provider initialization completes.
- The queue rejects the newest event when full, preserving order and bounded
  memory.
- Successful initialization flushes startup events. Reaching `BatchSize`
  starts one service-owned flush.
- `Batch Size` defaults to 1: each event reaches the providers on the next
  frame. Providers such as Firebase stamp an event when they receive it, so a
  larger batch shifts event times; raise it only when times may be late.
- `Flush Interval Seconds` on the config (default 10, 0 turns it off) sends the
  events still waiting for a full batch while the app is in the foreground.
- `Events Not Sent` on the config lists event names that `Track` drops before
  validation, returning `DroppedNotSent`; they are not counted as dropped. A
  game uses it to omit events other modules send that its tracking plan does
  not want, without changing those modules.
- Each send snapshots at most `BatchSize` events from the head of the queue in
  FIFO order. A larger backlog drains through successive batches, including a
  smaller final batch. If a later send fails, previously committed batches
  stay removed and the unsent queue remains available for retry.
- Pause, focus loss, low memory, and quit request a best-effort flush through
  Unity Lifecycle. That flush reaches the providers before the callback returns,
  because a suspended app runs no later frame. `FlushAsync` remains available for explicit boundaries.
- Explicit and automatic flush requests share one published completion task
  per active collection epoch. A flush captures that epoch at publication and
  uses its token for provider gate acquisition, property apply, batch sends,
  and provider flush. Revocation ends best-effort delivery without moving old
  work into a new epoch or acknowledging a revoked event batch. A provider
  cancellation while the epoch remains active is reported as a failure.
  Service disposal cancels the owned task. A newer epoch can publish its own
  flush without an older completion clearing that ownership; the provider
  gate still serializes provider work. The service observes owned faults
  independently of caller cancellation. Successful delivery can schedule a
  threshold follow-up; failures do not automatically retry within an epoch.
- Events leave the queue only after `SendBatchAsync` succeeds. An ambiguous
  provider/network failure therefore has at-least-once semantics; providers
  should use vendor idempotency support when exact deduplication is required.
- A failed automatic flush leaves the queue in `Degraded` state without a
  tight retry loop. A later explicit flush, lifecycle request, or newly
  accepted event may trigger the next attempt.
- Caller cancellation stops waiting while service-owned provider work follows
  the service and active collection lifetime.

`SetDefaultProperties` replaces the defaults applied to subsequent events.
Event properties override a matching default key, and queued events remain
immutable when defaults change. Use this for project context such as content
version, build variant, or experiment cohort. Do not duplicate provider-owned
app, device, or session parameters on every event.

This is separate from provider User Properties. Analytics Config binds a User
Property name to a Scriptable Variable, reads its initial value, and observes
real changes. Initial and bulk inputs are captured before validation; duplicate
normalized names or invalid entries reject the whole input before storage
mutation. Single and bulk changes share the same per-key storage rule.
Updates made before provider startup collapse to the latest value per key and
synchronize before queued events. Runtime updates share one
published background synchronization task per active collection epoch. Both
background synchronization and flush property applies use that epoch's
token; an acknowledgment requires the same valid epoch and matching
property value. Revoked applies cannot clear dirty values even when a
provider ignores cancellation. A new epoch can publish its own operation
without a stale completion clearing its ownership. Later changes remain
dirty and trigger follow-up synchronization. Repeating an acknowledged value
does not send it again; repeating a dirty value requests synchronization.
Requests received while an epoch worker is applying a batch are coalesced
into one follow-up signal, including requests from failure callbacks.
Failures retain dirty values without an automatic retry loop when no newer
request has arrived. A no-op synchronization does
not clear an existing error state. Rename and Remove retain the old key as a
migration entry so providers can clear values persisted by previous app
releases.

Gameplay may also raise an immutable `AnalyticsEventRequest` through the one
optional `AnalyticsEventRequestChannel` assigned in Analytics Config. A typed
request class owns its event name and parameter schema, while the shared bridge
keeps provider SDK types out of Game code. Direct `IAnalyticsService.Track`
remains available when the returned acceptance status matters.

`AnalyticsTrackResult` has four observable outcomes. `Accepted` means the
immutable event entered the bounded queue. `DroppedCollectionDisabled` means
the active application policy rejected collection. `DroppedQueueFull` means
the queue preserved its existing ordered events and rejected the newest event. `DroppedDisposed` means the service was already disposed; tracking during shutdown
drops the event instead of throwing.
Provider initialization is deliberately not a drop state because valid events
may buffer before initialization completes.

## Editor diagnostics

Enable `Log Events In Editor` on Analytics Config to write one structured
Unity Console entry for each tracking result while running in the Editor. The
entry includes the event name, acceptance status, typed properties, and pending
queue count. Enable `Log Events On Device` to write the same
entries on devices in any build, through the Logging service: its `LogConfig`
decides what reaches the output, so a Production config that drops them keeps
them out of store builds.
Both switches default to disabled and cannot change event acceptance or
provider delivery when diagnostics fail.

When the Logging module is installed, entries go through `ILogService` under
the `Analytics` source (`[UA][Analytics][Info] [Accepted] level_start ...`), so
`LogConfig` levels and tags apply; a dropped event is a Warning. Without it
they go straight to the Unity Console with the `[UA][Analytics]` prefix.

User properties are sent with their own call, not inside events; Firebase and
other providers attach the latest values to later events on their side. The log
follows what is sent: each set or clear that changes a value writes its own
entry, in order with the events, such as
`[UA][Analytics][Info] [UserProperty] current_level_n = integer(13)` or
`... balance_coin = cleared`. A set that repeats the stored value writes nothing.
Code can watch the same changes by registering an `IAnalyticsUserPropertyObserver`.

Firebase DebugView device controls are available from
`Tools > Unity Architect > Analytics > Firebase DebugView`. The tool resolves
ADB from the SDK embedded in the running Unity Editor before checking Unity
preferences, Android environment variables, and `PATH`. Per-machine overrides
support `adb`, `adb.exe`, `./adb`, or an absolute path and remain in
`EditorPrefs`; no machine path is written into project assets. Commands run
only after an explicit button press.

## Startup composition

1. Create `Unity Architect/Analytics/Config`, choose whether collection is
   enabled, and set bounded queue values.
2. Create or implement a `UnityAnalyticsProviderFactoryAsset` for the chosen
   provider. The Firebase adapter is available under
   `Unity Architect/Analytics/Providers/Firebase`.
3. Add `AnalyticsServiceInstaller` to Persistent.
4. Initialize the service from Game-owned startup. The reference Game starts
   Analytics, Advertising and IAP without blocking entry through
   `StartOptionalServicesGameFlowStep` after the initial route is entered; a
   failure is logged as a warning. `InitializeAnalyticsGameFlowStep` remains
   available for a project that must initialize Analytics inside a pipeline
   phase.
5. Use explicit flush for account handoff or another domain boundary; Unity
   pause/focus/low-memory lifecycle flush is automatic.

No scene or GameFlow asset is modified automatically. Do not send raw personal
data, credentials, receipt payloads, consent evidence, or unrestricted user
input as event properties.

## Firebase provider

`UnityArchitect.Platforms.Unity.Analytics.Firebase` uses the shared
`com.unityarchitect.integration.firebase` runtime and applies the active
collection state to Firebase Analytics.
When collection is disabled, provider registration completes without enabling
event collection. The adapter does not call Firebase `SetConsent`; application
consent policy remains separate and must apply the required consent state
before collection is enabled.

Firebase event and parameter names are validated before enqueue. Events allow
at most 25 parameters, names use Firebase-compatible characters and reserved
prefixes are rejected. Standard string values are limited to 100 characters.
The supplied `AnalyticsConfig` must use limits no larger than those values.
Firebase User Properties use the cross-platform limit of 25 active names,
24-character names, and 36-character values. A null value clears a retired
property.

Install the official Firebase App and Analytics UPM archives, assign the
Firebase provider asset to Persistent, and add the platform config file:

- Android: `Assets/google-services.json`.
- iOS: `Assets/GoogleService-Info.plist`.

Build validation rejects a configured Firebase provider when the target config
file or fail-closed platform collection setting is missing. Android metadata
and generated iOS `Info.plist` keep collection disabled before managed startup.
Firebase Console setup and platform credentials remain explicit manual steps.

## Local contract verification

The base Edit Mode fixtures separate immutable value and validation contracts,
service lifecycle and cancellation, Unity configuration and composition, and
Editor bindings. The Firebase adapter owns a separate optional test assembly so
installing or testing base Analytics never creates a hard dependency on the
Firebase SDK.

The Firebase fixture validates config limits, factory creation, provider name
and User Property rules, and repeated initialization while collection remains
disabled. That path intentionally avoids Firebase SDK startup and external
state; it proves the local adapter boundary only.

## Concurrency and composition

Event creation sequence identifies a validation attempt; delivery remains FIFO
in accepted queue order. Validation captures the active collection epoch, and
a request spanning a disabled or replaced epoch is dropped rather than admitted
to a later epoch. Typed-event diagnostic recovery commits with the tracking
result before observer callbacks. Disposed operations complete as cancelled;
service disposal never blocks on asynchronous provider work. The managed
provider semaphore remains available to outstanding workers until they finish.
The composition owns the provider. Unity adapters detach all attempted
subscriptions on construction rollback or disposal. The domain module
registers its services once per service collection so direct Unity composition
and module dependency composition share the same registrations.

Firebase provider and Editor validation are covered by SDK-free regression
fixtures. Native SDK calls, device DebugView, platform build output, merged
Android manifests and external consent ownership are deferred integration
checks; batch logging is not exactly-once delivery.

## Validation boundary

The domain validates normalized, non-empty event, parameter, and User Property
names. Event and User Property names and string values respect the configured
maximum string length at service validation. Default parameter and User
Property structs have no valid name and are rejected before provider work.
Default AnalyticsValue represents an empty string; equality and hash codes
use only the active value type and treat null and empty strings equivalently.
Clear User Property remains distinct from setting an empty string. A provider
may enforce additional vendor-specific name and value restrictions.

Compilation validates contracts and dependency direction only. Provider SDK
startup, runtime collection changes, offline retry, background delivery,
store/privacy requirements, payload limits, and frame time require testing
with the concrete provider on target devices.
