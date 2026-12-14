# Rewards

The shell's reward system: one way to give the player anything, for every template and game built on `main`.

## Parts

- `RewardItem` — a kind and an amount. Kinds are lowercase snake_case ids owned by the feature that stores
  them (`coin`, `booster_shuffle`); the shell keeps no list of kinds.
- `RewardGrant` — a bundle of items with an id, a source and a placement. The id makes a grant idempotent:
  the same id pays once. Build it from what makes the event unique (`level_win_12`, a purchase order id);
  `RewardGrant.Once` makes a fresh id for one-off grants. Sources are in `RewardSource`; `debug` keeps QA
  grants apart from real earnings.
- `RewardService.GrantAsync` — finds the `IRewardHandler` of every item, applies them all to one PlayerProgress
  draft, records the grant id and commits once: a grant is saved whole or not at all. A grant with an unknown
  kind throws before anything changes. After a save it reports the grant to every `IRewardGrantObserver`
  and raises `Granted`.
- `Wallet` — reads and spends currencies (`TrySpendAsync` never goes below zero). Earning always goes through
  `RewardService`, so every gain has a source.
- `RewardsConfig` (`Configs/Services/Rewards/RewardsConfig.asset`) — the currencies; each gets a wallet
  balance and an icon. Adding `gem` or `heart` is a config row, not code.
- `RewardAnalyticsObserver` — one `resource_earn` event per item and one `resource_spend` per wallet spend
  (`resource_type`, `resource_name`, `resource_amount`, `reason`, `placement`); currencies are typed `currency`,
  other kinds `item`. Silent when the game has no analytics.

Progress sections: `rewards.wallet` (balances, editable in Diagnostics) and `rewards.ledger` (the latest
256 grant ids, read-only).

## Showing a balance

Put a `WalletBalanceView` on a counter (pick the currency with the `[CurrencyId]` dropdown and give it a text
that implements `IUiTextContent`), add a `WalletBalancePresenterBinder` that points at it, and list the binder
in the screen's `ViewRoot` binders. The counter shows the balance when the screen opens and follows every change. Set **Compact From** (for example
100000) to shorten large amounts to `100K` or `1.2M` so they fit the counter; give the text auto size and no wrapping.
A game's currency such as `diamond` goes in its own copy of `RewardsConfig`, supplied by its feature set.

## Extending in a template or game

- New reward kind: implement `IRewardHandler` (write into the draft only) and register it from the feature's
  installer with `services.AddSingletonToCollection<IRewardHandler>(…)`.
- React to grants (fly-to-HUD effects, sounds): subscribe to `RewardService.Granted`, or register an
  `IRewardGrantObserver`.
- Spend: `Wallet.TrySpendAsync(currency, amount, reason, placement)` with a `SpendReason` or the feature's
  own lowercase reason; `Wallet.Spent` reports each saved spend.

`RewardsServiceInstaller` sits in `Scenes/Application/Persistent.unity` after `PlayerProgressInstaller`.
