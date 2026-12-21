# Advertising

Advertising is a provider-neutral placement and presentation module. Gameplay
selects `AdvertisingPlacementAsset` references; vendor Ad Unit IDs remain in
provider bindings and never leak into gameplay code.

## Model

One logical placement contains a stable Placement Key, preload policy,
cooldown, and session limit. Its concrete asset type declares provider and Ad
Format identity. Shared abstract format bases own stable runtime behavior:
Banner and MREC use `Display`, Interstitial and App Open use `Fullscreen`, and
Rewarded uses `Rewarded`. There is no Enabled field: a placement present in the
catalog is adopted by the project.

Native is also a Display format, but it owns a provider-native overlay whose
screen rectangle follows a Unity UI `RectTransform`. Display placements do not
use cooldown or a per-session show limit. Fullscreen and Rewarded placements
use those policies; a maximum of `0` means unlimited.

Provider packages add concrete types such as `MaxBannerAdAsset` or
`AdMobBannerAdAsset`. The provider tag is declared on that concrete type while
the Format metadata is inherited from `BannerAdAsset`. Different SDK-specific
fields therefore stay in different scripts without duplicating shared format
semantics. A format only appears in authoring when its concrete provider type
is compiled into the current project.

Each provider owns an explicit binding from placement asset to Android and
Apple Ad Unit IDs. Catalog validation requires every placement to have exactly
one provider binding, rejects duplicate placement keys and Ad Unit IDs, and
checks that the provider supports the selected format and behavior.

## Authoring

Open `Tools > Unity Architect > Advertising > Manager`. Select or create an
`AdvertisingCatalog`, then use **Add Provider**. The menu discovers only
provider packages compiled into the project and prevents more than one asset
of the same concrete provider type in a catalog.

Select the provider to see its concrete Ad Types and placement counts. Creating
an Ad Type constructs that exact provider-specific ScriptableObject, generates
or accepts its stable key, registers it in the catalog, and adds the provider
binding in one Undo-aware operation. Provider and Ad Format are read-only in
the resulting Inspector; provider-specific serialized fields remain editable.
Adding another placement uses no code. Adding a new SDK format requires a new
concrete provider ad class and provider runtime implementation first; it then
appears automatically after domain reload.

In the Unity Editor, every production placement is routed automatically through
the package's visual simulator. Keep the real provider and production placement
assets selected; do not add a Simulation provider or create parallel test
placement keys. The simulator supports Banner, MREC, Native, Interstitial,
Rewarded, Rewarded Interstitial, and App Open formats, including click, close,
reward, and failure controls.
Player builds always use the configured production provider. Production
providers must still be validated with their target SDK on devices.

Placements created before `0.1.0-beta.4` remain supported as legacy assets so
consumer projects do not lose serialized references. Manager never creates new
legacy assets; recreate them as concrete provider ad types during beta rollout.

## Usage

Resolve `IAdvertisingService` once, initialize it, then check, preload and show
by placement id. The ids below are examples; use the ids from your catalog.

```csharp
await advertising.InitializeAsync(cancellationToken);

// Show a rewarded ad and grant the reward only when it was earned.
if (advertising.CanShow("rewarded_extra_life").Allowed)
{
    AdvertisingShowResult result =
        await advertising.ShowAsync("rewarded_extra_life", cancellationToken);

    if (result.RewardEarned)
    {
        GrantExtraLife();
    }
    else if (result.Status == AdvertisingShowStatus.NotReady)
    {
        await advertising.PreloadAsync("rewarded_extra_life", cancellationToken);
    }
}

// Preload ahead of time so the next show is ready.
await advertising.PreloadAsync("rewarded_extra_life", cancellationToken);

// After an "remove ads" purchase, stop showing a placement.
advertising.SetRemoved("interstitial_level_end", true);

// React to paid events, for example to forward revenue to your own reporting.
advertising.RevenuePaid += revenue => OnAdRevenue(revenue);
```

