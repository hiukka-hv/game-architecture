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
- `IRewardBalanceSource` — optional for a handler that also lists its kinds: how much of a kind the player holds,
  so tracking reports `balance_<name>_n` for the kinds the Tracking Config names.

Progress sections: `rewards.wallet` (balances, editable in Diagnostics) and `rewards.ledger` (the latest
256 grant ids, read-only).

## Showing a balance

Put a `WalletBalanceView` on a counter (pick the currency with the `[CurrencyId]` dropdown and give it a text
that implements `IUiTextContent`), add a `WalletBalancePresenterBinder` that points at it, and list the binder
in the screen's `ViewRoot` binders. The counter shows the balance when the screen opens and follows every change. Set **Compact From** (for example
100000) to shorten large amounts to `100K` or `1.2M` so they fit the counter; give the text auto size and no wrapping.
A game's currency such as `diamond` goes in its own copy of `RewardsConfig`, supplied by its feature set.

## Showing rewards arriving
Earning saves at once; **Reward Presentation** only shows it. Any screen that pays calls
`IRewardPresentationService.PresentAsync(new RewardPresentationRequest(items, origin, styleId))`: each item plays a
style from its `origin` (such as the amount on a win popup) into the counter of its kind, and the counter's number
counts up as parts land instead of jumping first. Cancelling stops the animation; the counter still ends on the
real balance.

- **Targets**: every `WalletBalanceView` with its binder is the `IRewardTarget` of its currency while it shows; set
  its **Reward Target** to the counter's icon. Put a counter on the popup itself when the rewards should land there;
  the latest counter on screen receives.
- **Reserve** when the counter shows before the claim, such as a win popup: `Reserve(items)` when it opens keeps the
  old number on every counter of the kind, then present the reservation (`new RewardPresentationRequest(reservation,
  origin)`) when the player claims. Disposing it unpresented shows the real balance at once.
- **No counter on screen**: a currency waits in memory and plays when its next counter shows (for example the
  menu's after a level). Other kinds show where they are used. A closed app loses only the animation.
- **Styles**: `fly` (`FlyRewardPresentationStyle`) bursts the kind's icon from `RewardsConfig` out of the origin and
  flies it in, a few icons per amount, with a small punch and an optional sound per landing; tune it under
  **Presentation** in `RewardsConfig`. Each icon is the `Fly > Icon Prefab`
  (`Persistent/Prefabs/Rewards/RewardFlyIcon`): its Image takes the kind's sprite, and its own Canvas (sorting order
  500) draws it over popups (from 100) and under the level transition cover (1000). Restyle it in a copy of the
  prefab (size, shadow, glow); an empty field is an error. Add a style (chest, big win…) as a class implementing
  `IRewardPresentationStyle` with a `public const string StyleId`, registered with
  `services.AddSingletonToCollection<IRewardPresentationStyle>(…)`; requests and the config's **Default Style** pick it
  with the `[RewardPresentationStyleId]` dropdown.

## Extending in a template or game

- New reward kind: implement `IRewardHandler` (write into the draft only) and register it from the feature's
  installer with `services.AddSingletonToCollection<IRewardHandler>(…)`.
- Icons: a handler that also implements `IRewardIconSource` gives its kinds' icons to `RewardIcons`, which screens
  such as the Shop use; currencies take theirs from the Rewards config. A `RewardEntry` in a pack or offer can set
  its own **Icon**, which `RewardIcons.IconOf(RewardEntry)` draws instead of the kind's.
- React to grants (fly-to-HUD effects, sounds): subscribe to `RewardService.Granted`, or register an
  `IRewardGrantObserver`.
- Spend: `Wallet.TrySpendAsync(currency, amount, reason, placement)` with a `SpendReason` or the feature's
  own lowercase reason; `Wallet.Spent` reports each saved spend.

`RewardsServiceInstaller` sits in `Scenes/Application/Persistent.unity` after `PlayerProgressInstaller`.
