# Changelog

## [1.0.0-beta.10]

- **Request Tracking Permission** and its timeout, added in beta.9, are gone: the prompt (ATT) is the app's, so it is now
  *Ask Tracking Permission* in the core's `PrivacyConfiguration` (core 1.0.0-beta.92). Adjust starts after the answer.

## [1.0.0-beta.9]

- **Request Tracking Permission** in `AdjustConfig` (off by default) asks for ATT on iOS before Adjust, analytics and ads
  start, and waits at most `Tracking Permission Timeout Seconds`. An iOS build stops when the Adjust SDK settings have no
  User Tracking Usage Description. Needs core 1.0.0-beta.91.

## [1.0.0-beta.8]

- **Fix:** the analytics provider starts on the main thread also when a provider before it failed on another one; its
  "no app token" warning failed there, and its trackers started off the main thread.

## [1.0.0-beta.7]

- Dispatch Adjust SDK calls to Unity's main thread and request the Adjust ID at startup so purchase reporting can use it.

## [1.0.0-beta.6]

- **Fix:** ad revenue from AppLovin MAX now reaches Adjust. The MAX gateway reports the provider key
  `applovin_max`, but the default ad revenue source was listed under `max`, so every impression was skipped with a
  warning. The default is now `applovin_max` → `applovin_max_sdk`, and an existing `max` entry still matches.

## [1.0.0-beta.5]

- An empty Android or iOS app token no longer fails validation: Adjust logs one warning and stays off on that
  platform, and the other analytics providers in the composite keep running. A token with spaces still fails.

## [1.0.0-beta.4]

- The Adjust Services installer registers `IIAPDeviceIdSource`: purchase reports sent to the game's server carry the
  Adjust id and the advertising id (IDFA / Google Advertising ID), each after at most 5 s. Needs core 1.0.0-beta.56.

## [1.0.0-beta.3]

- `AdjustSettings` is now `AdjustConfig` (menu **Unity Architect > Adjust > Config**); existing assets keep working.
  Rename game assets that contain `AdjustSettings` in their name: the SDK finds its own settings by that name.
- Sample `AdjustConfig` and `AdjustAnalyticsProvider` assets in `Configs/`.
- The SDK settings `Assets/Adjust/Resources/AdjustSettings.asset` are created when the project opens, if missing.

## [1.0.0-beta.2]

- Adjust through configs only: `AdjustAnalyticsProviderFactoryAsset` and `AdjustPurchaseReporterFactoryAsset` take
  `AdjustSettings` and share one runtime when the scene has no Adjust Services installer; the provider then reports
  ad revenue and attribution itself. A game on the core's Persistent scene adds Adjust from its feature set.
  Needs core 1.0.0-beta.19.

## [1.0.0-beta.1]

- First release: Adjust starts with the game's analytics consent; mapped events, ad revenue, attribution user
  properties (`attribution_id`, `ua_*`) and a purchase reporter for games without server verification.
  Needs core 1.0.0-beta.14 (purchase reporter contract in the IAP module).
