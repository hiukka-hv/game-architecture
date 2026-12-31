# Adjust

Adjust attribution for Unity Architect (Adjust SDK 5.8). Install `com.adjust.sdk`
(`https://github.com/adjust/unity_sdk.git?path=Assets/Adjust#v5.8.0`); without it this code does not compile in,
so a game without Adjust still builds.

## What it does

| Part | What it sends to Adjust |
| --- | --- |
| `AdjustAnalyticsProvider` | Starts Adjust with the analytics collection state and sends the analytics events listed in the settings as Adjust events. Other events and user properties stay out of Adjust. |
| `AdjustAdRevenueTracker` | The revenue of every paid ad impression from `IAdvertisingService.RevenuePaid`, under the provider's ad revenue source (`applovin_max` → `applovin_max_sdk`, `admob` → `admob_sdk`; an older `max` entry still matches AppLovin MAX), with network and placement. |
| `AdjustAttributionTracker` | Not to Adjust: writes the install's attribution as analytics user properties for every backend: `attribution_id` (adid), `ua_network`, `ua_campaign`, `ua_adgroup`, `ua_creative`. Empty fields are `unavailable`; values are cut to `User Property Value Length` (36, Firebase's limit). |
| `AdjustPurchaseReporter` | Purchase revenue with the transaction id (deduplication), when the game does not verify purchases on its own server. |
| `AdjustIAPDeviceIdSource` | Not to Adjust: gives purchase reports the Adjust id and the advertising id (IDFA / Google Advertising ID), each after at most 5 s, empty before Adjust starts. The Adjust Services installer registers it as `IIAPDeviceIdSource`. |

## API (`AdjustRuntime`)

Resolve `AdjustRuntime` from the services. Track calls return `false` and send nothing before Adjust starts or
while collection is off; global parameters and the push token are kept and applied once Adjust runs.

| Area | Calls |
| --- | --- |
| Events | `TrackEvent(AdjustEventRequest)` (token, `WithRevenue`, transaction and product id, `DeduplicationId`, callback and partner parameters, `CallbackId`); `TrackMappedEvent(eventName)` for the tokens in the settings. |
| Ad revenue | `TrackAdRevenue(AdjustAdRevenueRequest)` (source, revenue, currency, network, unit, placement, impressions) for ad sources outside `IAdvertisingService`. |
| Privacy | `TrackMeasurementConsent(bool)`, `TrackThirdPartySharing(AdjustThirdPartySharingRequest)` (on/off, granular options, partner settings), `GdprForgetMe()`. |
| Global parameters | `SetGlobalCallbackParameter`, `RemoveGlobalCallbackParameter`, `SetGlobalPartnerParameter`, `RemoveGlobalPartnerParameter`. |
| Push token | `SetPushToken(token)` for uninstall and reinstall tracking. |
| State and ids | `IsStarted`, `IsTracking`, `Attribution` and `AttributionChanged`, `GetAdidAsync`, `GetAdvertisingIdAsync` (IDFA on iOS, Google Advertising ID on Android), `GetSdkVersionAsync`. |

Every SDK call runs on Unity's main thread: a call from another thread (such as analytics starting its providers
after an await) is queued on the SDK's dispatcher, and a call that fails is logged as an error.

## Consent

Adjust starts only when analytics collection is first allowed (after the game's consent step), and turning
collection off disables it. Before that, ad revenue and events are skipped and purchase reports wait in the IAP report
queue.

## iOS tracking permission (ATT)

Without it iOS gives no advertising id (IDFA). To ask the player:

1. In `AdjustConfig`, turn on **Request Tracking Permission**. Assign that config to the Adjust analytics provider asset,
   also when the scene has the Adjust Services installer.
2. In `Assets/Adjust/Resources/AdjustSettings.asset`, write the **User Tracking Usage Description** (the text iOS shows in
   the prompt) and keep the App Tracking Transparency framework on. An iOS build stops when either is missing.

The app asks on its first start after loading, before Adjust, analytics, ads and IAP start, so the first ad request
already follows the answer. iOS shows the prompt once; later starts go on at once. When the player says no, everything
still runs, without the IDFA. `Tracking Permission Timeout Seconds` (60) is the longest the start waits. Android and the
Editor never ask.

Use one owner for the prompt: with the AppLovin MAX consent flow on, MAX asks on iOS itself, so leave this off.
`ATT Consent Waiting Seconds` is for that case: Adjust itself then holds its first session until the player answers.

## Setup

1. Copy `Configs/AdjustConfig.asset` and `Configs/AdjustAnalyticsProvider.asset` from the package into the game
   (Game Setup lists them), or create **Unity Architect > Adjust > Config**. Fill in the Android and iOS app tokens, environment and log level (Production
   accepts Warn or quieter), the event tokens, and the purchase event token if the app reports purchases.
   While an app token is empty, Adjust logs one warning and stays off on that platform, so a template or a new
   game can list Adjust before it has its tokens.
2. Create **Unity Architect > Analytics > Providers > Adjust**, assign the config, and a **Composite** provider that
   lists the main provider (Firebase) and Adjust; supply the composite as the analytics provider (in a game, through
   its feature set's Configs). The Adjust provider then also reports ad revenue and attribution itself.
3. Or, in a project that owns its Persistent scene, add **Unity Architect > Adjust Services** next to the analytics
   installer instead; the provider and the purchase reporter then use the installer's runtime.
4. Purchases: on the IAP pack purchase processor, assign **one** reporter:
   - the game's server reporter when the server verifies purchases; the server sends revenue to Adjust itself
     (server-to-server, with the adid it can read from `AdjustRuntime.GetAdidAsync`);
   - **Unity Architect > Adjust > Purchase Reporter** when it does not, with the same config as the provider.

   Never both: Adjust would count the purchase twice.
5. The Adjust SDK keeps its own settings at `Assets/Adjust/Resources/AdjustSettings.asset`. The package creates it
   when the project opens (the SDK itself only does so from the Adjust prefab Inspector or a build); commit it.
   The SDK finds that file by name, so never name another asset with `AdjustSettings` in it.

## Not included

Deep links, SKAdNetwork conversion values and Adjust purchase verification.
