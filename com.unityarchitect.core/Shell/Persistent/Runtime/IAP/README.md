# IAP packs

What the game sells and how a purchase reaches the player. The store side (connecting, pending orders,
confirmation, server verification) belongs to the core [IAP module](../../../../../UnityArchitect/Modules/IAP/README.md);
this folder decides what an order gives.

## Parts

| Part | Role |
| --- | --- |
| `IAPPack` | One store product and what it gives: rewards (`RewardEntry`: kind and amount), a purchase limit (0 = no limit), the packs that replace it (`Replaced By`: once one of them was bought this pack is no longer sold, such as a plain ad removal next to a bigger pack that includes it) and an optional sale, when a cheaper sale product replaces it between two UTC times (`yyyy-MM-dd HH:mm`). |
| `IAPPackCatalog` | The packs in Shop order. A store product belongs to at most one pack. |
| `IAPPackPurchaseProcessorFactory` | The purchase processor asset for `IAPConfiguration`. Registers the pack services below. |
| `IAPPackService` | The offers now (`GetOffers`: packs not sold out and not replaced by a bought pack, the product to buy, the full-price product and end of a sale) and `Changed` after a pack purchase is saved, also for the packs it replaces. |
| `IIAPPurchaseReporter` (core IAP module) | Optional: sends each new purchase to the game's server or to an attribution service. |

## How an order is granted

1. The store reports an order; the core service hands it to the processor.
2. The processor finds the pack that sells the product (main or sale product) and grants the pack's rewards
   through `RewardService` with the grant id `iap_<order id>`. The same grant counts the purchase
   (`iap_pack_<pack id>`, progress section `iap.packs`), so rewards and the count are saved together.
3. Saved: the order is `Fulfilled` and the core confirms it. The same order arriving again pays nothing and is
   confirmed again.
4. Not saved (progress closed, save failed, cancelled): the order is `Deferred` and stays pending at the store; the
   core retries it, for example at the next start. An order for a product no pack sells is `Rejected`.

The Shop or a popup never grants anything: it calls `IIAPService.PurchaseAsync` and shows the result. Listen to
`RewardService.Granted` (source `purchase`) to play a claim animation.

Limits: the reward ledger remembers the latest 256 grant ids of all sources, so an order replayed after more than
256 later grants would pay again. A restored non-consumable on a new install is granted again on purpose.

## Use

1. Add the store products to the `IAPCatalog` (*Tools > Unity Architect > IAP > IAP Manager*).
2. Create one `IAPPack` per product (*Create > Game > IAP > Pack*) and list them in an `IAPPackCatalog`.
3. Create an `IAPPackPurchaseProcessor` (*Create > Game > IAP > Pack Purchase Processor*), assign the catalog, and
   assign it as the purchase processor of the `IAPConfiguration`.
4. Every reward kind of a pack needs a handler: currencies come from the Rewards config, other kinds from the
   feature that owns them (`IRewardHandler`).

5. A pack that removes ads grants the reward kind `remove_ads`. It works when the advertising configuration uses
   `AdRemovalPolicyFactory`: the formats it lists stay off for good, on this launch and the next ones.
   A rewarded ad whose format is removed, by the pack or by the Debug sheet, gives its reward without an ad: show
   rewarded ads through `GameRewardedAds` (`CanShow`, then `ShowAsync` or `ShowResultAsync` for the whole result),
   never the advertising service directly, which blocks a removed format.

## Restored packs: Claim

When the store reports a **non-consumable** the player owns (every start on Android and iOS, after a reinstall or on
a new device, and after Restore on iOS) and this save has not paid its order, the pack is not paid silently:

- `IAPPackPurchaseProcessor` confirms the order but keeps it in `IAPPackClaims` instead of granting it.
- `IAPPackOffer.IsClaimable` is true; the Shop row's price reads **Claim** (`ui.shop.claim`, `ShopPackItem.IsClaim`).
- Any `IAPPackPurchases.PurchaseAsync` of that pack claims it instead of calling the store: the rewards are paid
  with the order's grant id `iap_<order id>` (once), fly from the button and report `resource_earn` with reason
  `purchase`. No `iap_purchase`, no server report.
- Consumables left pending and new purchases are still paid at once. Claims live in memory; the store reports owned
  products again on the next start.
- `IAPPackClaims.HasAny` is true while any pack waits; the
  [Restore Purchases button in Settings](../../../README.md#restore-purchases-in-settings) uses it for its message.

## Shop

The Shop popup (`Menu/Shop`) lists the packs on sale with their store price. Each pack can carry Shop art:

- **Icon**: the pack's art, such as a coin pile, shown in the row's icon slot at its own size.
- **Shop Style**: the row template the pack uses. `ShopView` > Sections pairs each template (its `ShopPackView`
  names the style) with the list it fills, so bundles can sit in a column and coin packs in a grid. A pack without
  a style uses the default row.
- **Sold In Shop**: on by default. Turn it off for a pack sold only from its own popup, such as an offer shown when
  a level is lost; it stays in the pack catalog, so buying, restoring and paying it work the same.

A row drawn from art can leave the title and rewards texts empty and use the pack icon, a currency amount (such as
4400 on a coin pile) and one `ShopRewardView` per reward: the reward's own **Icon** when the pack sets one (such as a gift box for
5000 coins), otherwise its kind's icon (`RewardIcons`), and its amount,
`x1` for an item. Open the Shop with `ShopOpenButton` on any button, such as the plus of a coin counter: it sends a
`ShopRequest` with its tracking placement, so `iap_show` and `iap_click` report where the Shop was opened from.
Code opens it the same way: `new UINavigationRequest(route, new ShopRequest(placement))`.

