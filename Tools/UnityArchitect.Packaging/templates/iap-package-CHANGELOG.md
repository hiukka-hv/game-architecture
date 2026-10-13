# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Adds `IAPProductReference`, a Catalog-backed Inspector selector, and a typed
  `PurchaseAsync` extension while retaining the original string API.
- Bounds every focused IAP fixture to five seconds and removes the 1,000-frame
  `Task.Yield` polling that could make Unity Test Runner appear stuck.
- Exports provider-neutral IAP product, purchase, restore, verification,
  fulfillment, and immutable snapshot contracts.
- Adds the Unity IAP v5 adapter with default pending-order callbacks,
  fulfillment-before-confirmation, retryable failed confirmations, and bounded
  initialization/restore/confirmation waits.
- Separates store purchase capability from degraded purchase-history state.
- Marshals Unity Purchasing access through the shared main-thread dispatcher
  and removes the IAP module's direct UniTask dependency.
- Adds `IAPConfiguration`, IAP Manager authoring, Catalog product creation,
  validation, and focused Editor tests.
- Improves IAP Manager authoring with an embedded compact product list, inline
  validation, standard per-product foldouts, drag-to-reorder handles, debounced
  project discovery, and fail-closed project script/asset creation for purchase
  fulfillment and optional server verification.
- Declares Core, Threading, and Unity In-App Purchasing `5.4.2` dependencies.
