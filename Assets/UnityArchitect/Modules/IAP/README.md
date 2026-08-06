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
- `Game` owns the concrete `UnityIAPPurchaseProcessorAsset`, optional
  `UnityIAPServerVerificationAsset`, backend calls, entitlement grants,
  analytics, and scene/GameFlow composition.
- Raw `UnityEngine.Purchasing` types never leave the Unity adapter.

The purchase order is processed in this order:

1. Unity IAP reports a pending or restored order.
2. Optional server verification sends its receipt or Apple JWS to the project
   backend.
3. The project fulfillment processor grants or synchronizes the entitlement
   idempotently.
4. Only a `Fulfilled` result confirms a pending store order.

`Deferred`, `Rejected`, cancellation, verification errors, confirmation errors,
and grant failures leave the order pending so it can be reconciled again.

## Authoring

1. Create `Unity Architect/IAP/Catalog`.
2. Select the Catalog and use **Create Product...** to enter the stable app ID,
   product type, optional Google/Apple IDs, and offline metadata. The popup
   rejects invalid or project-wide duplicate IDs and rolls the asset back if
   final validation fails.
3. Use **Validate Catalog** to detect invalid or duplicate IDs.
4. Derive a project fulfillment asset from
   `UnityIAPPurchaseProcessorAsset`. Entitlement grants or synchronization must
   be idempotent by transaction/order ID.
5. Add `IAPServiceInstaller` to the Persistent scene and assign the Catalog and
   processor asset.

To enable S2S verification, derive a project adapter from
`UnityIAPServerVerificationAsset`, enable **Use Server To Server Verification**
on the installer, and assign that asset. The adapter sends the store proof to
your backend; the backend owns Apple/Google credentials and store verification.
The client asset must contain no backend or store secret.

Verification decisions have explicit ownership:

- `Verified`: continue to project fulfillment.
- `Deferred`: temporary network/backend/proof problem; do not grant or confirm.
- `Rejected`: invalid or mismatched proof; do not grant or confirm.

An exception or caller cancellation is treated as deferred by the service and
the order remains retryable. A server verifier returning `Verified` must bind
the response to the requested product and transaction/order ID; a generic HTTP
success is not sufficient evidence.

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