`ShowAsync` returns `Completed`, `RewardEarned`, `Skipped`, `NotReady` or
`Failed`; `Succeeded` is true for the first two. Caller cancellation stops
waiting for the result and does not close an ad the provider already presented.
A custom `IAdvertisingAccessPolicy` can block a placement; a policy that throws
blocks it too and reports a `FailureReported` event with stage `Policy`.

## Runtime components

`UnityAdvertisingScope` resolves `IAdvertisingService` from the containing
scene lifecycle and owns child Advertising components. Add the scope to the
scene root lifecycle participants.

Scope activation is failure-atomic. Each component joins the rollback boundary
before its `Enter` call begins; a failure exits that component and every earlier
attempted component in reverse order. Rollback continues after individual exit
failures and reports the original activation error first. A successful
rollback leaves the initialized scope available for a later enter retry.

Initialization failure is terminal for that scope: every attempted component,
including the failing one, is cleaned up in reverse order. Recreate the scope
after repairing its configuration; do not retry a partially disposed instance.
Component initialization validates placement before acquiring its runtime state
and cleans up subscriptions and lifetime resources if its initialization hook fails.

Disposal attempts all owned cleanup steps and all components even when a hook or
cancellation callback throws. Errors are aggregated, and repeated disposal does
not rerun completed or failed terminal cleanup. A reported cleanup error is not
proof that a failing external provider released its resources.

Pending preparation retains its original service and cancellation token so it
can unsubscribe after its component is destroyed. Late provider success after
owner cancellation cannot become a successful preparation result.
`UnityAdvertisingScopeTests` covers these fault boundaries; passing source
compilation alone does not establish the Unity lifecycle or real-provider result.
The Edit Mode destruction fixture enables `runInEditMode` only on its temporary
instances to exercise Unity callbacks. Production components remain runtime-only;
this fixture does not replace scene-navigation or device-provider validation.

- `UnityAdvertisingView` owns Display load/show/hide/destroy and remembers
  requested visibility while temporarily removed.
- `UnityAdvertisingNativeView` owns a Native Display slot, maps its
  `RectTransform` to the normalized viewport, and synchronizes the
  provider-native overlay with its UI owner.
- `UnityAdvertisingFullscreen` exposes `Show()` and completion/skipped/failure
  UnityEvents.
- `UnityAdvertisingRewarded` exposes `Show()` and grants its reward event only
  when the provider returns `RewardEarned`.

Advanced or non-MonoBehaviour callers may still use `IAdvertisingService`
directly. Display callers use `ShowDisplayAsync` and
`SetDisplayVisibleAsync`; there are no Banner-specific aliases because Banner
and MREC share the same behavior. A Display show request starts loading and
returns `NotReady` immediately when an ad is not ready. Full-screen
`ShowAsync` follows the same rule: it never waits for a load. The
`UnityAdvertisingView` observes readiness and retries only after the provider
reports `Ready`, so gameplay never blocks indefinitely while an SDK loads.
Hide preserves the provider view so it can be shown again. Destroy releases
the provider view and returns the placement to `Unknown`; the next Show starts
its normal create/load path again.

For a Native placement inside a dynamically loaded UI Navigation popup, add
its `UnityAdvertisingScope` to the popup's
`UnityUINavigationScopeLifecycleBridge`. The Native visibility relay hides the
platform overlay as soon as the popup becomes non-interactable or stops
blocking raycasts, removing its click surface while another popup is above it.
It shows again only after the owner resumes and becomes fully interactive.
Orientation and layout changes update the provider only when the normalized
rectangle changes. Scope disposal invokes the component's idempotent destroy
path. The base package supplies the contract and Editor simulator; a vendor is
not advertised as Native-capable until its adapter implements
`IAdvertisingNativeOverlayGateway` and passes device tests.

