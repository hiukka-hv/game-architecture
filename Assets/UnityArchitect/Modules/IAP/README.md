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
- `Game` owns concrete `UnityIAPPurchaseProcessorFactoryAsset` and optional
  `UnityIAPServerVerificationFactoryAsset` implementations, backend calls,
  entitlement grants, analytics, and scene/GameFlow composition. Factories
  receive the application service provider and create ordinary runtime
  processors or verifiers with explicit dependencies.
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
3. Assign an existing concrete `UnityIAPPurchaseProcessorFactoryAsset`, or use
   **Create / Generate Processor Factory...**. A generated project script is
   editable, resolves required project services in `CreateProcessor`, and
   deliberately returns `Deferred` until its TODO grants and persists the
   entitlement idempotently by transaction/order ID.
4. Assign the Catalog and processor to `IAPConfiguration`, then let the
   consuming project's Persistent installer compose
   `new UnityIAPModule(configuration)`.

Server verification is optional on both Editor and player. With **Use Server
Verification** disabled, product loading, purchase, and restore use the normal store
flow without a backend verification step. When enabled, a verifier factory is required
and proof must pass verification before fulfillment; incomplete enabled configuration
is an error and never silently falls back to unverified fulfillment.

To enable S2S verification, enable **Use Server Verification** and assign an
existing concrete `UnityIAPServerVerificationFactoryAsset`, or generate an
editable project factory from the same section. Its safe template returns
`Deferred` until implemented. The created adapter sends store proof to your
backend; the backend owns Apple/Google credentials and store verification. The
client asset must contain no backend or store secret.

The creation menu only offers public, top-level implementations compiled into
a runtime assembly. Test, nested, and Editor-only types are rejected because
Unity cannot serialize them as player-loadable configuration assets. Generated
scripts must be saved below an `Assets/.../Runtime` folder owned by an explicit
asmdef that references the IAP runtime assembly. After compilation, the creator
resolves the generated `MonoScript`, creates its asset beside the originating
Configuration, and assigns it automatically. If compilation or assembly
resolution fails, the Console reports the script, expected type, and recovery
action instead of leaving a silently unassigned field.

The legacy `UnityIAPPurchaseProcessorAsset` and
`UnityIAPServerVerificationAsset` extension points remain valid. They adapt to
the factory contracts by returning themselves, so existing serialized
configuration references and dependency-free project implementations do not
need a migration. Prefer factories for new implementations that depend on
Save, authentication, networking, or another application service.
The factory transfers ownership of each created runtime processor or verifier
to the application service lifetime; it must not return an object owned and
disposed by an unrelated scope.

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
`InitializeAsync`, then `RetryPendingAsync`. The reference Game puts this step
in the parallel **Initialize Analytics, Advertising, and IAP** phase with a
bounded timeout and `RetryThenContinue`; Store availability must not hold the
Loading screen indefinitely or prevent entry to Menu.

Initialization connects to the current store, fetches localized products, and
then reconciles existing purchases. A purchase-fetch failure produces a
`Degraded` snapshot: localized products can remain visible, while the app can
remain purchasable when the store still reports available products and can
retry initialization or pending reconciliation later. All Unity Purchasing
calls are marshalled through `IMainThreadDispatcher`; initialization, restore,
and confirmation callbacks are bounded by the Configuration timeouts.

No scene or pipeline asset is wired automatically by the module.

## Editor purchase simulation

In the Unity Editor, the adapter uses Unity Purchasing's Fake Store controller
for product connection and metadata, but owns purchase confirmation in the
project-owned **Unity Architect Purchase Simulator**. Pressing Buy from the
reference Shop keeps the Shop button busy and presents an Editor-only UI Toolkit
purchase sheet directly over the Game view. It displays the store title,
product metadata, price, purchase type, simulated payment method, and normal
Cancel/Buy actions without opening an Editor window. Confirming creates an
Editor-only pending order that travels through the normal verification,
fulfillment, and confirmation flow; cancelling completes the request as
`Cancelled`. Player builds exclude the simulator assets and call the native
platform store unchanged.

Simulated orders intentionally contain no receipt or Apple JWS. In Editor only,
orders whose platform is exactly `editor-simulator` are verified locally so the
simulator can exercise the real project fulfillment path even when server
verification is enabled. This bypass is compiled out of Player builds and does
not apply to a real or fabricated platform name. Validate the backend itself
with store sandbox proof on the target platform.

For real store orders, an invalid API key, unreachable backend, missing proof,
verifier exception, or caller cancellation must return or become `Deferred`:
payment may already exist at the platform, but the client does not grant the
product or confirm the store order and keeps it pending for a later verified
retry. The generated verifier is an adapter skeleton, not a working backend;
it checks for proof and deliberately remains `Deferred` until project code
performs authoritative verification.

Keep **Use Server Verification** disabled until a real project backend factory
is assigned. The generated verifier is deliberately fail-closed: `Deferred`
means the order remains pending and fulfillment/store confirmation do not run.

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

The reference Game exposes the `shop` route as a keep-alive Addressable popup.
Its presenter reads the configured `IAPProductReference`, renders product and
service snapshots, delegates purchase and restore to `IIAPService`, and only
displays completion status. The Persistent installer owns the module service;
the startup step owns initialization and pending-order recovery; the processor
remains the sole entitlement owner.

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

