# Tracking

Turns what the shell's services already report into analytics events, so games track the same things without
calling analytics from gameplay. Event and parameter names follow the studio's tracking template and are
lowercase snake_case; durations are in milliseconds. Everything goes through `IAnalyticsService`, so consent and collection policy apply.

## Events

| Event | Parameters | Source |
|---|---|---|
| `resource_earn` | `resource_type`, `resource_name`, `resource_amount`, `reason`, `placement` | `RewardService` grants (Rewards) |
| `spend_resource` | same as `resource_earn` | `Wallet.TrySpendAsync` (Rewards) |
| `ad_request` | `ad_format`, `placement`, `is_load` | `GameRewardedAds.ShowAsync`, before the ad; not for removed formats |
| `ad_impression` | `ad_format`, `ad_platform`, `ad_source`, `placement`, `value`, `currency` | revenue paid for a shown ad |
| `ad_complete` | `placement`, `result`, `is_rewarded` | a fullscreen or rewarded ad closing |
| `iap_show` | `placement`, `show_type` (`shop` / `pack`), `pack_name` (`null` for a Shop, packs joined by `,`) | the Shop opening; offers call `IapPromotionTracking.TrackShow` |
| `iap_click` | same as `iap_show` | a buy tap; offers call `IapPromotionTracking.TrackClick` |
| `iap_purchase` | `placement`, `show_type`, `pack_name` from the click, `price`, `order_id`, `currency` when not USD | new purchases, once each, when the pack is paid (with the pack processor: before the store confirms, so a late or failed confirmation never loses it); restores and claims are left out |
| `loading_start` / `loading_finish` | `placement`, `load_time` (ms) on finish | start-up until the first playable scene |
| `feature_open` / `feature_close` | `feature_name`, `placement` on open, `open_index`, `feature_duration` (ms) on close | the popups `TrackingConfig` lists as features |
| `feature_first_show` | `feature_name`, `placement` | `FeatureTracking.TrackFirstShow`, once per player |

`ad_format` is upper case: `REWARDED`, `INTER`, `BANNER`, `MREC`, `APP_OPEN`.

`placement` is where the event fires, picked from the game's list: a reward claimed on the win popup is `level_win`,
a rewarded ad for a booster `buy_booster`. Ad events report the tracking placement passed to
`GameRewardedAds.ShowAsync(placementId, trackingPlacement)` or set with `AdTrackingPlacements.Use` before a
fullscreen ad, else the ad placement id. The IAP events report where the Shop or pack offer was opened; a pack bought there reports in `resource_earn`
the screen's `Earn Placement` (a `ResourceEarn` placement such as `shop`), or the opening placement when that is
empty.

User properties: `debug` (sandbox builds), `balance_<currency>_n`, and `balance_<name>_n` for each other reward
kind the config names (below), sent only when they change.

## Configuration

`TrackingConfig` (*Create > Game > Tracking Config*, supplied through the game's feature set Configs) holds:

- **Placements** per kind (`Iap`, `Ad`, `ResourceEarn`, `ResourceSpend`, `Loading`, `Feature`). A field that reports one uses
  `[TrackingPlacement(TrackingPlacementKind.Iap)]`, so the Inspector offers only the game's own placements, as the
  Shop's `Tracking Placement` does.
- **Resource types**: reward kinds by prefix, such as `booster_` → `booster`, reported without the prefix. Currencies
  are `currency`; any other kind is an `item`.
- **Resource names**: the `resource_name` of one kind when the plan names it differently, such as
  `booster_complete_order` → `grip`. A named kind whose reward handler is an `IRewardBalanceSource` also reports
  its balance as `balance_<name>_n`; unnamed kinds report none.
- **Earn reasons**: the `reason` of each reward source (`level_win` → `reward`, `rewarded_ad` → `watch_ads`…).
  Spend reasons are `SpendReason` values or a feature's own.
- **Features**: the game's features, each a popup route (`[PopupRoute]`) and its `feature_name`. Popups not listed,
  such as win, lose or pause, send no feature events; the list is empty until the game has features. The button that
  opens a feature calls `FeatureTracking.SetOpenPlacement(feature, placement)` first.

A game that needs more settings subclasses `TrackingConfig`. Without a config the defaults apply.


## Parts

- `TrackingServiceInstaller` (`Scenes/Application/Persistent.unity`, `TrackingService`) — ads, purchases,
  loading and user properties. An observer is skipped when analytics or its service is missing.
- `FeatureTrackingInstaller` — one per scene with popups, next to the scene's UI navigation installer
  (`MenuServices` in `Menu.unity`; templates add it to their gameplay scene).
- `ITrackingUserPropertySource` — register with `services.AddSingletonToCollection<ITrackingUserPropertySource>(…)`
  to add user properties.
- `IapPromotionTracking` — resolve it in a screen that offers packs and call `TrackShow` / `TrackClick` with a
  `[TrackingPlacement(Iap)]` field; pass the product id to the click so the purchase reports the same placement.
- `FeatureTracking` — keeps `open_index` and first shows across sessions (save key `tracking_features`); call
  `TrackFirstShow` when a feature's entry point first appears.
- `TrackingObserver` — base for new observers: subscribe while the scope lives, unsubscribe on shutdown.

## Not tracked here

- `level_start` / `level_end` / `level_exit` belong to the level template (`template/level-base`), which owns the level flow.
- `ad_request` has no `load_time`: the advertising module does not measure load time yet. Fullscreen ads that do not
  go through `GameRewardedAds` send no `ad_request`.