The shell ships an example: `Persistent/Configs/Services/IAP/Packs` (Starter Pack once, a small coin pack, a large
coin pack with a sale) and the Shop popup that lists them. A game replaces the catalogs with its own through its
feature set.

## Packs outside the Shop

The parts in `Menu/Shop/Runtime/PackOffer` sell packs of the same catalog from other places, through the same purchase
and tracking as the Shop. The packs are usually **Sold In Shop** off.

**A popup for one pack**, such as Remove Ads:

1. Make a popup prefab with `PackOfferPopupNavigationTarget` on its root, a `PackOfferPopupView` (a `ShopPackView` row and
   a close button) and a `PackOfferPopupPresenterBinder` listed in the popup's `ViewRoot`. Assign the pack and the
   placements, and add the popup to the UI Navigation catalog.
2. Put a `PackOfferButton` on the screen that opens it: the button, the content to hide, the pack, the popup route and the
   placement. List it in the screen's `ViewRoot` binders, or a tap does nothing.

The popup closes and the button hides once the pack is sold out, also after a restore.

**Rows in a popup of the game's own**, such as a revive offer: create one `PackOfferRow` per `ShopPackView` with
`PackOfferRow.Services.From(provider)`, `Start` it with the screen and `Stop` it when the screen closes. `Bought` and
`SoldOut` tell what happened, `PurchasingChanged` when to lock the rest of the screen, `SetBlocked` turns the row off.
For several packs, slide the rows with
[`UGuiPageCarousel`](../../../../../UnityArchitect/Modules/Presentation/README.md#page-carousel): start each row with
`shown: false` and call `TrackShown` from `PageShown`, so `iap_show` counts only the packs the player saw.

A row leaves out the remove-ads reward, which the art shows, and draws no full price or end of a sale; a pack on sale
still shows and charges its sale price.

## Reporting purchases to a backend

Assign a reporter to the processor asset to send every new (not restored) fulfilled purchase to one backend, for
revenue or attribution. The reporter decides where revenue goes: the game's server when it verifies purchases (and
forwards revenue to attribution itself), or an attribution provider's reporter, such as Adjust's, when it does not.
`IIAPPurchaseReporter` and `IAPPurchaseReporterFactoryAsset` live in the core IAP module
(`UnityArchitect.Systems.IAP`, `UnityArchitect.Platforms.Unity.IAP`). For the game's server:

1. Derive `IAPPurchaseReporterFactoryAsset` in the game and return an `IIAPPurchaseReporter` that posts an
   `IAPPurchaseReport` (order and transaction id, product, platform, receipt or Apple JWS, store price and
   currency) in the backend's format.
2. Return `Sent` when the backend accepted it, `RetryLater` on a network or server problem and `Discard` when the
   backend will never accept it.

Reports wait in a saved queue (`reportQueueSaveKey`, at most 50, oldest dropped). They go out in order after each
purchase, when the IAP service starts, when the connection comes back and when the app returns to the foreground;
while any are left, `IAPPurchaseReportRetry` tries again after 10 seconds, then twice as long each time up to 5
minutes. A report that ends in `RetryLater` or an exception stays and goes after the others next time; three failures
in a row stop the flush, since the backend is then likely down.
Reporting never blocks a purchase: the pack is already granted and confirmed. To refuse unverified purchases
instead, use the core module's server verification, which runs before the processor.

Keep backend and store secrets off the client: the reporter asset ships with the game.

### Server reporter

`IAPServerPurchaseReporter` (**Game > IAP > Server Purchase Reporter**) posts each purchase to the game's server
after it was granted. Assign the asset as the processor's **Reporter**.

| Field | Use |
| --- | --- |
| Enabled, Endpoint, API Key | the values used when Remote Config has none. Endpoint is the server address (`https://host:3009`), one for both stores |
| Google Play Path / App Store Path | added to the endpoint per store (`/api/validateGooglePlayReceipt`, `/api/validateAppStoreReceipt`) |
| API Key Header | header that carries the key (`x-api-key`) |
| Timeout Seconds | one request's limit |
| Enabled / Endpoint / API Key **Key** | optional Remote Config keys; a value that is set wins, read for every report. The Endpoint key holds the same server address for both platforms; each store's path is added to it |

The default request is the receipt contract (`IAPServerReceiptFormat`):

| Store | Body |
| --- | --- |
| Google Play | `Receipt`, `test`, `adid`, `deviceId`, `gpsAdId` (the device id when no advertising id) |
| App Store | `Receipt`, `PurchasePrice`, `CurrencyCode`, `test`, `adid`, `deviceId`, `idfa`, `idfv` |

`test` is true only in the Editor; every device build, development builds included, sends false. The server answers
`{"valid": bool, "error": string}`; a refusal (HTTP 4xx) is logged with the start of the server's answer.

| Answer | Outcome |
| --- | --- |
| 2xx with `valid: true` | sent |
| 2xx with `valid: false` or unreadable, other 4xx | dropped with a warning |
| no connection, timeout, 408, 429, 5xx | sent again later |
| turned off or no endpoint, while the keys are used and Remote Config has no cached or fetched values yet | sent again later |
| turned off, no endpoint, no receipt (simulated purchase) | dropped without a request |

Ids come from the registered `IIAPDeviceIdSource`: the Adjust Services installer adds the Adjust id and the
advertising id (each waits at most 5 s, else empty); without it, Unity's device id and the iOS vendor id. For another
server contract, derive the asset and override `CreateFormat`. The reporter never logs the API key or the endpoint.
When the server forwards revenue to an attribution service, do not also assign that service's reporter, so a purchase
is not counted twice.
