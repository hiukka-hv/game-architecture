# Entitlements

Entitlements is the provider-neutral source of truth for durable player access
such as `remove_ads`, premium status, subscriptions, DLC, or owned content. It
does not purchase products or grant ownership by itself.

## Ownership

- `UnityArchitect.Systems.Entitlements` owns normalized access state,
  immutable snapshots, refresh coordination, expiry checks, and lifecycle.
- `UnityArchitect.Platforms.Unity.Entitlements` owns Catalog authoring and the
  project provider factory boundary.
- `Game.Persistent.EntitlementServiceInstaller` composes the shared service.
- IAP, a trusted backend, account synchronization, or project Save code owns
  the actual verified grant and supplies it through `IEntitlementProvider`.

Never expose a general client-side `Grant` operation from the Entitlements
service. A purchase processor or trusted backend grants idempotently, then the
project asks Entitlements to refresh.

## Provider contract

A provider snapshot is atomic and must contain exactly one record for every ID
in the Catalog. Missing, duplicate, or unknown IDs are rejected instead of
silently changing access. An initialized snapshot may mark an individual
record `Unknown`; the service then becomes `Degraded` and retains the last
verified value for that record when one exists.

Caller cancellation stops waiting but does not cancel shared initialization or
refresh work. Service shutdown owns final cancellation. The DI scope disposes
the provider and service; implementations must remove callbacks and release
network, platform, or storage ownership exactly once.

## Startup composition

1. Create `Unity Architect/Entitlements/Catalog` and add stable IDs.
2. Implement a project `UnityEntitlementProviderFactoryAsset` that creates a
   fresh runtime provider. The ScriptableObject must not retain session state.
3. Add `EntitlementServiceInstaller` to the Persistent scene and assign both
   assets.
4. Add `InitializeEntitlementsGameFlowStep` after the provider's prerequisites
   and before Advertising or any paid-content decision.

No scene or GameFlow asset is changed automatically. Use a bounded GameFlow
timeout/failure policy so a provider outage cannot hold the Loading screen
indefinitely.

## Advertising

Create `Unity Architect/Advertising/Access Policies/Entitlement`, select the
same Entitlement Catalog and the stable ad-free ID, then assign that policy to
`AdvertisingServiceInstaller`.

Placements without `SuppressWhenAdFree` are unaffected. Suppressible placements
are blocked while Entitlements is uninitialized, failed, degraded, unknown, or
reports the ad-free entitlement active. This fail-closed behavior prioritizes
not showing ads to a player whose paid state cannot currently be trusted.

## Validation boundary

Compilation validates contracts and assembly direction only. Backend truth,
cross-device purchase synchronization, subscription expiry, offline cache
policy, account switching, restore, and frame-time impact require validation
with the concrete project provider and target-device builds.
