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
   one `PrivacyConfiguration`, its Consent Catalog, and its consent provider.
2. Add only purposes the project actually owns, using stable capability IDs
   such as `analytics`. Every Catalog purpose must have exactly one provider
   owner. Advertising SDK consent remains owned by the Advertising provider
   and is not inferred from this Catalog.
3. In Game, add a project-owned Persistent installer that configures
   `UnityPrivacyModule` with the selected `PrivacyConfiguration`. That single
   reference is the project source of truth. When Consent Flow is disabled,
   provider settings remain preserved,
   every purpose resolves as `NotRequired`, and dependent services may still
   initialize. The Editor disables every inactive SDK consent flow.
4. With the App-Owned provider, project UI records completed choices through
   `IPrivacyConsentDecisionService`; the reusable provider owns persistence
   and policy-version invalidation, not presentation.
5. Add a GameFlow step that calls `IPrivacyConsentService.InitializeAsync`,
   after the provider's storage or account prerequisites and before Analytics
   or other optional collection. The module does not ship this step because it
   must not depend on GameFlow; the reference game has one (see
   "GameFlow step" below).
6. If a decision is required, invoke `RequestConsentAsync` while a valid visual
   owner is active. The GameFlow initialization step itself never assumes or
   hard-codes a consent UI.

No scene or GameFlow asset is changed automatically. Do not apply an attempt
timeout that can expire while native consent UI is still owned by the provider.
Choose the step's untimed reason from what the provider does at initialization:
the App-Owned provider only reads local storage (`LocalOperation`); a provider
that shows native consent UI during initialization waits for the player
(`WaitsForPlayer`). A provider that makes network requests must bound them
itself and report `BoundedInternally`; an unbounded request would hold the
loading screen.
Keep a valid loading visual active and keep collection disabled until the
required purpose becomes collectable.

## GameFlow step

`InitializePrivacyConsentGameFlowStep` lives in the Game assembly
(`Assets/Game/Shell/Shared/Flow/Steps`), not in this module. A project writes an
equivalent step:

```csharp
public sealed class InitializePrivacyConsentGameFlowStep : GameFlowStep
{
    public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
    {
        var service = context.GetRequiredSharedService<IPrivacyConsentService>();
        await service.InitializeAsync(cancellationToken).AsUniTask();
    }
}
```

Declare its untimed reason from the provider (see Startup composition):
`LocalOperation` for App-Owned or Disabled, `WaitsForPlayer` when the provider
shows native UI during initialization, `BoundedInternally` for a provider that
bounds its own network calls.

## Using the gate

```csharp
// Registration (Persistent installer in Game): one configuration is the source of truth.
modules.Add(new UnityPrivacyModule(privacyConfiguration));

// Gate optional collection; false while uninitialized, degraded, unknown or denied.
if (privacy.CanCollect("analytics")) { /* collect */ }

// App-Owned provider: project UI records a completed choice.
await decisions.SetConsentAsync("analytics", PrivacyConsentStatus.Granted);

// Re-evaluate when the decision changes.
privacy.Changed += snapshot => RefreshCollection(snapshot);
```

Resolve `IPrivacyConsentService` for reads and `IPrivacyConsentDecisionService`
for writes; both are backed by the same service instance.

## Composite and app-owned decisions

`CompositePrivacyConsentProvider` routes disjoint purpose sets to child providers and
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
- Use `PrivacyPurposeReference` for serialized consumers so a purpose is chosen
  from its Catalog instead of being entered as an unchecked string.

## Validation boundary

Compilation validates contracts and assembly direction only. Region behavior,
age gating, CMP presentation, persistence, policy-version invalidation,
revocation, offline behavior, store requirements, and target-device frame time
require validation with the concrete project provider.


### Editor owner selection

The Manager automatically selects only one unambiguous configuration and preserves cleared or missing selections. For an existing provider, choose Available Type, then Use, then the exact asset name and path. The delayed choice revalidates the owner, provider type, asset and serialized state before assignment, and supports Undo. The compatibility helpers FindFirstAsset and FindFirstProviderAsset now return null for ambiguity; their signatures remain unchanged.
