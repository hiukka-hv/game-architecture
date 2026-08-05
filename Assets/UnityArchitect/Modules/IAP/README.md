# IAP

Production-oriented Unity IAP v5 integration with engine-independent purchase
contracts, explicit fulfillment ownership, immutable runtime snapshots, and a
small Catalog authoring workflow.

## Ownership

- `UnityArchitect.Systems.IAP` owns service state, product/order snapshots,
  purchase coordination, cancellation behavior, and the fulfillment contract.
- `UnityArchitect.Platforms.Unity.IAP` owns `StoreController`, Unity Purchasing
  types, store callbacks, platform IDs, receipt extraction, and main-thread
  access.
- `Game` owns the concrete `UnityIAPPurchaseProcessorAsset`, backend calls,
  entitlement grants, analytics, and scene/GameFlow composition.
- Raw `UnityEngine.Purchasing` types never leave the Unity adapter.

The module never confirms a pending store order until the project processor
returns `Fulfilled`. `Deferred`, `Rejected`, cancellation, verification errors,
and grant failures leave the order pending so it can be reconciled again.

## Authoring

1. Create `Unity Architect/IAP/Catalog`.
2. Select the Catalog and use **Add Product** to enter the stable app ID,
   product type, optional Google/Apple IDs, and offline metadata. The popup
   rejects invalid or project-wide duplicate IDs before changing the asset.
3. Use **Validate Catalog** to detect invalid or duplicate IDs.
4. Derive a project fulfillment asset from
   `UnityIAPPurchaseProcessorAsset`. Verification and entitlement grants must
   be idempotent by transaction/order ID.
5. Add `IAPServiceInstaller` to the Persistent scene and assign the Catalog and
   processor asset.

Use `[IAPProductId]` on serialized string fields to select Catalog products
instead of retyping IDs.

## Startup flow

Create an `InitializeIAPGameFlowStep` asset only after the Persistent installer
is configured. Put it in the parallel **Preload Menu and Startup Data** phase.
Use a bounded timeout and `RetryThenContinue`; Store availability must not hold
the Loading screen indefinitely or prevent entry to Menu.

Initialization connects to the current store, fetches localized products, and
then reconciles existing purchases. A purchase-fetch failure produces a
`Degraded` snapshot: localized products can remain visible, while the app can
retry initialization or pending reconciliation later.

No scene or pipeline asset is wired automatically by the module.

## Runtime usage

Resolve `IIAPService` from the current shared service provider:

```csharp
IAPServiceSnapshot snapshot = iap.Current;
IAPProductSnapshot product;

if (snapshot.CanPurchase &&
    snapshot.TryGetProduct(productId, out product))
{
    IAPPurchaseResult result =
        await iap.PurchaseAsync(productId, cancellationToken);
}
```

Caller cancellation stops waiting for the result; it cannot cancel a native
store dialog or transaction already accepted by the platform. Store callbacks
continue to reconcile and fulfill the order safely.

Subscribe to `Changed` to update Shop availability and localized metadata.
Subscribe to `PurchaseCompleted` for presentation feedback only. Do not grant
currency or ownership from UI callbacks; grants belong exclusively in the
purchase processor.

## Restore and receipts

- Google Play restores known purchases during the first purchase fetch.
- Apple applications must expose a user-facing Restore Purchases action that
  calls `IIAPService.RestoreAsync`.
- Apple server verification should prefer the StoreKit 2 JWS representation.
- Never store backend secrets in Catalog assets or log receipts, authorization
  values, advertising IDs, or device identifiers.
- Confirmed orders discovered during restore are passed through the same
  idempotent processor but do not require store confirmation again.

## Validation boundary

Compilation validates API and assembly compatibility. Store sandbox behavior,
receipt verification, entitlement idempotency, restore, interrupted purchases,
and frame-time impact require Play Mode and target-device validation with real
project products.
