# Analytics

Analytics is a provider-neutral, privacy-gated event pipeline. It owns event
validation, immutable payload snapshots, a bounded in-memory queue, batch
delivery, explicit flush, consent synchronization, cancellation, and
lifecycle. It does not include a vendor SDK.

## Ownership

- `UnityArchitect.Systems.Analytics` owns contracts, queue policy, batching,
  provider serialization, state, and the fail-closed Privacy gate.
- `UnityArchitect.Platforms.Unity.Analytics` owns ScriptableObject
  configuration and the project provider factory boundary.
- `Game.Persistent.AnalyticsServiceInstaller` composes the persistent service.
- A project provider adapts Firebase, AppsFlyer, Unity Analytics, or another
  destination without leaking its SDK types into Systems or Game code.

The dependency-injection container owns and disposes the registered provider.
The service only cancels its work and unsubscribes from Privacy; it does not
dispose an injected provider a second time.

Advertising and IAP integrations belong in project-level synchronizers. The
Analytics module must not reference those modules because doing so would make
the shared telemetry contract depend on optional product features.

## Privacy contract

The configured purpose id must exist in the Privacy Consent catalog. The
provider is initialized with collection disabled. Collection becomes active
only when Privacy is `Ready` and the purpose is `Granted` or `NotRequired`.
Denial, unknown state, degradation, failure, or revocation disables local
collection immediately, cancels the active send epoch, and discards queued
events.

A provider must not enable vendor automatic collection, session capture, or
identifier gathering outside events explicitly submitted by this service.
This constraint keeps local fail-closed gating authoritative. Cancellation can
stop work that has not been accepted by a provider, but cannot retract a batch
already accepted by a remote destination.

## Queue and delivery

- `Track` validates and snapshots the complete event before enqueueing it.
- The queue rejects the newest event when full, preserving order and bounded
  memory.
- `FlushAsync` is explicit; there is no `Update`, timer, or per-frame polling.
- Events leave the queue only after `SendBatchAsync` succeeds. An ambiguous
  provider/network failure therefore has at-least-once semantics; providers
  should use vendor idempotency support when exact deduplication is required.
- Caller cancellation stops waiting while service-owned provider work follows
  the service and consent lifetimes.

## Startup composition

1. Add an `analytics` purpose (or another stable id) to the Privacy Consent
   catalog.
2. Create `Unity Architect/Analytics/Config` and set bounded queue values.
3. Implement `UnityAnalyticsProviderFactoryAsset` for the chosen provider.
4. Add `AnalyticsServiceInstaller` to Persistent after the Privacy installer.
5. Add `InitializeAnalyticsGameFlowStep` after Privacy initialization when the
   project is ready to wire the pipeline.
6. Flush at deliberate lifecycle boundaries such as pause, account handoff,
   or clean shutdown; do not flush every frame.

No scene or GameFlow asset is modified automatically. Do not send raw personal
data, credentials, receipt payloads, consent evidence, or unrestricted user
input as event properties.

## Validation boundary

Compilation validates contracts and dependency direction only. Provider SDK
startup, consent revocation during an in-flight request, offline retry,
background delivery, store/privacy requirements, payload limits, and frame
time require testing with the concrete provider on target devices.