Only one fullscreen request can own presentation at a time. Caller cancellation
stops waiting; service lifetime owns provider completion and shutdown cleanup.

## Unity display intent and simulation ownership

Display and native components serialize show, hide, and destroy through one
reconciliation worker per component. A later intent is processed after an
outstanding provider operation settles. Disposal queues final destruction
against the captured service and placement, even if component fields have
been cleared. This is asynchronous best-effort cleanup; a service already
disposed or a provider that never settles still requires provider-level shutdown.
Fullscreen and rewarded components recheck activation before dispatch and
suppress callbacks after component disposal, but retain outcomes of a dispatched
show when merely disabled. The simulation gateway validates a replacement catalog
before clearing its current state, owns one fullscreen request, and isolates
observer failures from the simulated outcome.

## Service lifetime and operation ownership

Initialization and fullscreen admission are atomic with disposal. Service shutdown settles initialization and show waiters, attempts all subscription and policy cleanup, and aggregates cleanup errors. Owned workers retain the lifetime cancellation source until they exit. Direct display, preload and native operations link caller and service cancellation. Fullscreen revalidates access, removal, consent and availability after acquiring the presentation lease. A correlated earned reward is preserved when lease release fails; cleanup failure remains visible in the result message. Disposed workers cannot mutate show counters or emit completion notifications. A composite access policy validates all inputs before subscribing and rolls back partial subscriptions, and attempts every owned cleanup on disposal. Router cancellation is checked before committing refreshed provider state.

## Fullscreen presentation ownership

`IAdvertisingPresentationGuard` is an optional project-composition hook around
Fullscreen and Rewarded presentation. The Game project uses it to acquire a
game-clock pause and, when the Input module is installed, an input-suspension
lease. The service releases both only after the provider reports close,
completion, failure, or shutdown. Advertising itself does not depend on Time or
Input, and projects with their own pause policy can supply a different guard.

On Android, MAX can lose the close of a full-screen ad: the player leaves the
app while the ad shows and comes back through the launcher icon, and the
singleTask game activity clears the ad activity above it. When the app resumes
(`MaxSdkCallbacks.OnApplicationStateChangedEvent`) while a show still waits for
its close, the MAX gateway ends that show once the game itself has run for 2
seconds, as if the ad closed, keeping a reward already earned, so the guard's
pause and input lease are released and the next ad loads. A close that arrives
later is ignored. MAX sends the same event when the player returns to the ad from
the store or the home screen; the game stays paused behind the ad, so that time
does not count and the ad keeps its reward and its close. iOS keeps
the ad on screen over a resumed app and waits for the SDK as before.

The Editor simulator uses unscaled IMGUI, so its close/reward/failure controls
remain responsive while the game clock is paused.

## Retrying a failed initialization

`InitializeAsync` may be called again after it failed. When the consent
provider already initialized but ended degraded (for example an offline start),
the retry calls the provider's `RefreshAsync` instead, because providers return
early once initialized. Providers must not re-run native SDK initialization:
the AppLovin runtime calls `MaxSdk.InitializeSdk` once and shares that result,
as AppLovin requires. The module does not schedule retries; the Game's
`AdvertisingRecoveryCoordinator` retries on reconnect or resume, at most every
30 s, also when the start completed but the service cannot request ads
(`Degraded` with `CanRequestAds` false).

When MAX first reports an unsuccessful start and succeeds later, the gateway picks
up the late result by itself. Whenever a degraded gateway becomes ready, the
service preloads its automatic placements.

## Provider callbacks

Gameplay decisions use operation and show results. In particular, grant a
reward only from `AdvertisingShowResult.RewardEarned`. Analytics and diagnostics
may subscribe to the provider-neutral service events:

- `ImpressionRecorded` identifies placement, format, behavior, provider, and
  mediated network.
- `ClickRecorded` reports the same stable placement/provider identity.
- `RevenuePaid` adds currency, value, and normalized precision
  (`Unknown`, `Estimated`, `PublisherDefined`, or `Exact`).
