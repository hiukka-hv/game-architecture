# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.14`.
- `com.unityarchitect.threading@0.1.0-beta.2`.
- Unity In-App Purchasing `5.4.2`.

Unity IAP is a direct package dependency. Threading owns its own external
consumer requirements; this package does not add a separate UniTask
requirement.

## Adoption

Open `Tools > Unity Architect > IAP > IAP Manager`. Create an
`IAPConfiguration` and Catalog, then add, edit, reorder, and validate store
products in the embedded compact list. Assign a project-owned
`UnityIAPPurchaseProcessorAsset`, then validate. In the consuming project's
Persistent installer, compose `new UnityIAPModule(configuration)` and initialize
`IIAPService` from a bounded GameFlow startup step. The package does not assume
a Game-owned installer type or scene hierarchy.

The Manager can create an asset from a concrete project implementation or
generate an editable project processor script. Generated processors are
fail-closed: they return `Deferred` until the TODO grants and persists the
consuming game's User Data idempotently by order or transaction ID. Only a
`Fulfilled` result confirms a pending store order. Deferred, rejected,
cancelled, verification, grant, and confirmation failures remain retryable.

Optional server verification is configured on `IAPConfiguration` through a
project-owned `UnityIAPServerVerificationAsset`. The Manager can create an
existing concrete implementation or generate a fail-closed editable adapter.
Credentials and store secrets belong on the backend, never in Unity assets.

For gameplay fields, serialize `IAPProductReference` and choose the product
from the Catalog-backed Inspector selector. Pass that reference directly to
`PurchaseAsync`. The string overload remains available for compatibility, but
serialized references avoid typed IDs and reject empty or removed products
before opening the store.

## Runtime

Use `IAPServiceSnapshot.CanPurchase` for purchase capability; a degraded
purchase-history fetch can coexist with available products. Unity Purchasing
calls are marshalled through `IMainThreadDispatcher`, and initialization,
restore, and confirmation callbacks use bounded Configuration timeouts.

Caller cancellation stops waiting but cannot cancel a native store transaction
already accepted by the platform. Store callbacks continue fulfillment and
confirmation safely. Apple builds must expose a Restore Purchases action;
Google purchase reconciliation occurs during initialization.

## Validation boundary

Editor tests validate ordering, retry ownership, cancellation, restore
delegation, verification rejection, and configuration validation. Real store
sandbox products, receipts/JWS, interrupted purchases, reinstall/restore,
subscription changes, backend idempotency, and frame impact require target
device validation before release.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
