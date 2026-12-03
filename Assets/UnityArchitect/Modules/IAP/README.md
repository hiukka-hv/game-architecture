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

A processor exception or processing cancellation is treated as deferred by the
service and the order remains retryable. Caller cancellation of a retry stops
only that caller's wait; it does not cancel admitted order processing. A server verifier returning `Verified` must bind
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
and confirmation waits are bounded by the Configuration timeouts. Native fetch callbacks have no request identity; an unresolved fetch remains owned after a caller timeout, and a retry first drains that owner rather than replacing it. If the SDK never completes the callback, recovery requires a fresh store session. Confirmation dispatch is owned by its waiter, not the initiating caller; a timeout or caller cancellation does not redispatch an ambiguous native confirmation. A correlated late callback can settle the owner. Shutdown settles waiters before detaching handlers. The Manager exposes the optional purchase wait timeout separately from store timeouts. Editor verification owns disposal of its wrapped verifier.

Concurrent initialization callers share one service-owned initialization. Caller
cancellation stops only that caller's wait. Disposal closes initialization
admission and cancels waiting callers even if the underlying store task does not
cooperate. A store result or exception received after disposal cannot restore
service state or publish another initialization outcome. A cancelled wait is not
proof that the native store operation has stopped; adapter cleanup remains a
separate lifetime responsibility.

Service disposal attempts every owned store-event unsubscription and lifetime
cleanup even if an event accessor or cancellation callback throws. Active
purchase waiters receive `Unavailable`, and the disposed snapshot is published
before any collected cleanup errors are reported as an `AggregateException`.
Disposal is terminal and is not retried on repeated calls. A cleanup error does
not establish that external resources were released. The service borrows its
store and processor from the application lifetime and does not dispose them.

Public operation admission checks disposal and caller cancellation while holding
the service state lock. Purchase dispatch and order callbacks capture the
service lifetime token before releasing the lock. A callback-triggered disposal
prevents new order-processing ownership; non-terminal observer notifications
stop before the next observer if disposal is detected. Product updates
revalidate service state before committing data obtained from the store.
External operation dispatch and observer invocation occur outside the state
lock, so an operation already admitted before concurrent disposal can still
overlap shutdown. In-flight operation and adapter lifetime remain separate
responsibilities.

The service tracks admitted initialization, purchase-dispatch, order-processing
and restore workers until they exit, including their cancellation registration
cleanup. Disposal cancels the service lifetime and releases initialization and
purchase waiters without waiting for these workers. The lifetime source is
released only after cancellation has returned and the last worker has exited.
The internal lifetime completion task records resource release or a deferred
release failure; it is not a native transaction completion signal.
Restore observes both service and caller cancellation. Every admitted order
processing worker is service-owned, regardless of whether a store callback or
an explicit retry starts it. Processing observes only service lifetime
cancellation. Retry callers wait independently and may cancel their wait without
cancelling a shared worker or admitting further pending tokens.

Retry snapshots contain tokens, not executable order payloads. Each admission
rechecks current pending membership and joins an existing processing worker
before starting a new one. Store callbacks reserve ownership before notifying
observers. Ownership remains registered through result commitment and synchronous
observer notifications; registry removal and completion task settlement occur
together under the state lock. External dependencies and observers execute
outside that lock. Observers must not synchronously wait for their own worker.
The service records successful terminal identities for the current lifetime, without
retaining receipt or JWS. A conflicting terminal token is rejected. Equivalent
redundant non-restored orders without confirmation are ignored; explicit restore
and pending replays may reconcile through the idempotent processor. Equivalent
callbacks arriving during terminal notification do not readmit the settling
worker. The adapter checks both pending and confirmed identities before changing
native ownership. Session state is released on disposal; it is not a durable
transaction or replay ledger.