- `FailureReported` identifies initialization, load, refresh, show, or
  visibility failure, including provider error code and scheduled retry data.

Provider adapters translate native SDK callbacks into these records. Gameplay
must not branch on provider error strings or use telemetry callbacks as a
substitute for a show/reward result.

Advanced analytics or diagnostics that need exact vendor semantics can cast
`IAdvertisingService` to `IAdvertisingProviderExtensionResolver`. Request
`IMaxAdvertisingEventSource` with `applovin_max` or
`IAdMobAdvertisingEventSource` with `admob`. Each interface retains the SDK's
own event names and immutable DTOs; provider-specific callbacks are never
collapsed into a shared enum. Reward ownership still comes only from the
provider's actual reward callback and the final show result.

## MAX callback and lifetime ownership

MAX operation admission is rechecked after switching to the main thread.
Fullscreen callbacks capture the current dispatched show owner before being
queued and recheck it before changing state. Load callbacks similarly capture
the existing placement and retry generation. This protects queued callbacks
from changing a replacement owner, but MAX callbacks only identify the ad unit
and format; a callback first received during a later show or load cannot always
be distinguished from that later operation. No synthetic native request ID is
assumed. A known earned reward survives a correlated display failure or disposal.
A failed MAX load is retried after 1, 2, 4... seconds for `Maximum Retry Attempts`, then every `Maximum Retry Delay
Seconds` for as long as the app runs; 0 attempts turns retries off. A game asks for a load at once with
`GameRewardedAds.RequestLoad` when a player looks for an ad and none is ready.
Retry admission requires an operational, consent-allowed, currently registered
placement. Shutdown settles waiters and attempts cleanup even when another
cleanup fails. Consent entry points are serialized per service instance; the
existing SDK runtime and CMP coordinator retain their global ownership. Queued
consent callers recheck disposal before entering and no disposed service
publishes a new consent snapshot.

## MAX Display refresh

MAX Banner and MREC assets expose a provider-specific refresh mode:

- `ProviderDefault` uses the MAX SDK's automatic refresh behavior.
- `CustomInterval` supplies the SDK refresh interval configured on the asset.
- `Disabled` stops automatic refresh while the Display remains visible.

Load/refresh retry is separate from automatic Display refresh. Retry policy
recovers failed loads; refresh policy controls replacement of an already shown
Banner or MREC. Other provider packages may expose different capabilities
without changing the provider-neutral placement or service contracts.

## Runtime Removed state

`SetRemoved(placementKey, true)` is session state, not serialized asset state.
It immediately hides an active Display placement and blocks future preload or
show requests. `SetRemoved(..., false)` restores availability; an active
`UnityAdvertisingView` that still wants to show will recover automatically.

This beta deliberately contains no Remove Ads Package or IAP persistence.
Future User Data, IAP, Remote Config, or debug tooling can drive the same
`SetRemoved` API without changing placement/provider structure.

## Extensible show conditions

Each placement can reference an ordered **Show Conditions** asset list. Every listed
condition must allow presentation; an empty list adds no placement-specific
restriction. Conditions are evaluated for `Present`, not `Preload`, so an ad
can already be ready when gameplay attempts to show it. Existing global access
policies remain supported and can distinguish the two operations through
`IAdvertisingOperationAccessPolicy`.

Project and integration code adds reusable condition asset types by deriving from
`UnityAdvertisingShowCondition` and returning an
`IAdvertisingAccessPolicy`. Implement
`IAdvertisingAccessPolicyChangeSource` when level state, Remote Config, player
segmentation, or another live source can change. The placement Inspector can
select or drag existing assets and discovers installed types for **Create
Condition Asset...**. The same asset can be referenced by multiple placements;
each reference creates its own runtime policy instance. Advertising Manager lists each
placement's condition count and opens the exact asset for editing. Advertising
itself does not reference Game, Save, Remote Config, or a provider SDK.

