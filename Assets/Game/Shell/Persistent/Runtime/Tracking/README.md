# Tracking

Turns what the shell's services already report into analytics events, so games track the same things without
calling analytics from gameplay. Event and parameter names follow the studio's existing dashboards and are
lowercase snake_case. Everything goes through `IAnalyticsService`, so consent and collection policy apply.

## Events

| Event | Parameters | Source |
|---|---|---|
| `resource_earn` | `resource_type`, `resource_name`, `resource_amount`, `reason`, `placement` | `RewardService` grants (Rewards) |
| `resource_spend` | same as `resource_earn` | `Wallet.TrySpendAsync` (Rewards) |
| `ad_impression` | `ad_format`, `ad_platform`, `ad_network`, `placement` | advertising service impressions |
| `ad_revenue` | impression parameters, `value`, `currency`, `precision` | paid ad revenue |
| `ad_complete` | `placement`, `result`, `is_rewarded` | a fullscreen or rewarded ad closing |
| `iap_purchase` | `pack_name`, `price`, `currency`, `order_id` | new successful purchases; restores are left out |
| `loading_start` / `loading_finish` | `scene`, `duration_ms` on finish | start-up until the first playable scene |
| `feature_open` / `feature_close` | `feature`, `placement` on open, `duration_ms` on close | popups of a scene |

User properties: `debug` (sandbox builds) and `<currency>_balance`, sent only when they change.

`resource_type` is `currency` for kinds in `RewardsConfig` and `item` for anything else. `resource_earn` reasons are
`RewardSource` values; `resource_spend` reasons are `SpendReason` values or a feature's own.

## Parts

- `TrackingServiceInstaller` (`Scenes/Application/Persistent.unity`, `TrackingService`) — ads, purchases,
  loading and user properties. An observer is skipped when analytics or its service is missing.
- `FeatureTrackingInstaller` — one per scene with popups, next to the scene's UI navigation installer
  (`MenuServices` in `Menu.unity`; templates add it to their gameplay scene).
- `ITrackingUserPropertySource` — register with `services.AddSingletonToCollection<ITrackingUserPropertySource>(…)`
  to add user properties.
- `TrackingObserver` — base for new observers: subscribe while the scope lives, unsubscribe on shutdown.

## Not tracked here

- `level_start` / `level_end` belong to the level template (`template/level-base`), which owns the level flow.
- `ad_request`, `iap_show` and `iap_click` need hooks the services do not raise yet; the shop popup already shows up
  as `feature_open`.
