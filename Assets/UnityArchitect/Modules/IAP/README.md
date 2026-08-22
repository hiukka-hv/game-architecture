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

1. Open `Tools > Unity Architect > IAP > IAP Manager` and create an
   `IAPConfiguration` plus its Catalog.
2. Add and edit stable app IDs, product types, store IDs, ordering, and offline
   fallback metadata directly in the Manager's compact product list. Validation
   is shown inline after real edits or an explicit refresh.
3. Assign an existing concrete `UnityIAPPurchaseProcessorAsset`, or use
   **Create / Generate Processor...**. A generated project script is editable
   and deliberately returns `Deferred` until its TODO grants and persists the
   entitlement idempotently by transaction/order ID.
4. Assign the Catalog and processor to `IAPConfiguration`, then let the
   consuming project's Persistent installer compose
   `new UnityIAPModule(configuration)`.

To enable S2S verification, enable **Use Server Verification** and assign an
existing concrete `UnityIAPServerVerificationAsset`, or generate an editable
project adapter from the same section. Its safe template returns `Deferred`
until implemented. The adapter sends store proof to your backend; the backend
owns Apple/Google credentials and store verification. The client asset must
contain no backend or store secret.

Verification decisions have explicit ownership:

- `Verified`: continue to project fulfillment.
- `Deferred`: temporary network/backend/proof problem; do not grant or confirm.
- `Rejected`: invalid or mismatched proof; do not grant or confirm.

An exception or caller cancellation is treated as deferred by the service and
the order remains retryable. A server verifier returning `Verified` must bind
the response to the requested product and transaction/order ID; a generic HTTP
success is not sufficient evidence.

Prefer `IAPProductReference` on serialized gameplay fields. Its Inspector
selects from valid Catalog products and reports a removed ID without creating a
second product asset:

```csharp
[SerializeField]
private IAPProductReference removeAdsProduct;

IAPPurchaseResult result = await iap.PurchaseAsync(
    removeAdsProduct,
    cancellationToken);
```

The original `PurchaseAsync(string, ...)` overload and `[IAPProductId]` string
selector remain available for code-driven and backward-compatible usage.

## Startup flow

After a project-owned Persistent installer configures `UnityIAPModule`, add a
project-owned `GameFlowStep` that resolves `IIAPService` and awaits
`InitializeAsync`. Put it in the parallel **Preload Menu and Startup Data**
phase with a bounded timeout and `RetryThenContinue`; Store availability must
not hold the Loading screen indefinitely or prevent entry to Menu.

Initialization connects to the current store, fetches localized products, and
then reconciles existing purchases. A purchase-fetch failure produces a
`Degraded` snapshot: localized products can remain visible, while the app can
remain purchasable when the store still reports available products and can
retry initialization or pending reconciliation later. All Unity Purchasing
calls are marshalled through `IMainThreadDispatcher`; initialization, restore,
and confirmation callbacks are bounded by the Configuration timeouts.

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
