# Tracking

Turns what the shell's services already report into analytics events, so games track the same things without
calling analytics from gameplay. Event and parameter names follow the studio's tracking template and are
lowercase snake_case; durations are in milliseconds. Everything goes through `IAnalyticsService`, so consent a## Events

| Event | Parameters | Source |
|---|---|---|
| `resource_earn` | `resource_type`, `resource_name`, `resource_amount`, `reason`, `placement` | `RewardService` grants (Rewards) |
| `spend_resource` | same as `resource_earn` | `Wallet.TrySpendAsync` (Rewards) |
| `ad_request` | `ad_format`, `placement`, `is_load` | `GameRewardedAds.ShowAsync`, before the ad; not for removed formats |
| `ad_impression` | `ad_format`, `ad_platform`, `ad_source`, `placement`, `value`, `currency` | revenue paid for a shown ad |
| `ad_complete` | `placement`, `result`, `is_rewarded` | a fullscreen or rewarded ad closing |
| `iap_show` | `placement`, `show_type` (`shop` / `pack`), `pack_name` (`null` for a Shop, packs joined by `,`) | the Shop opening; offers call `IapPromotionTracking.TrackShow` |
| `iap_click` | same as `iap_show` | a buy tap; offers call `IapPromotionTracking.TrackClick` |
| `iap_purchase` | `placement`, `show_type`, `pack_name` from the click, `price`, `order_id`, `currency` when not USD | new successful purchases; restores are left out |
| `loading_start` / `loading_finish` | `placement`, `load_time` (ms) on finish | start-up until the first playable scene |
| `feature_open` / `feature_close` | `feature_name`, `open_index`, `feature_duration` (ms) on close | popups of a scene |
| `feature_first_show` | `feature_name` | `FeatureTracking.TrackFirstShow`, once per player |

`ad_format` is upper case: `REWARDED`, `INTER`, `BANNER`, `MREC`, `APP_OPEN`.

User properties: `debug` (sandbox builds) and `balance_<currency>_n`, sent only when they change.

## Configuration

`TrackingConfig` (*Create > Game > Tracking Config*, supplied through the game's feature set Configs) holds:

- **Placements** per kind (`Iap`, `Ad`, `ResourceEarn`, `ResourceSpend`, `Loading`). A field that reports one uses
  `[TrackingPlacement(TrackingPlacementKind.Iap)]`, so the Inspector offers only the game's own placements, as the
  Shop's `Tracking Placement` does.
- **Resource types**: reward kinds by prefix, such as `booster_` → `booster`, reported without the prefix. Currencies
  are `currency`; any other kind is an `item`.
- **Earn reasons**: the `reason` of each reward source (`level_win` → `reward`, `rewarded_ad` → `watch_ads`…).
  Spend reasons are `SpendReason` values or a feature's own.

A game that needs more settings subclasses `TrackingConfig`. Without a config the defaults apply.

 values or a feature's own.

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
