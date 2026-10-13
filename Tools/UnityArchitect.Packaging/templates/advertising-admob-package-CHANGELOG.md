# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.10

- Installs EDM4U from its official clean Git UPM URL at minimum `1.2.188`.
- Keeps the AdMob OpenUPM registry scoped only to `com.google.ads.mobile`.

## 0.1.0-beta.9

- Declares EDM4U directly in AdMob Package Setup and removes the Unity
  Architect wrapper dependency.
- Keeps OpenUPM scopes limited to EDM4U and Google Mobile Ads package IDs.

## 0.1.0-beta.8

- Depends on `com.unityarchitect.dependency.edm4u@0.1.0-beta.1` instead of
  repeating shared dependency ownership.
- Narrows the AdMob OpenUPM scope to `com.google.ads.mobile`.

## 0.1.0-beta.7

- Depends on `com.unityarchitect.advertising@0.1.0-beta.25` for the finalized
  simulator documentation and consumer validation pass.

## 0.1.0-beta.6

- Depends on `com.unityarchitect.advertising@0.1.0-beta.24` and presents AdMob
  Rewarded Interstitial with its own Bonus Break simulator layout.

## 0.1.0-beta.5

- Depends on `com.unityarchitect.advertising@0.1.0-beta.23`, allowing Rewarded
  Interstitial simulation and preview without a duplicated format whitelist.

## 0.1.0-beta.4

- Depends on `com.unityarchitect.advertising@0.1.0-beta.22` and gains the
  dedicated Rewarded Interstitial Editor simulator view.

## 0.1.0-beta.3

- Updates the validated Google Mobile Ads package to `11.3.0`.
- Marshals SDK initialization, loading, presentation, callbacks, Native layout,
  disposal, and UMP consent access through the Unity main thread.
- Uses UMP as an initialization gate only while AdMob is the selected Primary
  Consent Provider, preventing duplicate consent ownership in multi-provider
  projects.
- Reports missing or malformed official Android/iOS App IDs beside the selected
  AdMob consent provider and links directly to Google Mobile Ads Settings.
- Depends on `com.unityarchitect.advertising@0.1.0-beta.21`.

## 0.1.0-beta.2

- Moves Google UMP advertising consent onto the existing AdMob advertising
  provider and removes the separate Privacy provider adapter.
- Implements consent update, required-form presentation, Privacy Options, and
  fail-closed `CanRequestAds` gating.
- Coordinates UMP as the sole selected Advertising consent owner when MAX is
  also installed.

## 0.1.0-beta.1

- Adds AdMob placement assets and lifecycle-safe gateway routing.
- Adds provider-native immutable callback data and normalized telemetry.
- Adds exact SDK setup requirements with optional assembly gating.
