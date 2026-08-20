# Unity Architect Advertising AdMob

Adds Google Mobile Ads Banner, MREC, Interstitial, Rewarded, Rewarded
Interstitial, App Open, and Native Overlay placement assets to
`com.unityarchitect.advertising`.

Use `Tools > Unity Architect > Advertising > Manager` to open `SDK Setup`,
install EDM4U `1.2.188` from its official Git UPM path, review the narrow
OpenUPM scope used only by Google Mobile Ads, then install the validated Google
Mobile Ads `11.3.0`. Shared EDM4U Git requirements are deduplicated by package
name and resolve to the highest stable minimum requested by installed modules.
Configure Android and iOS App IDs in the official Google Mobile Ads settings
before a device build. The adapter assembly remains disabled until the SDK is
installed.

The existing AdMob advertising provider also owns Google UMP settings and can
create the advertising-consent service. In Advertising Manager, enable consent
and select that provider as **Primary Consent Provider** when UMP owns consent
update, required-form presentation, and reopening Privacy Options. No separate
Privacy provider asset is required.

When AdMob is selected as Primary Consent Provider, the Manager also checks the
official `GoogleMobileAdsSettings` asset and its Android/iOS App IDs. Use its
shortcut to open `Assets > Google Mobile Ads > Settings...`; Unity Architect
does not duplicate those vendor-owned App ID fields.

Only the provider selected by `AdvertisingConfiguration` presents consent UI.
When UMP is selected, MAX build synchronization disables MAX Consent Flow, so
installing both ad SDKs does not create duplicate consent dialogs.

UMP's `CanRequestAds` gates the AdMob gateway. Because UMP does not expose a
reliable personalized-versus-non-personalized grant, Unity Architect keeps the
provider's denied consent as a resolved limited-serving outcome and lets
Google's SDK select the legally available serving mode.

Advanced provider observers may request `IAdMobAdvertisingEventSource` from
`IAdvertisingProviderExtensionResolver` with provider key `admob`. AdMob
callbacks stay separate: loaded/load failed, paid, impression, click,
full-screen opened/closed/failed, and user reward.

Native Overlay in Google Mobile Ads 11.3.0 requires the Android Next-Gen SDK;
iOS Native Overlay is reported as unsupported instead of silently substituting
another format.
