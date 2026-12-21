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
- **ReserveUpcoming** when the items are not granted yet, such as a pack being bought: the number stands still while
  the store's sheet is open and when the balance grows, then counts up as the items land. Dispose it when nothing is
  granted. `Reserve` there would take the coins off the counter first. Pack purchases and `RewardClaims` use it.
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

### Looks per kind and per request

**Presentation > Kinds** gives one reward kind (picked with the `[RewardKind]` dropdown) its own style, icon prefab,
start, launch and land sounds, amount per icon and maximum icons. A request can override the same fields with a
`RewardFlyOverride` (`new RewardPresentationRequest(items, origin, styleId, fly)`), for example a chest that opens
with its own sound. Each field is taken from the request, else the kind, else the **Fly** default; an empty field
passes to the next. Fly icons are pooled per prefab, so repeated claims create no new objects.

### Targets for any kind

A counter of something that is not a currency, such as a booster button, becomes a target with a `RewardTargetView`
(**Kind**, **Anchor**, optional amount text) and a `RewardTargetPresenterBinder` in its `ViewRoot`. Its amount comes
from `RewardBalances`, which reads currencies from the wallet and other kinds from the handler that implements
`IRewardKindSource` and `IRewardBalanceSource`.

## Claiming rewards

`RewardClaims.ClaimAsync(new RewardClaim(items, source, grantId, placement, origin, styleId, fly, adBonus))` pays
and shows in one call: it holds the counters, saves the grant, then flies the items from `origin`. It returns
once saved; the flight plays on, so the screen stays usable.

- **Grant id**: a claim with an id pays once (`AlreadyClaimed` afterwards, `WasClaimed(id)` to hide its button);
  without one it pays every time.
- **Ad bonus**: `new RewardAdBonus(placementId, multiplier, trackingPlacement)` shows a rewarded ad first and pays
  every item times the multiplier; a skipped ad is `Declined` and pays nothing. When the player removed rewarded
  ads the bonus is paid without an ad. The placement, multiplier and tracking name are the game's config.
- **Failure**: a failed save returns `Failed` with the error and shows nothing; closing the screen mid-flight only
  stops the animation.

For a button with no code, add a `RewardClaimButton` to a `ViewRoot`: rewards, **Source** (`[RewardSourceId]`),
optional **Grant Id**, **Placement**, **Origin**, look overrides and ad bonus fields, and a **Claimed** event. The
button turns off while claiming and once a fixed grant id is paid.

**Buying a pack** with the flight: `IAPPackPurchases.PurchaseAsync(productId, origin)` holds the pack's items,
buys it and flies them from `origin` when the purchase succeeds; any other result shows the real balances. The Shop
uses it with the bought pack's row as the origin.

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
