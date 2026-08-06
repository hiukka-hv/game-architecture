# Privacy Consent

Privacy Consent is the provider-neutral runtime gate for optional data
collection purposes such as analytics or advertising personalization. It
normalizes decisions from a project CMP, platform adapter, or trusted backend;
it is not a substitute for legal review or a complete privacy program.

## Ownership

- `UnityArchitect.Systems.Privacy` owns purpose IDs, normalized consent state,
  fail-closed collection decisions, immutable snapshots, operation
  serialization, cancellation, and lifecycle.
- `UnityArchitect.Platforms.Unity.Privacy` owns Catalog authoring and the
  project provider factory boundary.
- `Game.Persistent.PrivacyConsentServiceInstaller` composes the shared service.
- The concrete project provider determines applicable regions and age rules,
  persists consent evidence, integrates the CMP, and owns native consent UI.

Account data export/deletion, policy text, legal basis, retention, and backend
enforcement remain project responsibilities.

## Provider contract

An initialized provider snapshot is atomic and must contain exactly one record
for every purpose in the Catalog. Missing, duplicate, or unknown purposes are
rejected. `Unknown` always makes the service `Degraded`; unlike entitlement
recovery, an older `Granted` decision is never substituted for a new unknown
privacy state.

`CanCollect(purposeId)` returns true only while the service is `Ready` and that
purpose is `Granted` or `NotRequired`. Uninitialized, failed, degraded,
unknown, and denied states all fail closed.

Provider operations are serialized so refresh and native consent UI cannot be
started concurrently. Caller cancellation stops waiting. A consent interaction
cancelled before presentation does not change service state; once native UI has
started, service lifetime owns completion and shutdown.

## Startup composition

1. Create `Unity Architect/Privacy/Consent Catalog` and add stable purpose IDs
   such as `analytics` and `ads_personalization`.
2. Implement a project `UnityPrivacyConsentProviderFactoryAsset`. It must
   create a fresh runtime provider and keep no session state on the asset.
3. Add `PrivacyConsentServiceInstaller` to the Persistent scene and assign the
   Catalog and provider factory.
4. Add `InitializePrivacyConsentGameFlowStep` after the provider's storage or
   account prerequisites and before Analytics or other optional collection.
5. If a decision is required, invoke `RequestConsentAsync` while a valid visual
   owner is active. `InitializePrivacyConsentGameFlowStep` never opens UI.

No scene or GameFlow asset is changed automatically. Configure bounded timeout
and failure behavior at the GameFlow level so a CMP outage cannot hold Loading
indefinitely. Keep collection disabled until the required purpose becomes
collectable.

## Runtime rules

- Use stable purpose IDs; do not encode vendor names or localized labels in
  runtime decisions.
- Reopen provider-owned settings UI through `ShowPrivacyOptionsAsync`.
- Do not log consent payloads, identifiers, policy evidence, or provider
  responses containing personal data.
- A provider must unsubscribe callbacks and release native ownership exactly
  once during disposal.
- Do not infer analytics consent from an advertising SDK's consent status; each
  Catalog purpose requires an explicit normalized record.

## Validation boundary

Compilation validates contracts and assembly direction only. Region behavior,
age gating, CMP presentation, persistence, policy-version invalidation,
revocation, offline behavior, store requirements, and target-device frame time
require validation with the concrete project provider.