When fulfillment returns Fulfilled but native confirmation fails, the service
retains the pending order and records that confirmation alone remains outstanding.
A retry of that pending attempt does not invoke the fulfillment processor again.
Only successful confirmation commits a terminal pending purchase. Deferred and
Rejected fulfillment decisions remain retryable. This optimization is scoped to
the service lifetime and does not remove the application's persistent idempotency
obligation. Verification observes cancellation again before entering fulfillment.

An existing pending token is not proof of transaction identity. Compatible
order snapshots share the same non-empty transaction ID, order ID, platform,
and product set (independent of product order), or are the same immutable
order instance. Proof changes do not alone imply different transactions;
compatible proof can refresh a pending snapshot without changing an admitted
worker's immutable payload. A restored callback must not downgrade an accepted
pending confirmation obligation. A newly required confirmation cannot replace
a processing payload, and a token cannot be readmitted during worker settlement.
Conflicting or unproven identities preserve the accepted payload, do not claim
interactive requests, and report a fixed reconciliation diagnostic without
receipts or JWS. A conflicting callback is not a successful reconciliation.

The Unity adapter retains the first native pending order and its immutable
identity snapshot while that mapping is owned. Compatible repeated callbacks
can update domain proof but do not replace the native confirmation target.
Pending, fetched, confirmation and failure callbacks that conflict with the
owned native identity are not allowed to replace it or release its confirmation
waiter. A live pending mapping takes precedence over the adapter's historical
confirmed-token cache. An unproven callback may therefore leave a waiter pending
until its configured timeout. Native pending, restored, confirmation, failure
and deferred callbacks resolve a canonical token only from a non-blank
transaction ID, trimming surrounding whitespace and preserving ordinal identity.
Apple original transaction IDs identify transaction relationships, not individual
purchases. Receipt and JWS are verification evidence, not fallback order tokens.
Missing identity in pending or restored callbacks is reported for reconciliation
without publishing or confirming the order. Missing or malformed confirmation
callbacks cannot settle unrelated waiters. A confirmation without an owned
native pending mapping cannot seed the confirmed-token cache. Live failures
without identity retain the unbound request compatibility policy below.
Provider-specific recovery and durable entitlement deduplication
remain separate responsibilities.
A late fulfillment result cannot initiate confirmation if shutdown is detected
at the confirmation boundary. A transaction already dispatched is not revoked.
Non-cooperative operations can delay source release indefinitely. Application
dependency disposal is still synchronous and requires separate shutdown
coordination for a full graceful-drain guarantee.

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
verifier exception, or processing cancellation must return or become `Deferred`:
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

Purchase waiting timeout is optional and disabled by default, preserving
existing behavior. Enable it in the IAP Configuration to limit the asynchronous
result wait independently of store initialization and callback timeouts.
The enabled duration defaults to 120 seconds and accepts 1–300 seconds.
The domain module accepts a nullable TimeSpan; null disables the timeout.
A timeout returns Deferred only to the waiting caller. It does not publish a
transaction completion event, complete or remove the owned request, cancel
store dispatch or order processing, or grant an entitlement. A later correlated
outcome releases ownership and publishes the actual transaction result.
A duplicate purchase for the same product remains blocked while its outcome is
unresolved. Caller cancellation and service disposal retain their existing
semantics. This timeout bounds asynchronous waiting, not synchronous execution
inside store dispatch or arbitrary dependency calls. Missing callbacks can
still leave a request unresolved; recovery must not infer failure from elapsed
time or automatically repurchase.

The service snapshot exposes immutable, normalized active purchase product IDs
through ActivePurchaseProductIds and HasActivePurchase(productId). These IDs
represent locally owned interactive requests, not all native pending or
deferred transactions. PendingOrderCount separately counts discovered orders.
Use the latest Current snapshot, store CanPurchase and the product-specific
active-request check to determine UI availability. Changed is also published
on request admission and release; observers execute outside the state lock,
so notifications can overlap or be superseded by concurrent operations.
Timeout, caller cancellation, disconnect, reinitialization and successful
restore without a matching outcome do not clear existing request ownership.
Only request completion or service disposal releases local ownership. A
missing callback may still require store-specific reconciliation or a new
service session; neither elapsed time nor a successful restore proves that a
native purchase failed. There is no forced reset or automatic repurchase API.
The snapshot is not a durable transaction ledger.