When a live condition becomes blocked, active Display and Native placements
are hidden. A later allow change wakes listening components so they can
reevaluate their existing show intent. Fullscreen and Rewarded placements only
become eligible; policy changes never present them automatically.

## Ownership boundaries

- `UnityArchitect.Systems.Advertising` owns immutable definitions, snapshots,
  removal state, frequency policy, fullscreen serialization, and results.
- `UnityArchitect.Platforms.Unity.Advertising` owns assets, catalog/provider
  bindings, lifecycle components, automatic Editor Simulation, and Editor
  workflow.
- Vendor adapters own SDK initialization, callbacks, native ad instances,
  provider formats, retries, revenue normalization, and cleanup.
- The base Advertising package has no App Privacy dependency. Advertising
  consent belongs to `AdvertisingConfiguration`; no vendor SDK initializes
  until its selected Primary Consent Provider returns a resolved outcome.
- Exactly one advertising consent provider owns consent UI. Switching between
  MAX CMP and Google UMP preserves provider settings while build synchronization
  disables the unselected interactive flow.
- `AdvertisingConsentSnapshot.IsPrivacyOptionsRequired` says whether the player must be offered a way to change
  consent: Google UMP reports `PrivacyOptionsRequirementStatus.Required`, MAX reports the GDPR region. Game UI shows
  its privacy entry only then and calls `ShowPrivacyOptionsAsync`.
- MAX consent synchronization reads the `AdvertisingConfiguration` the game runs with. A game's own under
  `Assets/` wins over a template's from a package; two at the same layer are an error.
- Consent changes remain authoritative after initialization. Unresolved or
  degraded consent immediately blocks new preload, show, Display, and Native
  provider operations and hides visible Display/Native placements, stopping
  provider auto-refresh through the normal hide path. `Denied` remains a
  resolved limited-serving outcome.

Consent is checked again after fullscreen presentation ownership is acquired
and immediately before the gateway receives `ShowAsync`. An SDK presentation
already accepted before consent changed cannot be retracted safely; it finishes
through the provider close/failure callback while every later request remains
blocked.

Compilation validates contracts and assembly direction only. Consent, real ad
loading/showing, mediated networks, store policy, frame time, allocation, and
native cleanup require Development Builds on target devices.

## Placement ID picker context

Open the placement picker and choose the **Configuration** used by the consumer.
Choices come only from that configuration's catalog, then respect the field's
behavior/format constraints. This temporary Editor context does not assign runtime
composition and must be selected again after Inspector/domain recreation.
Independent catalogs can reuse an ID; duplicate IDs inside the selected catalog
remain unavailable even when their behavior or format differs.

The picker preserves stored missing IDs and rechecks catalog membership and all
serialized targets before writing. If its context changed, reopen the picker.
Valid selections support Undo. Provider setup and placement runtime validation
remain separate responsibilities of the Advertising Configuration.


### Editor owner selection

The Manager automatically selects a configuration only when there is one candidate. A cleared or deleted selection stays unassigned across window serialization. Opening a specific catalog clears an unrelated configuration selection instead of silently showing that owner's catalog. Choose the intended owner in the Configuration field.

## Privacy release checklist

Before a store release with ads consent on:

- The Privacy Policy URL (and Terms of Service URL, if any) on the consent provider asset is the game's real page.
- AdMob: a GDPR message is published for the app in the AdMob Privacy & messaging tab; MAX's CMP shows the same
  Google form.
- iOS: the User Tracking Usage Description is set, and App Review notes say the tracking prompt follows the
  consent form.
- Test once on a device with Debug Geography set to EEA: the form appears, Settings > Account shows Privacy, and
  Manage reopens the form. Set Debug Geography back to off before the release build.
- Analytics: a game released in the EU sets `AnalyticsConfig` to `AlwaysAsk` (the build logs a red error otherwise).
