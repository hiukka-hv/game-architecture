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
  project `PrivacyConfiguration` and provider factory boundary.
- The Game application owns Persistent composition when it adopts Privacy;
  the reusable module does not provide a title-specific installer.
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

Repeated calls to the same interactive operation share the in-flight task.
Starting `RequestConsentAsync` while `ShowPrivacyOptionsAsync` is active, or
the reverse, is rejected immediately with an actionable error instead of
silently treating the other operation as successful.

## Startup composition

1. Open `Tools > Unity Architect > Privacy > Manager`. Create or select the
   one `PrivacyConfiguration`, its Consent Catalog, and its primary consent
   provider. A new Catalog starts with the stable `ads_personalization`
   purpose.
2. Add only purposes the project actually uses. Install a provider package or
   compose multiple disjoint providers with `CompositePrivacyProvider`; every
   Catalog purpose must have exactly one owner and at most one provider may
   present consent UI.
3. In Game, add a project-owned Persistent installer that configures
   `UnityPrivacyModule` with the selected `PrivacyConfiguration`. That single
   reference is the project source of truth. When Consent Flow is disabled,
   provider settings remain preserved,
   every purpose resolves as `NotRequired`, and dependent services may still
   initialize. The Editor disables every inactive SDK consent flow.
4. Provider Editor adapters synchronize vendor-global settings from the
   configuration. The pre-build pass repeats synchronization, validates the
   written SDK settings, and stops the build if they do not match. Direct SDK
   setting edits are not a second source of truth.
5. Add `InitializePrivacyConsentGameFlowStep` after the provider's storage or
   account prerequisites and before Analytics or other optional collection.
6. If a decision is required, invoke `RequestConsentAsync` while a valid visual
   owner is active. A provider such as AppLovin MAX may present its initial CMP
   as part of SDK initialization; the GameFlow step itself never requests UI.

No scene or GameFlow asset is changed automatically. Do not apply an attempt
timeout that can expire while native consent UI is still owned by the provider.
Keep a valid loading visual active and keep collection disabled until the
required purpose becomes collectable.

## AppLovin MAX provider

`UnityArchitect.Platforms.Unity.Privacy.AppLovinMAX` maps only the configured
advertising-personalization purpose. It initializes MAX through the shared
AppLovin runtime so the initial CMP completes before Advertising. A composite
provider may use the same Catalog for additional purposes, but MAX still owns
only its declared ads purpose and is never treated as proof of analytics
consent.

This adapter covers the MAX GDPR consent state. U.S. sale/sharing choices,
age eligibility, project policy versions, and any non-advertising purposes need
their own explicit project policy and normalized records. Do not initialize
MAX for a user whom AppLovin policy treats as a child.

Select the AppLovin MAX Privacy provider asset to configure the MAX consent
flow directly from its Inspector. The Inspector writes to MAX's canonical
`ProjectSettings/AppLovinInternalSettings.json`, validates HTTPS policy URLs,
supports Undo, and provides links to the full Integration Manager and GDPR
setup guide. A build is rejected when a MAX Privacy provider asset exists but
the consent flow or required Privacy Policy URL is invalid. The AdMob GDPR
Message and mediated partner list still must be published in the AdMob
dashboard.

Privacy Manager discovers the MAX provider type after its SDK assembly is
available, creates the provider asset, embeds its custom settings Inspector,
and validates Catalog ownership. Provider credentials, dashboard consent
messages, and project composition remain explicit rather than being inferred
from the Advertising Catalog.

## Google UMP provider

`UnityArchitect.Platforms.Unity.Privacy.AdMob` uses the Google Mobile Ads UMP
API. The selected provider calls `ConsentInformation.Update`, presents the
required consent form, and reopens the provider's Privacy Options form. AdMob
requests remain blocked until `ConsentInformation.CanRequestAds()` succeeds.

When Google UMP is the scene-referenced Primary CMP, the editor coordinator
turns off MAX's global Consent Flow. When MAX is selected, Google UMP is no
longer composed and MAX Consent Flow is enabled. Both providers keep their
saved settings, but only one may own interactive consent at runtime.

UMP does not expose whether the user granted personalized advertising. Its
normalized `ads_personalization` record therefore stays conservative even when
Google can serve a legally selected non-personalized or limited mode.

## Composite and app-owned decisions

`CompositePrivacyProvider` routes disjoint purpose sets to child providers and
publishes one atomic normalized snapshot. It validates duplicate ownership,
missing coverage, extra records, disposal, and decision routing. Child order
is configuration order, not scene hierarchy or Inspector component order.

`UnityArchitect.Platforms.Unity.Privacy.AppOwned` persists a Granted or Denied
decision with its policy version and UTC decision time. A missing timestamp,
missing decision, invalid value, or policy-version change becomes `Unknown`
and therefore fails closed. It deliberately owns no fixed UI. A project-owned
screen records a completed choice through
`IPrivacyConsentDecisionService.SetConsentAsync`; only Granted and Denied are
accepted. Increment `policyVersion` whenever the app requires renewed consent.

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