A newly discovered, non-restored single-product order may capture the active
purchase request for that product, once per request. The captured completion
identity must still match the active request when processing reports a result.
Known order tokens cannot claim a subsequent request when replayed or retried.
The service retains known tokens for its lifetime and releases the captured
completion reference when order processing reports its result. Restored and
multi-product orders remain eligible for fulfillment and transaction
notifications but do not claim interactive single-product requests.
The token history is in-memory correlation state, not a durable deduplication
or fulfillment ledger. Store callbacks that contain only a product ID, or
previously unseen late orders, cannot be perfectly correlated without
additional adapter evidence; product matching is only a candidate association.
A dispatch exception or cancellation can complete its own request only before
an order has captured that request. After capture, the order-processing result
owns completion; the order association is removed atomically with the
completion decision. Dispatch errors cannot replace that result or complete
a later request.

Store failure and deferred notifications can include an order token, historical
origin and single-product metadata without changing the existing store interface
or constructor. Unity IAP supplies its non-empty transaction ID as the failure
token and marks fetched deferred orders as historical. Historical and
multi-product notifications do not complete interactive requests. A known token
can only complete its previously captured request, if that identity still
matches the active product request. A new single-product token can complete an
unbound candidate request. Known tokens are recorded even for non-interactive
notifications so subsequent pending orders with the same token cannot claim a
new request. These notifications still publish purchase results for presentation.
Missing transaction identity retains legacy product matching only for an
unbound eligible live request; it cannot complete a request already captured
by an order. Historical or multi-product failures remain presentation-only.
This fallback cannot distinguish every delayed or duplicate callback. A
tokenless deferred callback cannot reserve a future transaction identity.
The adapter does not manufacture transaction identity from product IDs, receipt,
JWS or Apple original transaction ID. Receipt validation and entitlement
idempotency remain separate responsibilities.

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

## Fulfilling and handling a purchase

Implement `IIAPPurchaseProcessor` to grant the product. It must be idempotent,
because the same order can arrive again after a restart or a restore:

```csharp
public sealed class GamePurchaseProcessor : IIAPPurchaseProcessor
{
    public Task<IAPPurchaseProcessingResult> ProcessAsync(
        IAPPurchaseOrder order, CancellationToken cancellationToken = default)
    {
        foreach (string productId in order.ProductIds)
        {
            if (!entitlements.TryGrant(order.OrderId, productId))
            {
                // Not ready yet (for example the profile is not loaded): retry later.
                return Task.FromResult(IAPPurchaseProcessingResult.Deferred("Profile not ready."));
            }
        }

        return Task.FromResult(IAPPurchaseProcessingResult.Fulfilled());
    }
}
```

Handle the result of a purchase by status. `Deferred` means the order is still
pending and will be retried; do not treat it as a failure.

```csharp
IAPPurchaseResult result = await iap.PurchaseAsync(productId, cancellationToken);

switch (result.Status)
{
    case IAPPurchaseStatus.Succeeded:
        ShowThanks();
        break;
    case IAPPurchaseStatus.Deferred:
        ShowPendingMessage();
        break;
    case IAPPurchaseStatus.Cancelled:
        break;
    default:
        ShowError(result.Message);
        break;
}

IAPRestoreResult restore = await iap.RestoreAsync(cancellationToken);
```

Restored purchases arrive through `PurchaseCompleted` with `IsRestored` set and
reach the same processor. Combine with Advertising by calling
`advertising.SetRemoved(placementId, true)` from the processor when the product
removes ads.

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