The local Campaign 5C1 contract group verifies configuration, DI-aware and
legacy composition, initialization ownership and retry, purchase and pending
order coordination, restore delegation, verification decisions, immutable
value contracts, fail-closed Editor generation, and disposal. Current-source
request `3c83ed9af58f40848a32a4c4ec6c5c63` passed all 48 selected tests with
zero compiler diagnostics at source hash
`fedc31254790e1fdfc18a0bd59cd4b5ec66d92d48e608782caf7ee87a33f3516`.

Campaign 5C2 adds a Game-owned non-consumable entitlement consumer. Its
processor factory resolves `IVersionedSaveService`, rejects orders outside the
configured product, and persists the grant plus stable order identity before
returning `Fulfilled`. Duplicate, overlapping, restored-after-restart,
cancellation, invalid-save, and failed-save retry behavior passed 9/9 focused
tests with zero compiler diagnostics in request
`92e91b42d30e4e1a83baea788af7babb` at source hash
`91967632773031efa9a5af1f5bf79699d3dbadaaa5cb72ecc3cebdd276002d45`.

Campaign 5C3 adds the real Game Catalog, Configuration, Persistent installer,
startup step, localized Shop/Restore popup, Menu route, and Addressable
composition. Current-source contract and composition request
`23c829bf322a4047a2d8f16bb0169d97` passed 15/15 tests; Unity lifecycle request
`c67d6f15a13848bd995c262019038210` passed 7/7 tests. Both used source hash
`0444c702dcd9388fc57a2986d631ec03d54df5ad1764e285b7fcb94a7d35a9dd`
with zero compiler errors or warnings. The exact Shop PlayMode fixture also
passed 1/1 through Bootstrap startup, popup reuse, and shutdown; its bridge
callback timed out after writing a fresh passing NUnit XML, so that result is
composite test evidence rather than a passing bridge terminal result.
Bounded authoring and governance checks pass, and the fresh schema-4
architecture manifest passes Doctor 9/9 and evaluation 6/6. Both affected
Unity-generated projects build sequentially with zero errors or warnings.

Store sandbox callbacks, real receipt verification, interrupted native
purchases, provider-side Restore delivery, and target-device behavior and
frame-time impact remain separate provider and device checkpoints.

## Product ID picker context

Open an IAP Product ID picker and select the **Configuration** whose catalog
will be used by this consumer. The picker only offers that catalog's products.
This is temporary Editor authoring context, not a runtime configuration assignment;
a bare serialized product ID does not identify its runtime service owner. After
Inspector/domain recreation, select the context again. Independent catalogs can
reuse the same ID without creating a duplicate within the selected catalog.

Missing IDs remain stored. Repair an invalid catalog in IAP Manager. If a target,
collection order or configuration changes while the picker is open, reopen it
before selecting. Selection validates all targets before writing and supports Undo.


### Editor owner selection

The Manager automatically selects a configuration only when there is one candidate. An explicitly cleared or deleted selection stays unassigned across window serialization; refresh does not switch to another owner. Opening a catalog requires one matching configuration. Select the intended configuration explicitly when several owners exist.


### Product authoring layout

In IAP Manager, select **Products** and assign its Catalog. The layout follows
Localization Manager's **Keys** tab: a 260 px list on the left and **Selected Product**
on the right at widths of 640 px or more. Enter a new ID beside **Add** to open the
existing product creation dialog with that ID, then select a row to edit. Search matches the
Product ID, store IDs, fallback title and summary; filtering never switches the
selected product. The detail pane groups Product, Store Mapping and Offline
Fallback. Store IDs are external identities and may be entered manually; blank
store IDs resolve to the Product ID. Product ID defines new content, not a reference
to another catalog. Existing asset references remain typed selectors.

The selected ID and **Rename / Remove** actions stay above the detail scroll area.
Rename uses **Save / Cancel**; Save rejects empty, malformed or duplicate IDs and
stale catalog state. Other product fields retain serialized immediate editing.
The list and details have independent scrolling. Below the wide-layout threshold,
the list stacks above the details with a bounded height. Configuration Issues can
be expanded separately. Row warnings use cached entry validation and duplicate
identity checks; they do not discover catalogs during each repaint. Cross-catalog
and configuration validation remains in the Manager's Validate workflow.

Selection follows a unique Product ID across reordering. Local ID edits retain the
selected row. If external edits or Undo remove/change the selected identity or make
it ambiguous, selection clears with an explanation; select the intended row again.
Removing a product leaves details unselected, including after Undo restores it.
Changing/clearing the Catalog also clears selection. Removal supports Undo, Cancel,
and rejects a stale catalog or selection after confirmation. Scripts changing
serialized data must use Unity dirty/change notifications; reopen the Manager after
unnotified script edits.

Focused Edit Mode tests cover these authoring-state contracts and snapshot reuse.
Actual mouse/caret behavior, scrolling and layout at widths 240/280/320/480/680/780
still require native Editor acceptance; compilation and state tests do not establish
visual quality or measured repaint performance.
