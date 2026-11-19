# Analytics

Analytics is a provider-neutral, configuration-controlled event pipeline. It
owns validation, immutable payload snapshots, a bounded in-memory queue,
single-flight batch delivery, typed ScriptableObject request routing,
Variable-backed User Properties, runtime collection control, cancellation,
and lifecycle-triggered flush. Vendor adapters remain optional packages
outside the shared contracts.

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

## Collection control

`AnalyticsConfig.CollectionEnabled` is the project default and starts enabled.
`SetCollectionEnabledAsync` can change the active session state after startup.
Disabling is fail-closed: it rejects new events, cancels the active send epoch,
and counts queued events as dropped. Enabling becomes visible only after the
provider accepts the change. The project config remains authoritative on the
next startup.

A provider must not enable vendor automatic collection, session capture, or
identifier gathering outside the configured service state. Cancellation can
stop work that has not been accepted by a provider, but cannot retract a batch
already accepted by a remote destination. Product-specific legal or privacy
policy remains an application concern and is not coupled to this reusable
pipeline.

## Queue and delivery

- `Track` validates and snapshots the complete event before enqueueing it,
  including before provider initialization completes.
- The queue rejects the newest event when full, preserving order and bounded
  memory.
- Successful initialization flushes startup events. Reaching `BatchSize`
  starts one service-owned flush without an `Update`, timer, or per-frame poll.
- Pause, focus loss, low memory, and quit request a best-effort flush through
  Unity Lifecycle. `FlushAsync` remains available for explicit boundaries.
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
real changes. Updates made before provider startup collapse to the latest value
per key and synchronize before queued events. Rename and Remove retain the old
key as a migration entry so providers can clear values persisted by previous
app releases.

Gameplay may also raise an immutable `AnalyticsEventRequest` through the one
optional `AnalyticsEventRequestChannel` assigned in Analytics Config. A typed
request class owns its event name and parameter schema, while the shared bridge
keeps provider SDK types out of Game code. Direct `IAnalyticsService.Track`
remains available when the returned acceptance status matters.

`AnalyticsTrackResult` has three observable outcomes. `Accepted` means the
immutable event entered the bounded queue. `DroppedCollectionDisabled` means
the active application policy rejected collection. `DroppedQueueFull` means
the queue preserved its existing ordered events and rejected the newest event.
Provider initialization is deliberately not a drop state because valid events
may buffer before initialization completes.

## Editor diagnostics

Enable `Log Events In Editor` on Analytics Config to write one structured
Unity Console entry for each tracking result while running in the Editor. The
entry includes the event name, acceptance status, typed properties, and pending
queue count. This observer is Editor-only, defaults to disabled, and cannot
change event acceptance or provider delivery when diagnostics fail.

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

## Validation boundary

Compilation validates contracts and dependency direction only. Provider SDK
startup, runtime collection changes, offline retry, background delivery,
store/privacy requirements, payload limits, and frame time require testing
with the concrete provider on target devices.
